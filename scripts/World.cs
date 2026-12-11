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
}
