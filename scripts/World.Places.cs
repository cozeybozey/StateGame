using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Places without a battle, and what events can do
public partial class World
{
  // A recruit camp lets one unit of its section join, once
  private void VisitRecruitCamp(LevelInfo camp)
  {
    if (camp.Completed)
    {
      _popup.ShowMessage("You already recruited here.", ("Okay", _popup.Close));
      return;
    }

    Hints.Show("recruit", "Recruit camps", "Pick one unit to join you for free. New units go to your collection; add them to a deck on the deck screen to fight with them.");
    _popup.ShowRewards("Recruit camp: choose a unit to join you", camp.Rewards, unit =>
    {
      _decksHandler.AddUnit(unit);
      FinishPlace(camp);
      _popup.ShowMessage($"{unit.Name} joined your collection.", ("Okay", _popup.Close));
    }, "Recruit");
  }

  // An event shows its story and the choices you can take now. Choosing counts as finishing the place.
  private void VisitEvent(LevelInfo place)
  {
    if (place.Completed)
    {
      _popup.ShowMessage("There is nothing more here.", ("Okay", _popup.Close));
      return;
    }

    Hints.Show("event", "Events", "Events give you a choice. Some cost coins or a unit, some bring a lasting effect or a curse. Choices you cannot take yet are left out.");
    EventInfo info = Events.Get(place.EventId);
    (string, Action)[] buttons = info.Options
      .Where(option => option.Available(this, place))
      .Select(option => (option.Label, (Action)(() =>
      {
        if (option.Fight != "")
        {
          StartEventFight(place, option);
          return;
        }
        string result = option.Choose(this, place);
        FinishPlace(place);
        _decksHandler.RefreshSelection();
        UpdateRelicsButton();
        _popup.ShowMessage(result, ("Okay", _popup.Close));
      })))
      .ToArray();
    IEnumerable<string> details = info.Options.Where(o => o.Details != "").Select(o => $"{o.Label}: {o.Details}");
    _popup.ShowMessage($"{info.Title}\n\n{info.Text}\n\n{string.Join("\n", details)}", buttons);
  }

  // The event's place counts as finished once you win its fight
  private void StartEventFight(LevelInfo place, EventOption option)
  {
    if (!_decksHandler.HasSelectedDeck)
    {
      _popup.ShowMessage("Create or select a deck first, so you have units to fight with.", ("Okay", _popup.Close));
      return;
    }
    _popup.Close();
    _eventFight = (place, option);
    EnterLevel(new WorldGenerator(_rng).CreateEventFight(place, option.Fight));
  }

  private void WinEventFight(LevelInfo place, EventOption option)
  {
    LevelInfo fight = _activeLevel;
    _eventFight = null;
    string result = option.Choose(this, place);
    FinishPlace(place);
    foreach (UnitInfo leaving in Effects.FightWon())
      _decksHandler.RemoveUnit(leaving);
    _activeLevel = fight;
    UpdateRelicsButton();
    _popup.ShowMessage($"Victory! {result}", ("Okay", () => LeaveLevel()));
  }

  // ---- What events can do

  public int UnitCount => _decksHandler.AvailableUnits.Sum(u => _decksHandler.AmountPerUnit[u.Id]);

  public void GainCoins(int amount) => UpdateCoins(amount);

  public void GainUnit(UnitInfo unit) => _decksHandler.AddUnit(unit);

  public bool Owns(Func<UnitInfo, bool> which) => _decksHandler.AvailableUnits.Any(which);

  public UnitInfo? LoseRandomUnit() => LoseUnit(_ => true);

  public UnitInfo? LoseUnit(Func<UnitInfo, bool> which)
  {
    UnitInfo? unit = _decksHandler.AvailableUnits.Where(which).OrderBy(_ => _rng.Next()).FirstOrDefault();
    if (unit != null)
      _decksHandler.RemoveUnit(unit);
    return unit;
  }

  // A unit from the place's section, at most `stronger` stages above the place's tier
  public UnitInfo SectionUnit(LevelInfo place, int stronger, Func<UnitInfo, bool>? which = null)
  {
    List<UnitInfo> pool = new LevelStore().Levels
      .Where(l => l.Section == place.LevelSection)
      .SelectMany(l => l.Units.Cast<UnitInfo>())
      .Where(u => u != null && u.Stage <= place.Tier + stronger && (which == null || which(u)))
      .DistinctBy(u => u.Id)
      .ToList();
    if (pool.Count == 0)
      pool = GlobalConstants.UnitsData.Values.Where(u => u.Stage <= place.Tier + stronger && u.Texture != null && (which == null || which(u))).ToList();
    return GlobalConstants.UnitsData[pool[_rng.Next(pool.Count)].Id];
  }

  // A hired unit is in your collection until you have won that many fights
  public void HireUnit(UnitInfo unit, int fights)
  {
    _decksHandler.AddUnit(unit);
    Effects.HiredUnits.Add(new Effects.Hired { Unit = unit, FightsLeft = fights });
  }

  public RelicInfo? GainRelic(LevelInfo place)
  {
    RelicInfo? relic = Relics.Offer(place.LevelSection, 1, _rng).FirstOrDefault();
    if (relic != null)
    {
      Relics.Owned.Add(relic.Id);
      UpdateRelicsButton();
    }
    return relic;
  }

  // Treasure gives a relic the first time, or coins when every relic is owned
  private void OpenTreasure(LevelInfo treasure)
  {
    if (treasure.Completed)
    {
      _popup.ShowMessage("The chest is empty.", ("Okay", _popup.Close));
      return;
    }

    FinishPlace(treasure);
    RelicInfo? relic = Relics.Offer(treasure.LevelSection, 1, _rng).FirstOrDefault();
    if (relic == null)
    {
      UpdateCoins(TreasureCoins);
      _popup.ShowMessage($"You found {TreasureCoins} coins.", ("Okay", _popup.Close));
      return;
    }
    Relics.Owned.Add(relic.Id);
    UpdateRelicsButton();
    _popup.ShowMessage($"You found a relic: {relic.Title}\n{relic.Description}", ("Okay", _popup.Close));
  }

  // An elite pays with a choice of two relics
  private void OfferRelics(LevelInfo level, Action done)
  {
    List<RelicInfo> offer = Relics.Offer(level.LevelSection, 2, _rng);
    if (offer.Count == 0)
    {
      done();
      return;
    }
    _popup.ShowRelics("Elite beaten! Choose a relic.", offer, relic =>
    {
      Relics.Owned.Add(relic.Id);
      UpdateRelicsButton();
      done();
    });
  }

  private void ShowRelics()
  {
    Hints.Show("relics", "Relics and effects", "Relics are lasting bonuses for your army, each rewarding a way of playing. Events can add effects and curses that last a number of fights; they are listed here too.");
    List<RelicInfo> relics = Relics.All.Where(r => Relics.Has(r.Id)).ToList();
    List<(string, string)> owned = relics.Select(r => (r.Title, r.Description)).ToList();
    List<Effects.Active> effectsOn = Effects.Current.Where(e => !Effects.Get(e.Id).Curse).ToList();
    List<Effects.Active> cursesOn = Effects.Current.Where(e => Effects.Get(e.Id).Curse).ToList();
    List<(string, string)> effects = effectsOn
      .Select(e => (Effects.Get(e.Id).Name, $"{Effects.Get(e.Id).Description} For {e.FightsLeft} more won fights.")).ToList();
    List<(string, string)> curses = cursesOn
      .Select(e => (Effects.Get(e.Id).Name, $"{Effects.Get(e.Id).Description} Until a curse is lifted.")).ToList();
    List<(string, string)> hired = Effects.HiredUnits.Select(h => (h.Unit.Name, $"Hired for {h.FightsLeft} more won fights.")).ToList();

    List<TradePanel.Section> sections = [new TradePanel.Section("Relics", owned.Count == 0 ? "None yet. Elites, treasure and some events give them." : "", [], owned, relics.Select(r => GamePalette.Rarity(r.Rarity)).ToList(), relics.Select(r => (Texture2D?)r.Icon).ToList())];
    if (effects.Count > 0)
      sections.Add(new TradePanel.Section("Effects", "", [], effects, null, effectsOn.Select(e => Effects.Icon(e.Id)).ToList()));
    if (curses.Count > 0)
      sections.Add(new TradePanel.Section("Curses", "", [], curses, null, cursesOn.Select(e => Effects.Icon(e.Id)).ToList()));
    if (hired.Count > 0)
      sections.Add(new TradePanel.Section("Hired units", "", [], hired));
    _trade.Open("Relics and effects", $"You have {owned.Count} of {Relics.All.Length} relics.", sections, "Close", CloseTrade);
  }

  // What a won battle did for quests: a met challenge pays, and the section's quest under way may count something or be done
  private string QuestNews(LevelInfo place, bool firstWin)
  {
    List<string> news = new();
    bool lostUnits = _board.RemovedUnits.Any(u => u.Side);
    if (place.Challenge != "" && !place.ChallengeDone && Quests.Met(place.Challenge, place.Tier, _slotsAtStart, lostUnits))
    {
      place.ChallengeDone = true;
      int coins = Quests.ChallengeCoins(place.Tier);
      UpdateCoins(coins);
      news.Add($"Challenge met: {Quests.Describe(place.Challenge, place.Tier)}. You get {coins} coins.");
    }

    int section = place.LevelSection;
    Quest? quest = section >= 0 && section < Quests.Lines.Length ? Quests.CurrentQuest(section) : null;
    // A boss beaten before its quest was given ends the questline: its legendary unit joins you right away
    if (place.Boss && firstWin && quest != null && !(quest.Kind == QuestKind.Boss && Quests.Taken[section]))
    {
      Questline done = Quests.Line(section);
      UnitInfo legendary = GlobalConstants.UnitsData[done.Legendary];
      GainUnit(legendary);
      Quests.Current[section] = done.Steps.Length;
      Quests.Taken[section] = false;
      Quests.Ready[section] = false;
      Quests.Collected[section] = 0;
      Map.RefreshButtons();
      news.Add($"The {legendary.Name} joins you! {done.Npc} has no more quests for you.");
      quest = null;
    }
    if (quest != null && Quests.Taken[section] && !Quests.Ready[section])
    {
      Questline line = Quests.Line(section);
      bool counts = place.HasBattle && place.Tier >= quest.Tier;
      if (quest.Kind == QuestKind.Collect && counts)
      {
        Quests.Collected[section]++;
        string found = Quests.Collected[section] == 1 ? Quests.A(quest.Item) : $"another {quest.Item}";
        news.Add($"You find {found} ({Quests.Collected[section]}/{quest.Count}).");
        Quests.Ready[section] = Quests.Collected[section] >= quest.Count;
      }
      else if (quest.Kind == QuestKind.Slay && counts)
      {
        HashSet<string> targets = quest.Target.Split(',').ToHashSet();
        int defeated = _board.RemovedUnits.Count(u => !u.Side && targets.Contains(u.Id));
        if (defeated > 0)
        {
          Quests.Collected[section] = Math.Min(quest.Count, Quests.Collected[section] + defeated);
          news.Add($"{quest.Name}: {Quests.Collected[section]}/{quest.Count} {quest.Items} defeated.");
          Quests.Ready[section] = Quests.Collected[section] >= quest.Count;
        }
      }
      else if (quest.Kind == QuestKind.WinWith && counts)
        Quests.Ready[section] = _unitsAtStart.Contains(quest.Target);
      else if (quest.Kind == QuestKind.Feat && counts)
        Quests.Ready[section] = Quests.FeatDone(quest, _slotsAtStart, lostUnits, _battle.MostFires);
      else if (Quests.IsTarget(place))
        Quests.Ready[section] = true;
      if (Quests.Ready[section])
        news.Add($"{Quests.Say(quest.Found, BossName(section))} Go back to {line.Npc} in the hub.");
    }
    return news.Count == 0 ? "" : "\n\n" + string.Join("\n", news);
  }

  private string BossName(int section) => Map.Levels.Values.FirstOrDefault(l => l.Boss && l.LevelSection == section)?.Name ?? "the boss";

  // What to do for a quest, for the quest log and the character
  private string QuestHint(int section, Quest quest)
  {
    string name = WorldGenerator.SectionNames[section];
    string where = quest.Tier == 0 ? $"in {name}" : $"in {name}, tier {quest.Tier + 1} or deeper,";
    return quest.Kind switch
    {
      QuestKind.Collect => $"Win battles {where} to find {quest.Count} {quest.Items} ({Quests.Collected[section]}/{quest.Count}).",
      QuestKind.Slay => $"Defeat {quest.Count} {quest.Items} in battles {where.TrimEnd(',')} ({Quests.Collected[section]}/{quest.Count}).",
      QuestKind.Feat => $"Win a battle {where} {DescribeFeat(quest)}.",
      QuestKind.WinWith => $"Win a battle {where} with {Quests.A(GlobalConstants.UnitsData[quest.Target].Name)} on your side. Recruit camps, shops and the Market sell units.",
      QuestKind.Pay => $"Bring {quest.Count} coins to {Quests.Line(section).Npc}. You have {Coins}.",
      QuestKind.Fight => $"Win the quest fight in tier {quest.Tier + 1} of {name}. Replays count.",
      _ => $"Beat {BossName(section)} at the edge of {name}.",
    };
  }

  private static string DescribeFeat(Quest quest) => quest.Target switch
  {
    Quests.Flawless => "without losing a unit",
    Quests.FewSlots => $"with at most {quest.Count} unit slots",
    _ => $"with {quest.Count} cells burning at once",
  };

  // Whether the quest under way can be handed in
  private bool IsQuestReady(int section, Quest quest) => Quests.Ready[section]
    || quest.Kind == QuestKind.Pay && Coins >= quest.Count;

  private static Texture2D SectionEmblem(int section) =>
    GD.Load<Texture2D>($"res://sprites/hub/section_{WorldGenerator.SectionNames[section].ToLower()}.png");

  private void ShowQuests()
  {
    Hints.Show("quests", "Quests", "Each section's leader in the hub gives quests one at a time. Take one from them, finish it on the map, then go back to them. The last quest of a section wins you its legendary unit.");
    List<(string, string)> lines = Quests.Lines.Select(line =>
    {
      int section = line.Section;
      Quest? quest = Quests.CurrentQuest(section);
      string state = quest == null ? $"Done. The {GlobalConstants.UnitsData[line.Legendary].Name} fights for you."
        : Quests.Taken[section] && IsQuestReady(section, quest) ? $"{quest.Name}: done. Go back to {line.Npc} in the hub."
        : Quests.Taken[section] ? $"{quest.Name}: {QuestHint(section, quest)} Reward: {Quests.DescribeReward(line, quest)}."
        : Map.IsTierOpen(quest.Tier) ? $"{line.Npc} in the hub has a quest for you."
        : $"{line.Npc} has more for you once tier {quest.Tier + 1} is open.";
      return ($"{WorldGenerator.SectionNames[section]}: {line.Name} ({Quests.Current[section]}/{line.Steps.Length})", state);
    }).ToList();

    List<LevelInfo> challengePlaces = Map.Levels.Values
      .Where(l => l.Challenge != "" && !l.ChallengeDone && l.Unlocked)
      .OrderBy(l => l.Tier)
      .ToList();
    List<(string, string)> challenges = challengePlaces
      .Select(l => ($"{l.Name} ({WorldGenerator.SectionNames[l.LevelSection]}, tier {l.Tier + 1})", $"{Quests.Describe(l.Challenge, l.Tier)}: {Quests.ChallengeCoins(l.Tier)} coins."))
      .ToList();

    _trade.Open("Quests", "Characters in the hub give quests one at a time. Each pays a reward, and the last quest of a questline gives the section's legendary unit.",
      [
        new TradePanel.Section("Questlines", "", [], lines, null, Quests.Lines.Select(line => (Texture2D?)SectionEmblem(line.Section)).ToList()),
        new TradePanel.Section("Challenges", challenges.Count == 0 ? "None open on places you can reach. Challenges sit on fights; replays count." : "On fights you can reach. Replays count.", [], challenges, null, challengePlaces.Select(l => (Texture2D?)SectionEmblem(l.LevelSection)).ToList()),
      ], "Close", CloseTrade);
  }

  private void UpdateRelicsButton()
  {
    _relicsButton.Text = Effects.HasCurse ? $"Relics {Relics.Owned.Count}, cursed" : $"Relics {Relics.Owned.Count}";
  }

  // A shop on the map sells a few units of its section. The first visit counts as finishing the place.
  private void VisitShop(LevelInfo shop)
  {
    if (!shop.Completed)
      FinishPlace(shop);

    List<TradePanel.Row> rows = shop.Rewards.Select(unit => new TradePanel.Row(unit, $"{Hub.Price(unit)} coins", "Buy", Coins >= Hub.Price(unit), () =>
    {
      UpdateCoins(-Hub.Price(unit));
      _decksHandler.AddUnit(unit);
      shop.Rewards.Remove(unit);
      VisitShop(shop);
    })).ToList();
    Hints.Show("shop", "Shops", "Spend coins from your wins on units of this section. Units from later stages cost more. You can come back while anything is left.");
    string hint = rows.Count == 0 ? "Sold out." : "";
    _trade.Open(shop.Name, $"You have {Coins} coins", [new TradePanel.Section("For sale", hint, rows)], "Leave", CloseTrade);
  }

  private void CloseTrade()
  {
    _trade.Hide();
    // Inside a level the board holds the enemies and the deck must not follow the battle, so it is left alone
    if (!_hubArea.Active && !_inLevel)
      _decksHandler.RefreshSelection();
  }
}
