using Godot;
using Godot.NativeInterop;
using System;
using System.Linq;

public partial class LevelInfoContainer : PanelContainer
{
  private Label _name = null!;
  private Label _hint = null!;
  private string _mapHint = "";
  private VBoxContainer _details = null!;
  private HFlowContainer _tags = null!;
  private VBoxContainer _units = null!;
  private VBoxContainer _rewards = null!;
  private Control _unitsLabel = null!;
  private Control _unitsPanel = null!;
  private Control _rewardsLabel = null!;
  private Control _rewardsPanel = null!;
  private Button _startLevelButton = null!;
  private string _unitsSelectionScenePath = "res://scenes/units/unit_selection.tscn";
  private LevelInfo _activeLevel = null!;

  [Signal]
  public delegate void StartLevelPressedEventHandler(LevelInfo levelInfo);

  // Called when the node enters the scene tree for the first time.
  public override void _Ready()
  {
    _name = GetNode<Label>("Content/Name");
    _hint = GetNode<Label>("Content/Hint");
    _mapHint = _hint.Text;
    _details = GetNode<VBoxContainer>("Content/Details");
    _tags = GetNode<HFlowContainer>("Content/Details/Tags");
    _units = GetNode<VBoxContainer>("Content/Details/UnitsPanel/Units/VBoxContainer");
    _unitsLabel = GetNode<Control>("Content/Details/UnitsLabel");
    _unitsPanel = GetNode<Control>("Content/Details/UnitsPanel");
    _rewardsLabel = GetNode<Control>("Content/Details/RewardsLabel");
    _rewardsPanel = GetNode<Control>("Content/Details/RewardsPanel");
    _rewards = GetNode<VBoxContainer>("Content/Details/RewardsPanel/Rewards/VBoxContainer");
    _startLevelButton = GetNode<Button>("Content/StartLevelButton");

    _startLevelButton.Pressed += OnStartLevelButtonPressed;
  }

  private void DisplayUnits(LevelInfo levelInfo)
  {
    // Clear previous units
    foreach (Node child in _units.GetChildren())
      child.Free();

    // Show separate list of units for every level in the gauntlet
    if (levelInfo.Gauntlet || levelInfo.Tournament)
    {
      int levelIndex = 1;
      foreach (UnitInfo[,] grid in levelInfo.Units)
      {
        Label levelLabel = new();
        levelLabel.Text = levelInfo.Tournament ? $"Round {levelIndex++}" : $"Level {levelIndex++}";
        _units.AddChild(levelLabel);

        System.Collections.Generic.Dictionary<string, (UnitInfo info, int count)> unitCounts = new();
        foreach (UnitInfo unit in grid)
        {
          if (unit == null) continue;
          if (unitCounts.ContainsKey(unit.Name))
            unitCounts[unit.Name] = (unit, unitCounts[unit.Name].count + 1);
          else
            unitCounts[unit.Name] = (unit, 1);
        }

        foreach (var entry in unitCounts.Values)
        {
          PackedScene unitGuiScene = GD.Load<PackedScene>(_unitsSelectionScenePath);
          UnitGui unitGui = unitGuiScene.Instantiate<UnitGui>();
          unitGui.Info = entry.info;
          unitGui.Amount = entry.count;
          unitGui.Draggable = false;
          _units.AddChild(unitGui);
        }
      }
    }
    else
    {
      System.Collections.Generic.Dictionary<string, (UnitInfo info, int count)> unitCounts = new();
      foreach (UnitInfo[,] grid in levelInfo.Units)
      {
        foreach (UnitInfo unit in grid)
        {
          if (unit == null) continue;
          if (unitCounts.ContainsKey(unit.Name))
            unitCounts[unit.Name] = (unit, unitCounts[unit.Name].count + 1);
          else
            unitCounts[unit.Name] = (unit, 1);
        }
      }

      foreach (var entry in unitCounts.Values)
      {
        PackedScene unitGuiScene = GD.Load<PackedScene>(_unitsSelectionScenePath);
        UnitGui unitGui = unitGuiScene.Instantiate<UnitGui>();
        unitGui.Info = entry.info;
        unitGui.Amount = entry.count;
        unitGui.Draggable = false;
        _units.AddChild(unitGui);
      }
    }
  }

  private void DisplayRewards(LevelInfo levelInfo)
  {
    // Clear previous rewards
    foreach (Node child in _rewards.GetChildren())
      child.Free();

    if (levelInfo.HasBattle)
    {
      Label coinsRewardLabel = new();
      coinsRewardLabel.Text = levelInfo.Completed ? $"{levelInfo.CoinsReward / 2} coins for a replay" : $"{levelInfo.CoinsReward} coins";
      coinsRewardLabel.AutowrapMode = TextServer.AutowrapMode.Word;
      _rewards.AddChild(coinsRewardLabel);
    }

    if (levelInfo.Rewards.Count > 0 && !(levelInfo.HasBattle && levelInfo.Completed))
    {
      Label unitRewardsLabel = new();
      unitRewardsLabel.Text = levelInfo.Kind == LevelKind.Shop ? "For sale:" : levelInfo.HasBattle ? "Plus one of these units:" : "One of these units joins you:";
      unitRewardsLabel.AutowrapMode = TextServer.AutowrapMode.Word;
      _rewards.AddChild(unitRewardsLabel);

      foreach (UnitInfo reward in levelInfo.Rewards)
      {
        HBoxContainer row = new();

        PackedScene unitGuiScene = GD.Load<PackedScene>(_unitsSelectionScenePath);
        UnitGui unitGui = unitGuiScene.Instantiate<UnitGui>();
        unitGui.Info = reward;
        unitGui.Amount = 1;
        unitGui.Draggable = false;
        row.AddChild(unitGui);

        _rewards.AddChild(row);
      }
    }
  }

  public void ClearInfo()
  {
    _activeLevel = null!;
    _name.Text = "World map";
    _hint.SizeFlagsVertical = SizeFlags.ExpandFill;
    _hint.Text = _mapHint;
    _hint.Show();
    _details.Hide();
    _startLevelButton.Disabled = true;
  }

  // A level that cannot be played yet has a text that tells why
  public void DisplayInfo(LevelInfo levelInfo, string lockedText)
  {
    _activeLevel = levelInfo;
    _name.Text = levelInfo.Name.Replace("\n", " - ");
    bool locked = lockedText != "";
    _hint.SizeFlagsVertical = locked ? SizeFlags.Fill : SizeFlags.ExpandFill;
    _hint.Visible = locked;
    _hint.Text = locked ? lockedText : _mapHint;
    _details.Show();
    _startLevelButton.Disabled = locked;
    _startLevelButton.Text = levelInfo.Kind switch
    {
      LevelKind.Hub => "Open hub",
      LevelKind.Recruit or LevelKind.Shop or LevelKind.Treasure or LevelKind.Event => "Visit",
      _ => levelInfo.Completed ? "Replay level" : "Start level",
    };
    _unitsLabel.Visible = levelInfo.HasBattle;
    _unitsPanel.Visible = levelInfo.HasBattle;
    _rewardsLabel.Visible = levelInfo.Kind is not (LevelKind.Hub or LevelKind.Event);
    _rewardsPanel.Visible = levelInfo.Kind is not (LevelKind.Hub or LevelKind.Event);
    // Without enemy units, the rewards take the whole panel, so every unit of a shop or camp fits
    _rewardsPanel.SizeFlagsVertical = levelInfo.HasBattle ? SizeFlags.Fill : SizeFlags.ExpandFill;

    string type = levelInfo.Kind == LevelKind.Hub ? "Your base" : levelInfo.Kind == LevelKind.Recruit ? "Recruit camp" : levelInfo.Kind == LevelKind.Shop ? "Shop" : levelInfo.Kind == LevelKind.Treasure ? "Treasure: a relic" : levelInfo.Kind == LevelKind.Event ? "Event" : levelInfo.Kind == LevelKind.Elite ? "Elite: a choice of 2 relics" : levelInfo.Boss ? "Boss" : levelInfo.Tournament ? $"Tournament, {levelInfo.Units.Count} rounds" : levelInfo.Gauntlet ? $"Gauntlet, {levelInfo.Units.Count} levels" : WorldGenerator.IsGatekeeper(levelInfo) ? "Gatekeeper" : "Fight";
    System.Collections.Generic.List<string> tags = [type];
    if (Quests.IsTarget(levelInfo))
      tags.Add($"Quest: {Quests.Line(levelInfo.LevelSection).Steps[levelInfo.QuestStep].Name}");
    if (levelInfo.Challenge != "")
      tags.Add(levelInfo.ChallengeDone ? "Challenge met" : $"Challenge: {Quests.Describe(levelInfo.Challenge, levelInfo.Tier)}, {Quests.ChallengeCoins(levelInfo.Tier)} coins");
    tags.AddRange(levelInfo.Rules.Select(r => $"Rule: {LevelRules.Get(r).Name}, {LevelRules.Get(r).Description}"));
    if (levelInfo.Tournament)
      tags.Add($"Submit {levelInfo.Units.Count} decks without shared units");
    if (levelInfo.Completed)
      tags.Add("Completed");
    UiHelpers.ShowTags(_tags, tags);

    DisplayUnits(levelInfo);
    DisplayRewards(levelInfo);
  }

  private void OnStartLevelButtonPressed()
  {
    EmitSignal(SignalName.StartLevelPressed, _activeLevel);
  }
}
