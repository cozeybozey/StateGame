using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Connects the parts of the game and controls its flow: choosing a level, placing units, the battle, and its result
public partial class World : Node2D
{
  private const int BossesToWin = 5;

  // In the order of the speed button's menu
  private static readonly float[] Speeds = [0.5f, 1, 2, 4, 8, 16, 32];
  public static IEnumerable<string> SpeedNames => Speeds.Select(speed => FormattableString.Invariant($"{speed}x"));

  public WorldMap Map { get; private set; } = null!;
  public int Coins { get; private set; } = 0;
  public Hub Hub { get; set; } = new();

  private const int StartingCoins = 100;
  private const int TreasureCoins = 100;

  private readonly Random _rng = new Random();
  private Board _board = null!;
  private Battle _battle = null!;

  private LevelInfo _activeLevel = null!;
  // From setting up a level's board until leaving it
  private bool _inLevel;
  // The event place and choice whose fight is being played
  private (LevelInfo Place, EventOption Option)? _eventFight;
  private int _gauntletIndex = 0;

  // A tournament is fought with decks submitted at its start, one per round, and each deck can win only one round
  private List<string> _tournamentDecks = new();
  private readonly HashSet<string> _tournamentWinners = new();
  private string _roundDeck = "";
  private string? _deckBeforeTournament = null;

  // Fighting a level from the editor, without rewards or progress
  private bool _testing = false;

  // Raised after each place and each level, so the game can be saved; not while testing a level from the editor
  public event Action? Autosave;

  // The player's placement right before the battle, to retry the level with
  private UnitInfo[,] _playerUnitsBeforeBattle = new UnitInfo[GlobalConstants.GridSize.X, GlobalConstants.GridSize.Y];

  // Board visuals
  private GridOverlay _gridOverlay = null!;
  private CombatFx _combatFx = null!;
  private TurnTimeline _turnTimeline = null!;
  private WorldBar _worldBar = null!;
  private UnitOutlines _unitOutlines = null!;
  private OverlayLayer _activeUnitLayer = null!;
  private OverlayLayer _targetedCellsLayer = null!;

  // UI
  private MessagePopup _popup = null!;
  private TradePanel _trade = null!;
  private HubArea _hubArea = null!;
  private BoardSelection _selection = null!;
  private Button _questsButton = null!;
  // Unit slots the player used when the battle started, for challenges
  private int _slotsAtStart = 0;
  // Your kinds of units on the board when the battle started
  private HashSet<string> _unitsAtStart = new();
  private Button _relicsButton = null!;
  private BattleStats _stats = null!;
  private ColorRect _dimmer = null!;
  private DecksHandler _decksHandler = null!;
  private LevelInfoContainer _levelInfo = null!;
  private LevelEditor _levelEditor = null!;
  private Label _turnCounter = null!;
  private Label _coinsCounter = null!;
  private Label _gatekeepersBeaten = null!;
  private MenuButton _speedButton = null!;
  private Button _worldMapButton = null!;
  private Button _pauseButton = null!;
  private Button _surrenderButton = null!;
  private Button _startButton = null!;
  private Button _quitButton = null!;

  public override void _Ready()
  {
    GetNodes();
    CreateBoardAndBattle();
    ConnectButtons();

    GameData.Load();
    GameCursor.Apply();

    // Start with 2 archers
    _decksHandler.AddUnit(GlobalConstants.UnitsData["archer"]);
    _decksHandler.AddUnit(GlobalConstants.UnitsData["archer"]);

    new WorldGenerator(_rng).Generate(Map.Levels, Map.NodesPerLayer);
    UpdateCoins(StartingCoins);
    Relics.Owned.Clear();
    Effects.Clear();
    Quests.Clear();
    Hub.Restock(Map);
    Hub.RefreshScoutOffer(Map);
    BuildMap();
  }

  private void GetNodes()
  {
    _gridOverlay = GetNode<GridOverlay>("GridOverlay");
    _unitOutlines = GetNode<UnitOutlines>("UnitOutlines");
    _activeUnitLayer = GetNode<OverlayLayer>("ActiveUnitLayer");
    _targetedCellsLayer = GetNode<OverlayLayer>("TargetedCellsLayer");

    Map = GetNode<WorldMap>("CanvasLayer/ScrollContainer/WorldUi");
    _popup = GetNode<MessagePopup>("CanvasLayer/Results/MessagePanel");
    _trade = new TradePanel { Name = "TradePanel" };
    GetNode("CanvasLayer/Results").AddChild(_trade);
    HintBox hintBox = new() { Name = "HintBox", Position = new Vector2(48, 48) };
    GetNode("CanvasLayer").AddChild(hintBox);
    Hints.SetBox(hintBox);
    GetNode<GlobalSignals>("/root/GlobalSignals").GridEntitySpawned += OnGridEntitySpawned;
    _stats = GetNode<BattleStats>("CanvasLayer/Results/GameStats");
    _dimmer = GetNode<ColorRect>("CanvasLayer/Dimmer");
    _decksHandler = GetNode<DecksHandler>("CanvasLayer/SelectionUi/HBoxContainer/DecksHandler");
    _levelInfo = GetNode<LevelInfoContainer>("CanvasLayer/SelectionUi/HBoxContainer/LevelInfoContainer");
    _gatekeepersBeaten = _levelInfo.GetNode<Label>("Content/UnlockInfo/Value");
    _levelEditor = GetNode<LevelEditor>("CanvasLayer/SelectionUi/HBoxContainer/LevelEditor");

    Node bottomUi = GetNode("CanvasLayer/BottomUi");
    _turnCounter = bottomUi.GetNode<Label>("TurnCounter/Counter");
    _coinsCounter = bottomUi.GetNode<Label>("CoinsCounter/Counter");
    _speedButton = bottomUi.GetNode<MenuButton>("SpeedButton");
    _worldMapButton = bottomUi.GetNode<Button>("WorldMapButton");
    _pauseButton = bottomUi.GetNode<Button>("PlayPauseButton");
    _surrenderButton = bottomUi.GetNode<Button>("SurrenderButton");
    _startButton = bottomUi.GetNode<Button>("StartButton");
    _quitButton = bottomUi.GetNode<Button>("QuitButton");
    _relicsButton = UiHelpers.MakeButton("Relics 0");
    _relicsButton.Pressed += ShowRelics;
    bottomUi.AddChild(_relicsButton);
    bottomUi.MoveChild(_relicsButton, _worldMapButton.GetIndex());
    _questsButton = UiHelpers.MakeButton("Quests");
    _questsButton.Pressed += ShowQuests;
    bottomUi.AddChild(_questsButton);
    bottomUi.MoveChild(_questsButton, _relicsButton.GetIndex());
  }

  private void CreateBoardAndBattle()
  {
    _activeUnitLayer.OutlineColor = Colors.Yellow;
    _activeUnitLayer.HighlightColor = new Color(1, 1, 1, 0.15f);
    _targetedCellsLayer.OutlineColor = Colors.Red;

    _combatFx = new CombatFx { Name = "CombatFx" };
    AddChild(_combatFx);
    _turnTimeline = new TurnTimeline { Name = "TurnTimeline" };
    AddChild(_turnTimeline);
    _worldBar = new WorldBar { Name = "WorldBar" };
    AddChild(_worldBar);
    AddChild(new UnitDragPreview { Name = "UnitDragPreview" });

    _board = new Board(this, GetNode<GlobalSignals>("/root/GlobalSignals"));
    _board.UnitAdded += _stats.Track;
    _board.UnitRemoved += OnUnitRemoved;
    _board.UnitDied += OnUnitDied;

    _selection = new BoardSelection { Name = "BoardSelection" };
    BoardSelection selection = _selection;
    selection.Initialize(_board, _gridOverlay, GetNode<OverlayLayer>("SelectedUnitLayer"),
      GetNode<InfoGui>("CanvasLayer/SelectionUi/HBoxContainer/InfoContainer"));
    AddChild(selection);

    _hubArea = new HubArea { Name = "HubArea" };
    _hubArea.Initialize(_board, _gridOverlay);
    _hubArea.BuildingOpened += OpenBuilding;
    _hubArea.IsBuilt = building => building == "scout" ? Map.CountGatekeepersBeaten() > 0 : building != "npc_keeper" || !Quests.KeeperBeaten;
    _hubArea.HasNews = HasNews;
    AddChild(_hubArea);

    SightPreview sightPreview = new SightPreview { Name = "SightPreview" };
    sightPreview.Initialize(_board, _gridOverlay);
    AddChild(sightPreview);

    _levelEditor.Initialize(_board, selection, _gridOverlay, _decksHandler, _popup);

    _battle = new Battle(_board, _activeUnitLayer, _targetedCellsLayer);
    _battle.TurnChanged += turn =>
    {
      _turnCounter.Text = turn.ToString();
      FightLog.Turn = turn;
    };
    _battle.WorldActing += _worldBar.PlayAction;
  }

  private void ConnectButtons()
  {
    _worldMapButton.Pressed += OnWorldMapPressed;
    _startButton.Pressed += OnStartBattlePressed;
    _quitButton.Pressed += OnQuitLevelPressed;
    _pauseButton.Pressed += OnPausePressed;
    _startButton.TooltipText = "Space";
    _pauseButton.TooltipText = "Space";
    _worldMapButton.TooltipText = "M";
    _questsButton.TooltipText = "Q";
    _relicsButton.TooltipText = "R";
    _speedButton.TooltipText = "1 to 7";
    _surrenderButton.Pressed += OnSurrenderPressed;
    _speedButton.GetPopup().IdPressed += OnSpeedSelected;
    OnSpeedSelected(Math.Clamp(Settings.DefaultSpeed, 0, Speeds.Length - 1));
    _levelInfo.StartLevelPressed += OnStartLevelPressed;
    Map.LevelSelected += ShowLevelInfo;
    _levelEditor.Closed += CloseEditor;
    _levelEditor.TestRequested += TestLevel;
  }

  public override void _Process(double delta)
  {
    _board.UpdateTurnOrderPreview();
    UpdateVisuals();
    _battle.Advance(delta);
  }

  private void UpdateVisuals()
  {
    int worldTicksLeft = _battle.WorldTicksLeft;
    // While the queue runs, the tick that started it is still unfinished, so the world is one tick closer
    _turnTimeline.SetData(_board.Units, _board.UnitsGrid, _battle.ActionQueue, _battle.ActionQueue.Count > 0 ? worldTicksLeft - 1 : worldTicksLeft);
    _turnTimeline.Visible = _board.Units.Count > 0 && !Map.IsShown;
    _worldBar.SetData(worldTicksLeft, _battle.Running, _turnTimeline.WorldHovered, _board.Props);
    _worldBar.Visible = _turnTimeline.Visible;
    _unitOutlines.SetData(_board.Units);
    _unitOutlines.Visible = _battle.Playing;
    _dimmer.Visible = _popup.Visible || _stats.Visible || _trade.Visible;
  }

  // ---- World map

  private void BuildMap()
  {
    Map.Build();
    UpdateProgress();
  }

  // Progress follows from which levels are completed, so it is also right after loading a save
  private void UpdateProgress()
  {
    int gatekeepersBeaten = Map.CountGatekeepersBeaten();
    _gatekeepersBeaten.Text = $"{gatekeepersBeaten}/{WorldGenerator.NumTiers * WorldGenerator.NumSections}";
    _gridOverlay.SetExtraUnitSlots(gatekeepersBeaten);
  }

  // Called after the map's levels were replaced by those of a save file
  public void LoadLevels()
  {
    UpdateRelicsButton();
    if (_hubArea.Active)
      LeaveHub();
    _levelInfo.ClearInfo();
    BuildMap();
  }

  private void ShowLevelInfo(LevelInfo level)
  {
    int tier = level.Tier;
    string lockedText = !Map.IsOpen(level)
      ? $"Beat the tier {tier} gatekeepers of {WorldMap.GatekeepersPerTier} sections first ({Map.CountGatekeepersBeaten(tier - 1)}/{WorldMap.GatekeepersPerTier})."
      : Map.IsClosed(level)
        ? "You took the other branch here. This place opens again once you beat this tier's gatekeeper."
        : "";
    _levelInfo.DisplayInfo(level, lockedText);
  }

  private void OnWorldMapPressed()
  {
    if (_hubArea.Active)
      LeaveHub();
    if (Map.IsShown)
      CloseMap();
    else
    {
      OpenMap();
      if (Map.SelectedLevel != null)
        ShowLevelInfo(Map.SelectedLevel);
    }
  }

  private void OpenMap()
  {
    Sfx.Play(Sound.Map, -6);
    Music.Play("map");
    Map.Open();
    _decksHandler.Hide();
    _levelInfo.Show();
    Hints.Show("map", "The world map", "Five sections lie around the hub, each with its own units. Besides fights there are recruit camps, shops, treasure and events. Beat a tier's gatekeeper to open the next tier. Click a place to see what it holds.");
  }

  private void CloseMap()
  {
    Map.Close();
    if (!_inLevel)
      Music.Play("hub");
    _decksHandler.Show();
    _levelInfo.Hide();
  }

  private void OnStartLevelPressed(LevelInfo level)
  {
    if (level.Kind == LevelKind.Hub)
      EnterHub();
    else if (level.Kind == LevelKind.Recruit)
      VisitRecruitCamp(level);
    else if (level.Kind == LevelKind.Shop)
      VisitShop(level);
    else if (level.Kind == LevelKind.Treasure)
      OpenTreasure(level);
    else if (level.Kind == LevelKind.Event)
      VisitEvent(level);
    else if (!_decksHandler.HasSelectedDeck)
      _popup.ShowMessage("Create or select a deck first, so you have units to fight with.", ("Okay", _popup.Close));
    else
      StartLevel(level);
  }

  private void StartLevel(LevelInfo level)
  {
    if (level.Tournament)
    {
      Hints.Show("tournament", "Tournaments", "A tournament is several fights in a row, one deck per round. The decks you submit cannot share units, so build them on the deck screen first.");
      SubmitTournamentDecks(level, new List<string>());
    }
    else
      EnterLevel(level);
  }

  // ---- Places without a battle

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
      _popup.Close();
      _decksHandler.AddUnit(unit);
      FinishPlace(camp);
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

  // ---- Hub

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
    if (!_testing)
      Autosave?.Invoke();
    if (place.HasBattle)
    {
      foreach (UnitInfo leaving in Effects.FightWon())
        _decksHandler.RemoveUnit(leaving);
    }
  }

  // ---- Level

  private void EnterLevel(LevelInfo level)
  {
    Map.Close();
    _decksHandler.Show();
    _levelInfo.Hide();
    _activeLevel = level;
    Music.Play(level.Id == WorldGenerator.KeeperId ? "keeper" : level.Boss ? "boss" : Music.SectionTracks[Math.Clamp(level.LevelSection, 0, Music.SectionTracks.Length - 1)]);
    _gauntletIndex = 0;
    if (level.Tournament)
      ChooseRoundDeck();
    else
      SetUpLevel();
    if (level.Kind == LevelKind.Elite)
      Hints.Show("elite", "Elite fights", "Elites are tougher than normal fights and have a rule that helps the enemy, shown in the level info. Beating one wins you a relic.");
    if (level.HasBattle)
      Hints.Show("fight_place", "Place your army", "Drag units from the Units list on the right onto the lower half of the board. Each unit takes up unit slots; how many you have left is in the bottom left.");
  }

  // The first fight teaches turn order and starting the battle as units are placed
  private void OnGridEntitySpawned(GridEntity entity, bool playing)
  {
    if (playing || !_inLevel || _battle.Running || entity is not Unit unit || !unit.Side || !Hints.WasSeen("fight_place"))
      return;
    Hints.Show("fight_order", "Turn order", "The numbers on the units and the row of icons above the board show who acts next. Faster units act more often. Click any unit to see its stats and what it does.");
    if (Hints.WasSeen("fight_order"))
      Hints.Show("fight_start", "Start the battle", "Press Start battle when you are ready. Once the fight starts you only watch: where you put each unit decides who wins. You can change the speed in the bottom bar.");
  }

  // ---- Tournament

  // Asks for one deck per round, one at a time. Only decks that share no units with the decks submitted so far can be picked.
  private void SubmitTournamentDecks(LevelInfo level, List<string> submitted)
  {
    int rounds = level.Units.Count;
    if (submitted.Count == rounds)
    {
      _tournamentDecks = submitted;
      _tournamentWinners.Clear();
      _deckBeforeTournament = _decksHandler.SelectedDeck;
      _popup.Close();
      EnterLevel(level);
      return;
    }

    List<string> options = _decksHandler.Decks.Keys
      .Where(deck => !submitted.Contains(deck) && !_decksHandler.IsEmpty(deck) && _decksHandler.AreSeparate(submitted.Append(deck)))
      .ToList();
    if (options.Count == 0)
    {
      string text = submitted.Count == 0 ? "You have no decks with units yet." : "None of your other decks can be added without using a unit twice.";
      _popup.ShowMessage($"{text}\nThis tournament needs {rounds} decks that do not share units. Make them on the deck screen first.", ("Okay", CancelTournament));
      return;
    }

    string chosen = submitted.Count == 0 ? "" : $"\nSubmitted: {string.Join(", ", submitted)}";
    (string, Action)[] buttons = options
      .Select(deck => (deck, (Action)(() => SubmitTournamentDecks(level, submitted.Append(deck).ToList()))))
      .Append(("Cancel", CancelTournament))
      .ToArray();
    _popup.ShowMessage($"Submit deck {submitted.Count + 1} of {rounds} for this tournament.\nSubmitted decks cannot share units.{chosen}", buttons);
  }

  private void CancelTournament()
  {
    _popup.Close();
    OpenMap();
  }

  // Every round, one of the submitted decks that has not won yet is picked
  private void ChooseRoundDeck()
  {
    int rounds = _activeLevel.Units.Count;
    (string, Action)[] buttons = _tournamentDecks
      .Where(deck => !_tournamentWinners.Contains(deck))
      .Select(deck => (deck, (Action)(() => PlayRound(deck))))
      .ToArray();
    _popup.ShowMessage($"Round {_gauntletIndex + 1} of {rounds}. Which deck fights this round?\nEvery deck can win one round.", buttons);
  }

  private void PlayRound(string deck)
  {
    _popup.Close();
    _roundDeck = deck;
    _decksHandler.SwitchDeck(deck);
    SetUpLevel();
  }

  // Goes back to the deck that was selected before the tournament
  private void EndTournament()
  {
    if (_deckBeforeTournament != null && _decksHandler.Decks.ContainsKey(_deckBeforeTournament))
      _decksHandler.SelectDeck(_deckBeforeTournament);
    _deckBeforeTournament = null;
  }

  // With keepPlacement, the player's units from before the last battle are already on the board
  private void SetUpLevel(bool keepPlacement = false)
  {
    _inLevel = true;
    if (!keepPlacement)
      _decksHandler.LoadBeforeLevel();
    _board.SpawnLevel(_activeLevel.Terrains[_gauntletIndex], _activeLevel.Props[_gauntletIndex], _activeLevel.Units[_gauntletIndex]);
    if (!_testing)
      Effects.ApplySetup(_board);
    Relics.ApplySetup(_board, $"{_activeLevel.Id} {_gauntletIndex}");
    ShowButtons(_startButton, _quitButton);
  }

  // Clear the board and go back to the deck, or to the player's placement from before the last battle
  private void LeaveLevel(bool keepPlacement = false)
  {
    _inLevel = false;
    Music.Play("hub");
    _battle.Stop();
    _board.Clear();
    _combatFx.ClearAll();
    _popup.Close();
    _stats.Reset();
    _activeUnitLayer.Clear();
    _targetedCellsLayer.Clear();

    if (keepPlacement)
      _decksHandler.ReloadAfterLevel(_playerUnitsBeforeBattle);
    else
      _decksHandler.LoadAfterLevel();

    _gridOverlay.SetInteractionLocked(false);
    ShowButtons(_worldMapButton);
    if (!_testing)
      Autosave?.Invoke();
  }

  private void ShowButtons(params Button[] visible)
  {
    foreach (Button button in new[] { _worldMapButton, _startButton, _quitButton, _pauseButton, _surrenderButton })
      button.Visible = visible.Contains(button);
  }

  private void OnQuitLevelPressed()
  {
    if (_testing)
      EndTest();
    else
    {
      EndTournament();
      LeaveLevel();
    }
  }

  // ---- Level editor

  // The editor uses the board, so it can only be opened from the deck screen or the map
  public bool CanOpenEditor => _worldMapButton.Visible && !_hubArea.Active;
  public bool IsEditing => _levelEditor.Visible || _testing;

  public void OpenEditor()
  {
    CloseMap();
    _decksHandler.Suspend();
    ShowButtons();
    _levelEditor.Open();
  }

  private void CloseEditor()
  {
    LeaveEditor();
    ShowButtons(_worldMapButton);
  }

  private void LeaveEditor()
  {
    _levelEditor.Close();
    UpdateProgress();
    _decksHandler.Resume();
  }

  private void TestLevel(LevelInfo level)
  {
    _testing = true;
    LeaveEditor();
    EnterLevel(level);
  }

  private void EndTest()
  {
    _testing = false;
    LeaveLevel();
    _decksHandler.Suspend();
    ShowButtons();
    _levelEditor.Resume();
  }

  // ---- Battle

  private void OnStartBattlePressed()
  {
    if (_board.GetBlockedUnitCells().Any())
    {
      _popup.ShowMessage("You have units placed on blocking terrain or blocking props. Please move those units before starting the level.", ("Okay", _popup.Close));
      return;
    }

    _playerUnitsBeforeBattle = _board.GetUnits(playerSide: true);
    _slotsAtStart = _board.Units.Where(u => u.Side).Sum(u => u.GetOccupiedCells().Count);
    _unitsAtStart = _board.Units.Where(u => u.Side).Select(u => u.Id).ToHashSet();
    _gridOverlay.SetInteractionLocked(true);
    ShowButtons(_pauseButton, _surrenderButton);
    _battle.Rules = _activeLevel.Rules;
    FightLog.Begin(_board.Units);
    _battle.Start();

    // Immediately win or lose when you or the enemy has no units
    if (_board.PlayerUnitsCount == 0)
      Lose();
    else if (_board.EnemyUnitsCount == 0)
      Win();
  }

  private void OnUnitRemoved(Unit unit)
  {
    if (!_battle.Playing)
      _stats.Forget(unit);
  }

  private void OnUnitDied()
  {
    if (_board.EnemyUnitsCount == 0)
      Win();
    else if (_board.PlayerUnitsCount == 0)
      Lose();
  }

  private void OnSurrenderPressed()
  {
    Lose();
  }

  // Keys for the bottom bar's buttons. Each works only while its button is shown and no window covers the game.
  public override void _UnhandledKeyInput(InputEvent @event)
  {
    if (@event is not InputEventKey { Pressed: true, Echo: false } key || key.CtrlPressed || key.AltPressed)
      return;
    if (_dimmer.Visible || GetNode<MainMenu>("CanvasLayer/Menus").IsOpen || _levelEditor.Visible)
      return;

    Button? button = key.Keycode switch
    {
      Key.Space => _startButton.Visible ? _startButton : _pauseButton.Visible ? _pauseButton : null,
      Key.M => _worldMapButton,
      Key.Q => _questsButton,
      Key.R => _relicsButton,
      _ => null,
    };
    if (button != null && button.IsVisibleInTree() && !button.Disabled)
    {
      button.EmitSignal(BaseButton.SignalName.Pressed);
      GetViewport().SetInputAsHandled();
      return;
    }

    // 1 to 7 pick the game speed
    int speed = (int)key.Keycode - (int)Key.Key1;
    if (speed >= 0 && speed < Speeds.Length && _speedButton.IsVisibleInTree())
    {
      OnSpeedSelected(speed);
      GetViewport().SetInputAsHandled();
    }
  }

  private void OnPausePressed()
  {
    _battle.Paused = !_battle.Paused;
    _pauseButton.Text = _battle.Paused ? "Resume" : "Pause";
  }

  private void OnSpeedSelected(long id)
  {
    float speed = Speeds[id];
    _battle.Speed = speed;
    Sfx.SetGameSpeed(speed);
    _speedButton.Text = "Speed: " + _speedButton.GetPopup().GetItemText((int)id);
    // Visual effects shrink with game speed, but not fully, so they stay visible at high speeds
    _combatFx.GameSpeed = speed;
    _combatFx.TimeScale = (float)Mathf.Clamp(1.0 / Mathf.Sqrt(speed), 0.2, 1.4);
  }

  private void EndBattle()
  {
    _battle.End();
    FightLog.End();
    ShowButtons();
    _stats.ShowStats();
  }

  // Coins a lost fight costs
  private const int LossCoins = 20;

  private void Lose()
  {
    if (!_battle.Running)
      return;

    EndBattle();
    Sfx.Play(Sound.Defeat);
    if (_testing)
    {
      _popup.ShowMessage("Defeat", ("Try again", Retry), ("Back to editor", EndTest));
      return;
    }

    int lost = Mathf.Min(LossCoins, Coins);
    UpdateCoins(-lost);
    string title = lost > 0 ? $"Defeat. You lose {lost} coins." : "Defeat";
    if (_activeLevel.Tournament && _tournamentDecks.Count(deck => !_tournamentWinners.Contains(deck)) > 1)
      _popup.ShowMessage(title, ("Try again", Retry), ("Other deck", () =>
      {
        LeaveLevel();
        ChooseRoundDeck();
      }));
    else
      _popup.ShowMessage(title, ("Try again", Retry));
  }

  private void Retry()
  {
    LeaveLevel(keepPlacement: true);
    SetUpLevel(keepPlacement: true);
  }

  private void Win()
  {
    if (!_battle.Running)
      return;

    EndBattle();
    Sfx.Play(Sound.Victory);

    if (_testing)
    {
      _popup.ShowMessage("Victory", ("Back to editor", EndTest), ("Fight again", Retry));
      return;
    }

    if ((_activeLevel.Gauntlet || _activeLevel.Tournament) && _gauntletIndex + 1 < _activeLevel.Units.Count)
    {
      ShowNextGauntletLevel();
      return;
    }

    if (_eventFight is var (eventPlace, eventOption) && _activeLevel.Id == eventPlace.Id + WorldGenerator.EventFightSuffix)
    {
      WinEventFight(eventPlace, eventOption);
      return;
    }

    if (_activeLevel.Id == WorldGenerator.KeeperId)
    {
      Quests.KeeperBeaten = true;
      LeaveLevel();
      EndingScreen.Open(_popup.GetParent().GetParent(), () => { });
      return;
    }

    int otherBossesDefeated = Map.Levels.Values.Count(l => l.Boss && l.Completed && l != _activeLevel);
    bool lastBoss = _activeLevel.Boss && !_activeLevel.Completed && otherBossesDefeated + 1 == BossesToWin;

    bool firstWin = !_activeLevel.Completed;
    int coins = firstWin ? _activeLevel.CoinsReward : _activeLevel.CoinsReward / 2;
    if (_activeLevel.Kind == LevelKind.Elite && firstWin)
    {
      UpdateCoins(coins);
      LevelInfo elite = _activeLevel;
      FinishPlace(elite);
      string eliteNews = QuestNews(elite, firstWin);
      if (eliteNews == "")
        OfferRelics(elite, () => LeaveLevel());
      else
        _popup.ShowMessage($"Victory! You get {coins} coins.{eliteNews}", ("Okay", () => OfferRelics(elite, () => LeaveLevel())));
      return;
    }

    if (_activeLevel.Kind == LevelKind.Fight || !firstWin)
    {
      if (_activeLevel.Tournament)
        EndTournament();
      UpdateCoins(coins);
      FinishPlace(_activeLevel);
      string news = QuestNews(_activeLevel, firstWin);
      _popup.ShowMessage($"Victory! You get {coins} coins.{news}", ("Okay", () => LeaveLevel()));
      return;
    }

    bool gainsSlot = WorldGenerator.IsGatekeeper(_activeLevel);
    string title = gainsSlot ? "Gatekeeper beaten! You gain a unit slot. Choose your reward" : "Victory! Choose your reward";
    if (lastBoss)
      title = $"All five bosses are beaten. The Keeper wants to see you in the hub.\n{title}";
    if (gainsSlot && Map.CountGatekeepersBeaten() == 0)
      title = $"The Scout opens in the hub.\n{title}";
    if (_activeLevel.Tournament)
      EndTournament();
    UpdateCoins(coins);
    FinishPlace(_activeLevel);
    string gateNews = QuestNews(_activeLevel, firstWin);
    Hints.Show("reward", "Rewards", "Choose one unit to keep. Units you lose in a fight are not gone: your collection stays the same, and you can try any fight again.");
    _popup.ShowRewards($"{title}{gateNews}", GetRewards(), reward =>
    {
      _decksHandler.AddUnit(reward);
      LeaveLevel();
    });
  }

  private void ShowNextGauntletLevel()
  {
    if (_activeLevel.Tournament)
    {
      ShowNextTournamentRound();
      return;
    }

    _gauntletIndex++;
    int levelsLeft = _activeLevel.Units.Count - _gauntletIndex;
    string levelText = levelsLeft > 1 ? "levels" : "level";
    _popup.ShowMessage($"You won level {_gauntletIndex} of the gauntlet.\n{levelsLeft} more {levelText} to go.", ("Next level", () =>
    {
      LeaveLevel();
      SetUpLevel();
    }));
  }

  // The deck that won is done for this tournament
  private void ShowNextTournamentRound()
  {
    _tournamentWinners.Add(_roundDeck);
    _gauntletIndex++;
    int rounds = _activeLevel.Units.Count;
    _popup.ShowMessage($"You won round {_gauntletIndex} of {rounds} with {_roundDeck}.", ("Next round", () =>
    {
      LeaveLevel();
      ChooseRoundDeck();
    }));
  }

  // Levels without fixed rewards offer 3 random units of the level
  private List<UnitInfo> GetRewards()
  {
    if (_activeLevel.Rewards.Count > 0)
      return _activeLevel.Rewards;

    List<UnitInfo> levelUnits = _board.LevelUnits;
    List<int> indices = new();
    while (indices.Count < Mathf.Min(3, levelUnits.Count))
    {
      int index = _rng.Next(0, levelUnits.Count);
      if (!indices.Contains(index))
        indices.Add(index);
    }
    return indices.Select(index => levelUnits[index]).ToList();
  }

  private void CompleteLevel()
  {
    _activeLevel.Completed = true;
    UpdateProgress();
    Map.ShowCompleted(_activeLevel);
  }

  public void UpdateCoins(int amount, bool silent = false)
  {
    Coins += amount;
    _coinsCounter.Text = Coins.ToString();
    // The starting coins come in before the world is ready, so they are silent too
    if (amount != 0 && !silent && IsNodeReady())
      Sfx.Play(amount > 0 ? Sound.Coin : Sound.Spend);
  }
}
