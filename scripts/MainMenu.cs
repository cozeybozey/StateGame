using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public partial class MainMenu : Control
{
  private PanelContainer _mainMenuPanel = null!;
  private Button _optionsButton = null!;
  private Button _saveGameButton = null!;
  private Button _loadGameButton = null!;
  private Button _quitGameButton = null!;
  private Button _levelEditorButton = null!;
  private Button _closeButton = null!;

  private PanelContainer _saveGamePanel = null!;
  private LineEdit _saveName = null!;
  private Button _confirmSaveButton = null!;
  private Button _cancelSaveButton = null!;

  private PanelContainer _saveGamesPanel = null!;
  private VBoxContainer _saveGames = null!;
  private Label _saveGamesLabel = null!;
  private Button _cancelSaveGamesButton = null!;

  private ColorRect _dimmer = null!;
  private Control _startScreen = null!;
  private PanelContainer _settingsPanel = null!;
  // Settings opened from the in-game menu return to it when closed
  private bool _settingsFromMenu;
  private DecksHandler _decksHandler = null!;
  private World _world = null!;

  // Written into every save; raise it when the save format changes so loading can convert older saves
  private const int SaveVersion = 1;
  private const string AutosaveFile = "Autosave.json";

  // Whether any menu covers the game, so game shortcuts wait
  public bool IsOpen => _startScreen.Visible || _mainMenuPanel.Visible || _settingsPanel.Visible || _saveGamePanel.Visible || _saveGamesPanel.Visible;

  // Called when the node enters the scene tree for the first time.
  public override void _Ready()
  {
    ErrorReport.Install();
    ErrorReport.FirstError += () => Hints.Show("error_report", "Something went wrong",
      "The game ran into an error and wrote down what happened. You can keep playing. To help fix it, open Settings and press Copy error report, then send the text to the developer.");
    _dimmer = GetNode<ColorRect>("Dimmer");
    _mainMenuPanel = GetNode<PanelContainer>("MainMenu");
    _optionsButton = GetNode<Button>("MainMenu/Buttons/OptionsButton");
    _saveGameButton = GetNode<Button>("MainMenu/Buttons/SaveGameButton");
    _loadGameButton = GetNode<Button>("MainMenu/Buttons/LoadGameButton");
    _quitGameButton = GetNode<Button>("MainMenu/Buttons/QuitGameButton");
    _levelEditorButton = GetNode<Button>("MainMenu/Buttons/LevelEditorButton");
    _closeButton = GetNode<Button>("MainMenu/Buttons/CloseButton");

    _saveGamePanel = GetNode<PanelContainer>("SaveGamePanel");
    _saveName = GetNode<LineEdit>("SaveGamePanel/VBoxContainer/SaveName");
    _confirmSaveButton = GetNode<Button>("SaveGamePanel/VBoxContainer/Buttons/Confirm");
    _cancelSaveButton = GetNode<Button>("SaveGamePanel/VBoxContainer/Buttons/Cancel");

    _saveGamesPanel = GetNode<PanelContainer>("SaveGamesPanel");
    _saveGames = GetNode<VBoxContainer>("SaveGamesPanel/VBoxContainer/ScrollContainer/SaveGames");
    _saveGamesLabel = GetNode<Label>("SaveGamesPanel/VBoxContainer/Label");
    _cancelSaveGamesButton = GetNode<Button>("SaveGamesPanel/VBoxContainer/Cancel");

    _decksHandler = GetTree().CurrentScene.GetNode<DecksHandler>("CanvasLayer/SelectionUi/HBoxContainer/DecksHandler");
    _world = GetNode<World>("/root/World");
    _world.Autosave += () => SaveGame("user://" + AutosaveFile, inBackground: true);

    _optionsButton.Pressed += OnOptionsButtonPressed;
    _saveGameButton.Pressed += OnSaveGameButtonPressed;
    _loadGameButton.Pressed += OnLoadGameButtonPressed;
    _quitGameButton.Pressed += OnQuitGameButtonPressed;
    _levelEditorButton.Pressed += OnLevelEditorButtonPressed;

    // Levels are stored in the project, which an exported game can't write to
    _levelEditorButton.Visible = OS.HasFeature("editor");
    _closeButton.Pressed += OnCloseButtonPressed;
    _confirmSaveButton.Pressed += OnConfirmSaveButtonPressed;
    _cancelSaveButton.Pressed += OnCancelSaveButtonPressed;
    _cancelSaveGamesButton.Pressed += OnCancelSaveGamesButtonPressed;
    MouseFilter = MouseFilterEnum.Ignore;

    Settings.Load();
    // The project keeps its working name so saves stay in the same folder; players see the game's name
    if (DisplayServer.GetName() != "headless")
      DisplayServer.WindowSetTitle(GameTitle);
    Sfx.Init(GetTree());
    Music.Init(GetTree());
    Music.Play("hub");
    _optionsButton.Disabled = false;
    _optionsButton.TooltipText = "";
    BuildStartScreen();
    BuildSettingsPanel();
  }

  public const string GameTitle = "Pentarch";

  // Shown when the game launches, over the freshly made world
  private void BuildStartScreen()
  {
    _startScreen = new ColorRect { Color = GamePalette.Background, MouseFilter = MouseFilterEnum.Stop };
    _startScreen.SetAnchorsPreset(LayoutPreset.FullRect);
    StartScreenArt art = new();
    art.SetAnchorsPreset(LayoutPreset.FullRect);
    _startScreen.AddChild(art);

    VBoxContainer column = new() { Alignment = BoxContainer.AlignmentMode.Center };
    column.SetAnchorsPreset(LayoutPreset.FullRect);
    column.AddThemeConstantOverride("separation", 10);
    _startScreen.AddChild(column);

    // The pixel logo, drawn at four screen pixels per art pixel
    Texture2D logo = GD.Load<Texture2D>("res://sprites/icon/logo.png");
    column.AddChild(new TextureRect
    {
      Texture = logo,
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      TextureFilter = TextureFilterEnum.Nearest,
      CustomMinimumSize = logo.GetSize() * 2,
      TooltipText = GameTitle,
    });
    column.AddChild(new Label { Text = "Build an army, place it well, and watch it fight", ThemeTypeVariation = "MutedLabel", HorizontalAlignment = HorizontalAlignment.Center });
    column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 24) });

    string? latest = LatestSave();
    if (latest != null)
      AddStartButton(column, "Continue", true, () =>
      {
        LoadGame("user://" + latest);
        _startScreen.Hide();
      }).TooltipText = latest.Replace(".json", "");
    AddStartButton(column, "New game", latest == null, () => ShowIntro(column));
    AddStartButton(column, "Load game", false, OnLoadGameButtonPressed);
    AddStartButton(column, "Settings", false, () => ShowSettings(fromMenu: false));
    AddStartButton(column, "Quit", false, OnQuitGameButtonPressed);

    // Under the dimmer and the menus, so loading and settings open dimmed on top of it
    Label version = new() { Text = "v" + ProjectSettings.GetSetting("application/config/version").AsString(), ThemeTypeVariation = "MutedLabel" };
    version.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.KeepSize, 12);
    version.GrowHorizontal = GrowDirection.Begin;
    version.GrowVertical = GrowDirection.Begin;
    _startScreen.AddChild(version);
    AddChild(_startScreen);
    MoveChild(_startScreen, _dimmer.GetIndex());
  }

  // A few lines on the world before a new game begins
  private void ShowIntro(Control menu)
  {
    menu.Hide();
    PanelContainer panel = new() { CustomMinimumSize = new Vector2(560, 0) };
    panel.SetAnchorsPreset(LayoutPreset.Center);
    panel.GrowHorizontal = GrowDirection.Both;
    panel.GrowVertical = GrowDirection.Both;
    VBoxContainer rows = new();
    rows.AddThemeConstantOverride("separation", 14);
    panel.AddChild(rows);
    rows.AddChild(new Label { Text = GameTitle, ThemeTypeVariation = "TitleLabel", HorizontalAlignment = HorizontalAlignment.Center });
    foreach (string paragraph in new[]
    {
      "The world is split into five realms: Earth, Heaven, the Future, the Graveyard and Hell. Lately the ground has been shaking, and their armies clash wherever the realms meet.",
      "At the centre lies the hub, where the Keeper has watched over the realms for longer than anyone remembers. The Keeper asks you to find out what is causing the disturbance.",
      "Gather units, build decks and place your army on the board. Once a fight starts you only watch: where you put each unit decides the battle.",
    })
      rows.AddChild(new Label { Text = paragraph, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(520, 0) });
    Button begin = UiHelpers.MakeButton("Begin", primary: true);
    begin.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
    begin.CustomMinimumSize = new Vector2(200, 42);
    begin.Pressed += () =>
    {
      _startScreen.Hide();
      panel.QueueFree();
      menu.Show();
    };
    rows.AddChild(begin);
    _startScreen.AddChild(panel);
  }

  private static Button AddStartButton(
VBoxContainer column, string text, bool primary, Action onPressed)
  {
    Button button = UiHelpers.MakeButton(text, primary);
    button.CustomMinimumSize = new Vector2(240, 42);
    button.Pressed += onPressed;
    column.AddChild(button);
    return button;
  }

  // The save file written most recently, or null without saves
  private static string? LatestSave()
  {
    using DirAccess dir = DirAccess.Open("user://");
    if (dir == null)
      return null;
    return dir.GetFiles().Where(file => file.EndsWith(".json"))
      .OrderByDescending(file => FileAccess.GetModifiedTime("user://" + file))
      .FirstOrDefault();
  }

  private void BuildSettingsPanel()
  {
    _settingsPanel = new PanelContainer { ThemeTypeVariation = "ModalPanel", Visible = false, CustomMinimumSize = new Vector2(360, 0) };
    _settingsPanel.SetAnchorsPreset(LayoutPreset.Center);
    _settingsPanel.GrowHorizontal = GrowDirection.Both;
    _settingsPanel.GrowVertical = GrowDirection.Both;

    VBoxContainer rows = new();
    rows.AddThemeConstantOverride("separation", 12);
    _settingsPanel.AddChild(rows);
    rows.AddChild(new Label { Text = "Settings", ThemeTypeVariation = "TitleLabel", HorizontalAlignment = HorizontalAlignment.Center });

    rows.AddChild(VolumeRow("Master volume", Settings.MasterVolume, value => Settings.MasterVolume = value));
    rows.AddChild(VolumeRow("Sound effects", Settings.EffectsVolume, value => Settings.EffectsVolume = value));
    rows.AddChild(VolumeRow("Music", Settings.MusicVolume, value => Settings.MusicVolume = value));

    CheckBox fullscreen = new() { Text = "Fullscreen", ButtonPressed = Settings.Fullscreen };
    fullscreen.Toggled += on =>
    {
      Settings.Fullscreen = on;
      Settings.Apply();
      Settings.ApplyWindowSize();
    };
    rows.AddChild(fullscreen);

    rows.AddChild(OptionRow("Window size", Settings.WindowSizes.Select(s => $"{s.X} × {s.Y}"), Array.IndexOf(Settings.WindowSizes, Settings.WindowSize), index =>
    {
      Settings.WindowSize = Settings.WindowSizes[index];
      Settings.ApplyWindowSize();
    }));
    rows.AddChild(OptionRow("Starting speed", World.SpeedNames, Settings.DefaultSpeed, index => Settings.DefaultSpeed = index));

    HBoxContainer textRow = new();
    textRow.AddChild(new Label { Text = "Text size", CustomMinimumSize = new Vector2(130, 0) });
    OptionButton textSize = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    foreach ((string name, float scale) in Settings.TextScales)
      textSize.AddItem(name);
    textSize.Selected = Math.Max(0, Array.FindIndex(Settings.TextScales, s => Mathf.IsEqualApprox(s.Scale, Settings.TextScale)));
    textSize.ItemSelected += index =>
    {
      Settings.TextScale = Settings.TextScales[index].Scale;
      Settings.Apply();
      Settings.Save();
    };
    textRow.AddChild(textSize);
    rows.AddChild(textRow);

    Button tips = UiHelpers.MakeButton("Show tips again");
    tips.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    tips.Pressed += () =>
    {
      Hints.Reset();
      tips.Text = "Tips will show again";
      tips.Disabled = true;
    };
    rows.AddChild(tips);

    HBoxContainer reportRow = new();
    reportRow.AddThemeConstantOverride("separation", 8);
    Button copyReport = UiHelpers.MakeButton("Copy error report");
    copyReport.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    copyReport.TooltipText = "Copies the game's version and this session's errors, to send to the developer";
    copyReport.Pressed += () =>
    {
      DisplayServer.ClipboardSet(ErrorReport.Text());
      copyReport.Text = ErrorReport.Count == 0 ? "Copied (no errors)" : "Copied";
    };
    reportRow.AddChild(copyReport);
    Button openFolder = UiHelpers.MakeButton("Open log folder");
    openFolder.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    openFolder.TooltipText = "Opens the folder with errors.txt, the logs and the saves";
    openFolder.Pressed += ErrorReport.OpenFolder;
    reportRow.AddChild(openFolder);
    rows.AddChild(reportRow);

    rows.AddChild(new Label
    {
      Text = "Keys: Space starts or pauses a battle, 1 to 7 set the speed, M opens the world map, Q the quests, R the relics, Esc the menu.",
      ThemeTypeVariation = "MutedLabel",
      AutowrapMode = TextServer.AutowrapMode.WordSmart,
      CustomMinimumSize = new Vector2(320, 0),
    });

    Button close = UiHelpers.MakeButton("Done", primary: true);
    close.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    close.Pressed += CloseSettings;
    rows.AddChild(close);

    AddChild(_settingsPanel);
  }

  // A setting picked from a list; the choice is saved right away
  private static HBoxContainer OptionRow(string name, IEnumerable<string> options, int selected, Action<int> set)
  {
    HBoxContainer row = new();
    row.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(130, 0) });
    OptionButton choice = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    foreach (string option in options)
      choice.AddItem(option);
    choice.Selected = Math.Max(0, selected);
    choice.ItemSelected += index =>
    {
      set((int)index);
      Settings.Save();
    };
    row.AddChild(choice);
    return row;
  }

  private static HBoxContainer VolumeRow(
string name, float value, Action<float> set)
  {
    HBoxContainer row = new();
    row.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(130, 0) });
    HSlider slider = new() { MinValue = 0, MaxValue = 1, Step = 0.05, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    Label percent = new() { Text = $"{Mathf.RoundToInt(value * 100)}%", CustomMinimumSize = new Vector2(44, 0), HorizontalAlignment = HorizontalAlignment.Right };
    slider.ValueChanged += newValue =>
    {
      set((float)newValue);
      percent.Text = $"{Mathf.RoundToInt(newValue * 100)}%";
      Settings.Apply();
    };
    // A sample after letting go of the slider, to hear the new volume
    slider.DragEnded += _ => Sfx.Play(Sound.Coin);
    row.AddChild(slider);
    row.AddChild(percent);
    return row;
  }

  private void ShowSettings(bool fromMenu)
  {
    _settingsFromMenu = fromMenu;
    _mainMenuPanel.Hide();
    _settingsPanel.Show();
  }

  private void CloseSettings()
  {
    Settings.Save();
    _settingsPanel.Hide();
    if (_settingsFromMenu)
      _mainMenuPanel.Show();
  }

  // Escape closes the open menu, or opens the in-game menu when none is open
  public override void _UnhandledInput(InputEvent @event)
  {
    if (!@event.IsActionPressed("ui_cancel"))
      return;
    if (_settingsPanel.Visible)
      CloseSettings();
    else if (_saveGamePanel.Visible)
      OnCancelSaveButtonPressed();
    else if (_saveGamesPanel.Visible)
      OnCancelSaveGamesButtonPressed();
    else if (!_startScreen.Visible)
      _mainMenuPanel.Visible = !_mainMenuPanel.Visible;
    GetViewport().SetInputAsHandled();
  }

  // Called every frame. 'delta' is the elapsed time since the previous frame.
  public override void _Process(double delta)
  {
    _dimmer.Visible = _mainMenuPanel.Visible || _saveGamesPanel.Visible || _saveGamePanel.Visible || _settingsPanel.Visible;
    _levelEditorButton.Disabled = !_world.CanOpenEditor;
    _loadGameButton.Disabled = _world.IsEditing;
  }

  private void OnOptionsButtonPressed()
  {
    ShowSettings(fromMenu: true);
  }

  private void OnSaveGameButtonPressed()
  {
    _mainMenuPanel.Hide();
    PopulateSaveFiles(forSaving:true);
    _saveGamesLabel.Text = "Save Game";
    _saveGamesPanel.Show();
    Button button = new();
    button.Text = "New save...";
    button.CustomMinimumSize = new Vector2(0, 36);
    button.Pressed += () => OnNewSaveGameButtonPressed();
    _saveGames.AddChild(button);
  }

  private void OnNewSaveGameButtonPressed()
  {
    _saveGamesPanel.Hide();
    _saveGamePanel.Show();
    _saveName.GrabFocus();
  }

  private void OnConfirmSaveButtonPressed()
  {
    SaveGame("user://" + _saveName.Text + ".json");
    _saveName.Text = "";
    _saveGamePanel.Hide();
    _saveGamesPanel.Hide();
  }

  private void OnCancelSaveButtonPressed()
  {
    _saveName.Text = "";
    _saveGamePanel.Hide();
  }

  private void PopulateSaveFiles(bool forSaving = false)
  {
    // Clear existing buttons
    foreach (Node child in _saveGames.GetChildren())
      child.QueueFree();

    using var dir = DirAccess.Open("user://");
    if (dir == null) return;

    dir.ListDirBegin();
    string fileName = dir.GetNext();
    while (fileName != "")
    {
      if (!dir.CurrentIsDir() && fileName.EndsWith(".json"))
      {
        string captured = fileName;
        Button button = new();
        button.Text = fileName.Replace(".json", "");
        button.CustomMinimumSize = new Vector2(0, 36);
        button.Pressed += () => OnSaveFileSelected(captured, forSaving);
        _saveGames.AddChild(button);
      }
      fileName = dir.GetNext();
    }
    dir.ListDirEnd();
  }

  private void OnSaveFileSelected(string fileName, bool forSaving)
  {
    if (forSaving)
      SaveGame("user://" + fileName);
    else
    {
      LoadGame("user://" + fileName);
      _startScreen.Hide();
    }
    _saveGamesPanel.Hide();
  }

  private void OnLoadGameButtonPressed()
  {
    _mainMenuPanel.Hide();
    PopulateSaveFiles();
    _saveGamesLabel.Text = "Load Game";
    _saveGamesPanel.Show();
  }

  // The autosave is written after the last one is done
  private System.Threading.Tasks.Task _backgroundSave = System.Threading.Tasks.Task.CompletedTask;

  // In the background the text is made and written on another thread, compact and through a temporary file,
  // so the game does not stall and a save cut off halfway never replaces a whole one
  private void SaveGame(string filePath, bool inBackground = false)
  {
    var saveData = new Godot.Collections.Dictionary();

    // Save decks
    var decksData = new Godot.Collections.Dictionary();
    foreach (var deck in _decksHandler.Decks)
    {
      var grid = new Godot.Collections.Array();
      for (int y = 0; y < GlobalConstants.GridSize.Y; y++)
        for (int x = 0; x < GlobalConstants.GridSize.X; x++)
        {
          UnitInfo unit = deck.Value[x, y];
          if (unit == null) continue;
          var unitData = new Godot.Collections.Dictionary()
                {
                    { "x", x },
                    { "y", y },
                    { "id", unit.Id },
                };
          grid.Add(unitData);
        }
      decksData[deck.Key] = grid;
    }
    saveData["decks"] = decksData;

    // Save available units
    var availableUnitsData = new Godot.Collections.Array();
    foreach (UnitInfo unitInfo in _decksHandler.AvailableUnits)
    {
      var unitData = new Godot.Collections.Dictionary()
                {
                    { "id", unitInfo.Id },
                    { "amount", _decksHandler.AmountPerUnit[unitInfo.Id] },
                };
      availableUnitsData.Add(unitData);
    }
    saveData["units"] = availableUnitsData;

    // Save levels
    var levelsData = new Godot.Collections.Dictionary();
    foreach (var level in _world.Map.Levels)
    {
      var unitGrids = new Godot.Collections.Array();
      var terrainGrids = new Godot.Collections.Array();
      var propGrids = new Godot.Collections.Array();
      for (int gauntletIndex = 0; gauntletIndex < level.Value.Units.Count; gauntletIndex++)
      {
        var unitsGrid = new Godot.Collections.Array();
        var terrainGrid = new Godot.Collections.Array();
        var propsGrid = new Godot.Collections.Array();
        for (int y = 0; y < GlobalConstants.GridSize.Y; y++)
        {
          for (int x = 0; x < GlobalConstants.GridSize.X; x++)
          {
            // Save units
            UnitInfo unit = level.Value.Units[gauntletIndex][x, y];
            if (unit != null)
            {
              Godot.Collections.Dictionary unitEntry = new()
              {
                  { "x", x },
                  { "y", y },
                  { "id", unit.Id },
              };
              if (unit.Upgraded)
                unitEntry["upgraded"] = true;
              unitsGrid.Add(unitEntry);
            }

            // Save terrain
            TerrainInfo terrain = level.Value.Terrains[gauntletIndex][x, y];
            if (terrain != null)
            {
              terrainGrid.Add(new Godot.Collections.Dictionary()
              {
                  { "x", x },
                  { "y", y },
                  { "id", terrain.Id },
              });
            }

            // Save props
            PropInfo prop = level.Value.Props[gauntletIndex][x, y];
            if (prop != null)
            {
              propsGrid.Add(new Godot.Collections.Dictionary()
              {
                  { "x", x },
                  { "y", y },
                  { "id", prop.Id },
              });
            }
          }
        }
        unitGrids.Add(unitsGrid);
        terrainGrids.Add(terrainGrid);
        propGrids.Add(propsGrid);
      }

      var rewardsList = new Godot.Collections.Array();
      foreach (UnitInfo reward in level.Value.Rewards)
        rewardsList.Add(reward.Id);

      var nextNodesList = new Godot.Collections.Array();
      foreach (string nextNode in level.Value.NextNodes)
        nextNodesList.Add(nextNode);

      var levelData = new Godot.Collections.Dictionary()
        {
            { "id", level.Value.Id },
            { "name", level.Value.Name },
            { "completed", level.Value.Completed },
            { "unlocked", level.Value.Unlocked },
            { "layer", level.Value.Layer },
            { "layerIndex", level.Value.LayerIndex },
            { "boss", level.Value.Boss },
            { "gauntlet", level.Value.Gauntlet },
            { "tournament", level.Value.Tournament },
            { "kind", level.Value.Kind },
            { "event", level.Value.EventId },
            { "questStep", level.Value.QuestStep },
            { "challenge", level.Value.Challenge },
            { "challengeDone", level.Value.ChallengeDone },
            { "rules", new Godot.Collections.Array(level.Value.Rules.Select(r => Variant.From(r))) },
            { "tier", level.Value.Tier },
            { "rewards", rewardsList },
            { "coinsReward", level.Value.CoinsReward},
            { "levelSection", level.Value.LevelSection},
            { "nextNodes", nextNodesList },
            { "terrains", terrainGrids },
            { "props", propGrids },
            { "units", unitGrids },
        };
      levelsData[level.Key] = levelData;
    }
    saveData["levels"] = levelsData;

    var amountOfNodesPerLayerPerSection = new Godot.Collections.Array();
    for (int layer = 0; layer < _world.Map.NodesPerLayer.GetLength(0); layer++)
    {
      var sectionArray = new Godot.Collections.Array();
      for (int section = 0; section < _world.Map.NodesPerLayer.GetLength(1); section++)
        sectionArray.Add(_world.Map.NodesPerLayer[layer, section]);
      amountOfNodesPerLayerPerSection.Add(sectionArray);
    }
    saveData["amountOfNodesPerLayerPerSection"] = amountOfNodesPerLayerPerSection;
    saveData["version"] = SaveVersion;
    saveData["coins"] = _world.Coins;
    saveData["hub"] = _world.Hub.Save();
    saveData["effects"] = Effects.Save();
    saveData["quests"] = Quests.Save();
    saveData["relics"] = new Godot.Collections.Array(Relics.Owned.Select(r => Variant.From(r)));

    if (inBackground)
    {
      string path = ProjectSettings.GlobalizePath(filePath);
      _backgroundSave = _backgroundSave.ContinueWith(_ =>
      {
        System.IO.File.WriteAllText(path + ".tmp", Json.Stringify(saveData));
        System.IO.File.Move(path + ".tmp", path, overwrite: true);
      });
      return;
    }

    string json = Json.Stringify(saveData, "\t");
    using var file = FileAccess.Open(filePath, FileAccess.ModeFlags.Write);
    file.StoreString(json);

    GD.Print("Game saved.");
  }

  private void LoadGame(string filePath)
  {
    if (!FileAccess.FileExists(filePath))
    {
      GD.Print("No save file found.");
      return;
    }

    using var file = FileAccess.Open(filePath, FileAccess.ModeFlags.Read);
    string json = file.GetAsText();
    var saveData = Json.ParseString(json).AsGodotDictionary();

    // Grid cells are null when empty, and a unit or prop that no longer exists leaves its cell empty

    // Load decks
    _decksHandler.Decks.Clear();
    var decksData = saveData["decks"].AsGodotDictionary();
    foreach (var deckKey in decksData.Keys)
    {
      string deckName = deckKey.AsString();
      _decksHandler.Decks[deckName] = new UnitInfo[GlobalConstants.GridSize.X, GlobalConstants.GridSize.Y];
      var grid = decksData[deckKey].AsGodotArray();
      foreach (var unitEntry in grid)
      {
        var unitData = unitEntry.AsGodotDictionary();
        int x = unitData["x"].AsInt32();
        int y = unitData["y"].AsInt32();
        string id = unitData["id"].AsString();
        _decksHandler.Decks[deckName][x, y] = GlobalConstants.FindUnit(id)!;
      }
    }

    // Load available units
    _decksHandler.AvailableUnits.Clear();
    _decksHandler.AmountPerUnit.Clear();
    var availableUnitsData = saveData["units"].AsGodotArray();
    foreach (var unitEntry in availableUnitsData)
    {
      var unitData = unitEntry.AsGodotDictionary();
      string id = unitData["id"].AsString();
      int amount = unitData["amount"].AsInt32();
      if (GlobalConstants.FindUnit(id) is not UnitInfo unitInfo)
        continue;
      _decksHandler.AvailableUnits.Add(unitInfo);
      _decksHandler.AmountPerUnit[id] = amount;
    }
    _decksHandler.LoadDecks();

    // Load levels
    var levelsData = saveData["levels"].AsGodotDictionary();
    _world.Map.Levels.Clear();

    foreach (var levelKey in levelsData.Keys)
    {
      string levelId = levelKey.AsString();
      var levelData = levelsData[levelKey].AsGodotDictionary();

      List<UnitInfo> rewards = new();
      foreach (var rewardEntry in levelData["rewards"].AsGodotArray())
        if (GlobalConstants.FindUnit(rewardEntry.AsString()) is UnitInfo reward)
          rewards.Add(reward);

      var nextNodes = new List<string>();
      foreach (var nextNode in levelData["nextNodes"].AsGodotArray())
        nextNodes.Add(nextNode.AsString());

      var unitGrids = levelData["units"].AsGodotArray();
      List<UnitInfo[,]> units = new();
      foreach (var gridEntry in unitGrids)
      {
        UnitInfo[,] grid = new UnitInfo[GlobalConstants.GridSize.X, GlobalConstants.GridSize.Y];
        foreach (var unitEntry in gridEntry.AsGodotArray())
        {
          var unitData = unitEntry.AsGodotDictionary();
          int x = unitData["x"].AsInt32();
          int y = unitData["y"].AsInt32();
          string id = unitData["id"].AsString();
          UnitInfo? unit = GlobalConstants.FindUnit(id);
          grid[x, y] = unit != null && unitData.ContainsKey("upgraded") && unitData["upgraded"].AsBool() ? unit.Upgrade() : unit!;
        }
        units.Add(grid);
      }

      var terrainGrids = levelData["terrains"].AsGodotArray();
      List<TerrainInfo[,]> terrains = new();
      foreach (var gridEntry in terrainGrids)
      {
        TerrainInfo[,] grid = new TerrainInfo[GlobalConstants.GridSize.X, GlobalConstants.GridSize.Y];
        foreach (var terrainEntry in gridEntry.AsGodotArray())
        {
          var terrainData = terrainEntry.AsGodotDictionary();
          int x = terrainData["x"].AsInt32();
          int y = terrainData["y"].AsInt32();
          string id = terrainData["id"].AsString();
          grid[x, y] = GlobalConstants.FindTerrain(id) ?? GlobalConstants.TerrainsData["grass"];
        }
        terrains.Add(grid);
      }

      var propGrids = levelData["props"].AsGodotArray();
      List<PropInfo[,]> props = new();
      foreach (var gridEntry in propGrids)
      {
        PropInfo[,] grid = new PropInfo[GlobalConstants.GridSize.X, GlobalConstants.GridSize.Y];
        foreach (var propEntry in gridEntry.AsGodotArray())
        {
          var propData = propEntry.AsGodotDictionary();
          int x = propData["x"].AsInt32();
          int y = propData["y"].AsInt32();
          string id = propData["id"].AsString();
          grid[x, y] = GlobalConstants.FindProp(id)!;
        }
        props.Add(grid);
      }

      _world.Map.Levels[levelId] = new LevelInfo(
          id: levelId,
          name: levelData["name"].AsString(),
          completed: levelData["completed"].AsBool(),
          unlocked: levelData["unlocked"].AsBool(),
          layer: levelData["layer"].AsInt32(),
          layerIndex: levelData["layerIndex"].AsInt32(),
          boss: levelData["boss"].AsBool(),
          gauntlet: levelData["gauntlet"].AsBool(),
          rewards: rewards,
          coinsReward: levelData["coinsReward"].AsInt32(),
          levelSection: levelData["levelSection"].AsInt32(),
          nextNodes: nextNodes,
          terrains: terrains,
          props: props,
          units: units,
          tournament: levelData.ContainsKey("tournament") && levelData["tournament"].AsBool()
      );
      LevelInfo loaded = _world.Map.Levels[levelId];
      if (levelData.ContainsKey("kind"))
      {
        loaded.Kind = levelData["kind"].AsString();
        loaded.Tier = levelData["tier"].AsInt32();
        loaded.EventId = levelData.ContainsKey("event") ? levelData["event"].AsString() : "";
        loaded.QuestStep = levelData.ContainsKey("questStep") ? levelData["questStep"].AsInt32() : -1;
        loaded.Challenge = levelData.ContainsKey("challenge") ? levelData["challenge"].AsString() : "";
        loaded.ChallengeDone = levelData.ContainsKey("challengeDone") && levelData["challengeDone"].AsBool();
        if (levelData.ContainsKey("rules"))
          loaded.Rules = levelData["rules"].AsGodotArray().Select(r => r.AsString()).ToList();
      }
      else
        ReadOldPlace(loaded);
    }

    var amountOfNodesPerLayerPerSection = saveData["amountOfNodesPerLayerPerSection"].AsGodotArray();
    for (int layer = 0; layer < amountOfNodesPerLayerPerSection.Count; layer++)
    {
      var sectionArray = amountOfNodesPerLayerPerSection[layer].AsGodotArray();
      for (int section = 0; section < sectionArray.Count; section++)
        _world.Map.NodesPerLayer[layer, section] = sectionArray[section].AsInt32();
    }

    _world.UpdateCoins(saveData["coins"].AsInt32() - _world.Coins, silent: true);
    if (saveData.ContainsKey("quests"))
      Quests.Load(saveData["quests"].AsGodotDictionary());
    else
      Quests.Clear();
    Quests.MarkPlaces(_world.Map.Levels.Values);
    if (saveData.ContainsKey("effects"))
      Effects.Load(saveData["effects"].AsGodotDictionary());
    else
      Effects.Clear();
    Relics.Owned.Clear();
    if (saveData.ContainsKey("relics"))
      Relics.Owned.UnionWith(saveData["relics"].AsGodotArray().Select(r => r.AsString()).Where(id => Relics.All.Any(r => r.Id == id)));
    _world.Hub = saveData.ContainsKey("hub") ? Hub.Load(saveData["hub"].AsGodotDictionary()) : new Hub();
    if (!saveData.ContainsKey("hub"))
    {
      _world.Hub.Restock(_world.Map);
      _world.Hub.RefreshScoutOffer(_world.Map);
    }
    _world.LoadLevels();

    GD.Print("Game loaded.");
    _mainMenuPanel.Visible = false;
  }

  // Saves from before places had kinds: layers alternated between a choice of fights and a gatekeeper, with the boss on layer 9
  private static void ReadOldPlace(LevelInfo level)
  {
    const int oldBossLayer = 9;
    level.Tier = level.Layer >= oldBossLayer ? WorldGenerator.NumTiers : Mathf.Max(0, level.Layer - 1) / 2;
    level.Kind = level.Layer == 0 ? LevelKind.Hub
      : level.Boss ? LevelKind.Boss
      : level.Layer % 2 == 0 ? LevelKind.Gatekeeper
      : LevelKind.Fight;
  }

  private void OnCancelSaveGamesButtonPressed()
  {
    _saveGamesPanel.Hide();
  }

  private void OnLevelEditorButtonPressed()
  {
    _mainMenuPanel.Hide();
    _world.OpenEditor();
  }

  private void OnQuitGameButtonPressed()
  {
    _backgroundSave.Wait();
    GetTree().Quit();
  }

  private void OnCloseButtonPressed()
  {
    _mainMenuPanel.Visible = false;
  }
}
