using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The hub and its buildings, quests and trades
public partial class World
{
  // The hub is an area on the board. Its buildings open their own window.
  private void EnterHub()
  {
    CloseMap();
    _decksHandler.Suspend();
    _selection.Enabled = false;
    _hubArea.Open(Hub.Buildings);
    ShowButtons(_worldMapButton);
    Hints.Show("hub", "The hub", "Click a building or a person. The market sells units, the scout finds a unit for you over a few fights, and each section's leader gives you quests that end with a legendary unit.");
  }

  private void LeaveHub()
  {
    CloseTrade();
    _hubArea.Close();
    _selection.Enabled = true;
    _decksHandler.Resume();
  }

  private void OpenBuilding(string building)
  {
    if (building == "market")
      OpenMarket();
    else if (building == "scout")
      OpenScout();
    else if (building == "npc_keeper")
      TalkToKeeper();
    else if (HubArea.SectionNpcs.Contains(building))
      TalkTo(Array.IndexOf(HubArea.SectionNpcs, building));
  }

  // A section's character opens the section's first places, gives its quests one at a time, and rewards each one you bring back
  private void TalkTo(int section)
  {
    Texture2D portrait = Portrait(HubArea.SectionNpcs[section]);
    Map.OpenSection(section);
    Questline line = Quests.Line(section);
    Quest? quest = Quests.CurrentQuest(section);
    string Say(string text) => $"{line.Npc}: \"{Quests.Say(text, BossName(section))}\"";

    if (quest == null)
    {
      _popup.ShowSpeech(portrait, Say($"Thanks to you, {WorldGenerator.SectionNames[section]} is at peace again."), ("Okay", _popup.Close));
      return;
    }
    if (Quests.Taken[section] && IsQuestReady(section, quest))
    {
      if (quest.Kind == QuestKind.Pay)
        _popup.ShowSpeech(portrait, $"{Say(quest.Ask)}\n\nYou have {Coins} coins.", ($"Pay {quest.Count} coins", () => HandInQuest(section)), ("Not now", _popup.Close));
      else
        HandInQuest(section);
      return;
    }
    if (Quests.Taken[section])
    {
      _popup.ShowSpeech(portrait, $"{Say(quest.Ask)}\n\n{QuestHint(section, quest)}", ("Okay", _popup.Close));
      return;
    }
    if (!Map.IsTierOpen(quest.Tier))
    {
      _popup.ShowSpeech(portrait, Say($"Not yet. Come back once tier {quest.Tier + 1} is open."), ("Okay", _popup.Close));
      return;
    }

    string offer = $"{Say(quest.Ask)}\n\nReward: {Quests.DescribeReward(line, quest)}.";
    if (quest.Kind == QuestKind.Pay && Coins >= quest.Count)
    {
      _popup.ShowSpeech(portrait, $"{offer} You have {Coins} coins.",
        ($"Pay {quest.Count} coins", () =>
        {
          Quests.Taken[section] = true;
          HandInQuest(section);
        }),
        ("Not now", _popup.Close));
      return;
    }
    _popup.ShowSpeech(portrait, offer,
      ("Accept", () =>
      {
        Quests.Taken[section] = true;
        // A quest place you already won counts right away
        LevelInfo? target = Map.Levels.Values.FirstOrDefault(l => l.LevelSection == section && l.QuestStep == Quests.Current[section]);
        if (quest.Kind is QuestKind.Fight or QuestKind.Boss && target != null && target.Completed)
        {
          Quests.Ready[section] = true;
          _popup.ShowSpeech(portrait, $"You already won {target.Name}. {Quests.Say(quest.Found, BossName(section))}", ("Tell them", () => TalkTo(section)));
        }
        else
          _popup.ShowSpeech(portrait, $"Quest: {quest.Name}. {QuestHint(section, quest)}", ("Okay", _popup.Close));
        Map.RefreshButtons();
        _hubArea.QueueRedraw();
      }),
      ("Not now", _popup.Close));
  }

  // The character takes what the quest asked for, gives its reward and tells what comes next
  private void HandInQuest(int section)
  {
    Sfx.Play(Sound.Quest, -4);
    Questline line = Quests.Line(section);
    Quest quest = Quests.CurrentQuest(section)!;
    if (quest.Kind == QuestKind.Pay)
      UpdateCoins(-quest.Count);
    string reward = GiveQuestReward(section, line, quest);
    Quests.Current[section]++;
    Quests.Taken[section] = false;
    Quests.Ready[section] = false;
    Quests.Collected[section] = 0;
    Map.RefreshButtons();
    _hubArea.QueueRedraw();

    Quest? next = Quests.CurrentQuest(section);
    string text = $"{line.Npc}: \"{Quests.Say(quest.Report, BossName(section))}\"\n\n{reward}";
    if (next != null && Map.IsTierOpen(next.Tier))
      _popup.ShowMessage(text, ("What now?", () => TalkTo(section)));
    else
      _popup.ShowMessage(next == null ? text : $"{text}\n\nCome back once tier {next.Tier + 1} is open.", ("Okay", _popup.Close));
  }

  private string GiveQuestReward(int section, Questline line, Quest quest)
  {
    LevelInfo place = Map.Levels.Values.FirstOrDefault(l => l.LevelSection == section && l.Tier == quest.Tier) ?? Map.Levels.Values.First();
    if (quest.Reward == QuestReward.Legendary)
    {
      UnitInfo legendary = GlobalConstants.UnitsData[line.Legendary];
      GainUnit(legendary);
      return $"The {legendary.Name} joins you!";
    }
    if (quest.Reward == QuestReward.Unit)
    {
      UnitInfo unit = SectionUnit(place, 2);
      GainUnit(unit);
      return $"{unit.Name} joins you.";
    }
    if (quest.Reward == QuestReward.Relic)
    {
      RelicInfo? relic = GainRelic(place);
      if (relic != null)
        return $"You get a relic: {relic.Title}. {relic.Description}";
    }
    int coins = Quests.RewardCoins(quest);
    UpdateCoins(coins);
    return $"You get {coins} coins.";
  }

  // Whether a character has something new: a quest to give or one to hand in, or the Keeper's last words
  private bool HasNews(string building)
  {
    if (building == "npc_keeper")
      return AllBossesBeaten && !Quests.KeeperBeaten;
    int section = Array.IndexOf(HubArea.SectionNpcs, building);
    if (section < 0)
      return false;
    Quest? quest = Quests.CurrentQuest(section);
    return quest != null && (Quests.Taken[section] ? IsQuestReady(section, quest) : Map.IsTierOpen(quest.Tier));
  }

  private bool AllBossesBeaten => Map.Levels.Values.Count(l => l.Boss && l.Completed) >= BossesToWin;

  // The Keeper sends you to the others, names the culprits once they are known, and turns out to be the real enemy
  private static Texture2D Portrait(string building) => GD.Load<Texture2D>($"res://sprites/hub/portrait_{building}.png");

  private void TalkToKeeper()
  {
    Texture2D portrait = Portrait("npc_keeper");
    if (AllBossesBeaten)
    {
      _popup.ShowSpeech(portrait, "The Keeper: \"At last. Those five were the only ones strong enough to stand against me. All this time, they were fighting ME, and the world shook with it. Thank you for clearing them out of my way.\"\n\nThe Keeper was the cause of the disturbance all along.",
        ("Fight the Keeper", FightKeeper),
        ("Not yet", _popup.Close));
      return;
    }

    List<string> culprits = Quests.Lines.Where(l => Quests.Revealed(l.Section)).Select(l => $"the {GlobalConstants.UnitsData[l.Legendary].Name}").ToList();
    if (culprits.Count == 0)
    {
      _popup.ShowSpeech(portrait, "The Keeper: \"There is a disturbance in this world. Speak to the others, and find out what is going on.\"", ("Okay", _popup.Close));
      return;
    }
    List<LevelInfo> bosses = Map.Levels.Values.Where(l => l.Boss).ToList();
    string names = culprits.Count == 1 ? culprits[0] : $"{string.Join(", ", culprits.Take(culprits.Count - 1))} and {culprits[^1]}";
    string rest = culprits.Count < Quests.Lines.Length ? " Keep listening to the others; there will be more." : "";
    _popup.ShowSpeech(portrait, $"The Keeper: \"So {names} {(culprits.Count == 1 ? "is" : "are")} behind it. The bosses at the edge of the world stand with them. They are the cause of the disturbance, and all of them must be defeated.{rest}\"\n\nBosses beaten: {bosses.Count(l => l.Completed)} of {bosses.Count}.", ("Okay", _popup.Close));
  }

  private void FightKeeper()
  {
    _popup.Close();
    if (!_decksHandler.HasSelectedDeck)
    {
      _popup.ShowMessage("Create or select a deck first, so you have units to fight with.", ("Okay", _popup.Close));
      return;
    }
    LeaveHub();
    EnterLevel(new WorldGenerator(_rng).CreateKeeperFight());
  }

  private void OpenMarket()
  {
    List<TradePanel.Row> market = Hub.Market.Select(unit => new TradePanel.Row(unit, $"{Hub.Price(unit)} coins", "Buy", Coins >= Hub.Price(unit), () =>
    {
      UpdateCoins(-Hub.Price(unit));
      _decksHandler.AddUnit(unit);
      Hub.Market.Remove(unit);
      OpenMarket();
    })).ToList();

    int ownedUnits = _decksHandler.AvailableUnits.Sum(u => _decksHandler.AmountPerUnit[u.Id]);
    List<TradePanel.Row> sell = _decksHandler.AvailableUnits.Select(unit => new TradePanel.Row(unit, $"x{_decksHandler.AmountPerUnit[unit.Id]}, {Hub.SellPrice(unit)} coins", "Sell", ownedUnits > 1, () =>
    {
      UpdateCoins(Hub.SellPrice(unit));
      _decksHandler.RemoveUnit(unit);
      OpenMarket();
    })).ToList();

    _trade.Open("Market", $"You have {Coins} coins. The Market restocks in {Hub.RestockAt - Hub.Clock} finished places.",
      [
        new TradePanel.Section("For sale", Hub.Market.Count == 0 ? "Sold out until it restocks." : "", market),
        new TradePanel.Section("Sell units", "For half of what they cost.", sell),
      ], "Close", CloseTrade);
  }

  private void OpenScout()
  {
    if (Hub.ScoutOffer.Count == 0 && Hub.Scouting == null)
      Hub.RefreshScoutOffer(Map);

    List<TradePanel.Row> scout;
    string scoutHint;
    if (Hub.ScoutReady)
    {
      UnitInfo unit = Hub.Scouting!;
      scoutHint = "Your scout is back.";
      scout = [new TradePanel.Row(unit, $"{Hub.Price(unit)} coins", "Recruit", Coins >= Hub.Price(unit), () =>
      {
        UpdateCoins(-Hub.Price(unit));
        _decksHandler.AddUnit(unit);
        Hub.FinishScouting(Map);
        OpenScout();
      })];
    }
    else if (Hub.Scouting != null)
    {
      scoutHint = $"Scouting a {Hub.Scouting.Name}. It arrives after {Hub.ScoutReadyAt - Hub.Clock} more finished places.";
      scout = [];
    }
    else
    {
      scoutHint = $"Choose a unit to scout. It arrives after {Hub.ScoutTime} finished places, and then you can recruit it.";
      scout = Hub.ScoutOffer.Select(unit => new TradePanel.Row(unit, $"{Hub.Price(unit)} coins", "Scout", true, () =>
      {
        Hub.StartScouting(unit);
        OpenScout();
      })).ToList();
    }

    _trade.Open("Scout", $"You have {Coins} coins.", [new TradePanel.Section("Scouting", scoutHint, scout)], "Close", CloseTrade);
  }

  // Every finished place moves the hub's clock, a replayed fight too
  private void FinishPlace(LevelInfo place)
  {
    _activeLevel = place;
    if (!place.Completed)
      CompleteLevel();
    Hub.Advance(Map);
    // Inside a level the save waits until the level is left
    if (!_testing && !_inLevel)
      Autosave?.Invoke();
    if (place.HasBattle)
    {
      foreach (UnitInfo leaving in Effects.FightWon())
        _decksHandler.RemoveUnit(leaving);
    }
  }
}
