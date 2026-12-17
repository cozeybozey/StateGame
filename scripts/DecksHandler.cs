using Godot;
using Godot.NativeInterop;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Principal;

public partial class DecksHandler : PanelContainer
{
  public Dictionary<string, UnitInfo[,]> Decks = new Dictionary<string, UnitInfo[,]>();
  public List<UnitInfo> AvailableUnits = new List<UnitInfo>();
  public Dictionary<string, int> AmountPerUnit = new Dictionary<string, int>();

  private string _selectedDeck = null!;
  private string _unitsSelectionScenePath = "res://scenes/units/unit_selection.tscn";
  private bool _processUnitChanges = true;

  private GlobalSignals _globalSignals = null!;
  private GridOverlay _gridOverlay = null!;

  // Decks container
  private VBoxContainer _decksContainer = null!;
  private Button _createDeckButton = null!;
  private VBoxContainer _decksList = null!;
  private Label _emptyHint = null!;
  private AcceptDialog _popup = null!;
  private LineEdit _nameInput = null!;

  // Units container
  private VBoxContainer _unitsSelectionContainer = null!;
  private VBoxContainer _unitsList = null!;
  private Button _changeDeckButton = null!;

  // Filters above the unit list
  private LineEdit _search = null!;
  private OptionButton _typeFilter = null!;
  private OptionButton _rarityFilter = null!;
  private OptionButton _slotsFilter = null!;
  private OptionButton _sort = null!;
  private CheckBox _hidePlaced = null!;
  private static readonly string[] Rarities = ["common", "rare", "epic", "legendary"];

  public override void _Ready()
  {
    _globalSignals = GetNode<GlobalSignals>("/root/GlobalSignals");
    _gridOverlay = GetTree().CurrentScene.GetNode<GridOverlay>("GridOverlay");

    // Decks container
    _decksContainer = GetNode<VBoxContainer>("DecksContainer");
    _createDeckButton = GetNode<Button>("DecksContainer/CreateDeck");
    _decksList = GetNode<VBoxContainer>("DecksContainer/ScrollContainer/VBoxContainer");
    _emptyHint = GetNode<Label>("DecksContainer/EmptyHint");
    _popup = GetNode<AcceptDialog>("DecksContainer/AcceptDialog");
    _nameInput = GetNode<LineEdit>("DecksContainer/AcceptDialog/LineEdit");

    // Units container
    _unitsSelectionContainer = GetNode<VBoxContainer>("UnitsSelectionContainer");
    _unitsList = GetNode<VBoxContainer>("UnitsSelectionContainer/ScrollContainer/VBoxContainer");
    _changeDeckButton = GetNode<Button>("UnitsSelectionContainer/ChangeDeck");
    BuildFilters();

    _globalSignals.GridEntitySpawned += OnUnitSpawned;
    _globalSignals.UnitRemoved += OnUnitRemoved;
    _globalSignals.GridEntityMoved += OnUnitMoved;
    _createDeckButton.Pressed += OnCreateDeckPressed;
    _changeDeckButton.Pressed += OnChangeDeckPressed;
    _popup.Confirmed += OnPopupConfirmed;
  }

  private void OnUnitSpawned(GridEntity gridEntity, bool playing)
  {
    // Do not process spawned terrain
    if (gridEntity is not Unit unit)
      return;

    // Do not process enemy units and spawned units during simulation
    if (!_processUnitChanges)
      return;

    UnitInfo unitInfo = unit.GetStartInfo();
    Decks[_selectedDeck][unit.StartCell.X, unit.StartCell.Y] = unitInfo;
  }

  private void OnUnitRemoved(Unit unit)
  {
    // If units were removed due to a switch deck call,
    // then the deck itself should not be changed
    if (_processUnitChanges)
      Decks[_selectedDeck][unit.StartCell.X, unit.StartCell.Y] = null!;
  }

  private void OnUnitMoved(GridEntity gridEntity, Vector2I oldCell, bool playing)
  {
    // Do not process spawned terrain
    if (gridEntity is not Unit unit)
      return;

    // Do not process enemy units and spawned units during simulation
    if (!_processUnitChanges)
      return;

    UnitInfo unitInfo = unit.GetStartInfo();
    Decks[_selectedDeck][oldCell.X, oldCell.Y] = null!;
    Decks[_selectedDeck][unit.StartCell.X, unit.StartCell.Y] = unitInfo;
  }

  private void OnCreateDeckPressed()
  {
    _nameInput.Clear();
    _popup.PopupCentered();
    _nameInput.GrabFocus();
  }

  private void OnPopupConfirmed()
  {
    string deckName = _nameInput.Text.Trim();
    if (string.IsNullOrEmpty(deckName)) return;

    AddDeckButton(deckName);
    Decks[deckName] = new UnitInfo[GlobalConstants.GridSize.X, GlobalConstants.GridSize.Y];
  }

  private Button AddDeckButton(string deckName)
  {
    Button deckButton = new Button { Text = deckName, CustomMinimumSize = new Vector2(0, 38), Alignment = HorizontalAlignment.Left };
    deckButton.Pressed += () => OnDeckSelected(deckButton);
    _decksList.AddChild(deckButton);
    _emptyHint.Hide();
    return deckButton;
  }

  public bool HasSelectedDeck => _selectedDeck != null && Decks.ContainsKey(_selectedDeck);
  public string? SelectedDeck => HasSelectedDeck ? _selectedDeck : null;

  public void SelectDeck(string deckName)
  {
    _selectedDeck = deckName;
  }

  // Decks no longer follow what happens on the board, until Resume
  public void Suspend()
  {
    _processUnitChanges = false;
    Hide();
    _gridOverlay.ClearUnits();
  }

  public void Resume()
  {
    _processUnitChanges = false;
    _gridOverlay.ClearUnits();
    if (HasSelectedDeck)
    {
      _decksContainer.Hide();
      _unitsSelectionContainer.Show();
      LoadAfterLevel();
    }
    _processUnitChanges = true;
    Show();
  }

  private void OnDeckSelected(Button button)
  {
    _processUnitChanges = false;
    _selectedDeck = button.Text;
    _gridOverlay.LoadDeck(Decks[_selectedDeck]);
    _decksContainer.Hide();
    _unitsSelectionContainer.Show();
    AddUnitsSelection(Decks[_selectedDeck], false);
    _processUnitChanges = true;
  }

  // Shows another deck on the board. The old deck's units leave the board without being taken out of that deck.
  public void SwitchDeck(string deckName)
  {
    _processUnitChanges = false;
    _selectedDeck = deckName;
    ClearUnitsSelection();
    _gridOverlay.LoadDeck(Decks[deckName]);
    AddUnitsSelection(Decks[deckName], false);
    _processUnitChanges = true;
  }

  private void OnChangeDeckPressed()
  {
    ClearUnitsSelection();
    _decksContainer.Show();
    _unitsSelectionContainer.Hide();
  }

  private void AddUnitsSelection(UnitInfo[,] placedUnitsGrid, bool reloadLevel)
  {
    Dictionary<string, int> _amountPlacedPerUnit = new Dictionary<string, int>();
    Dictionary<string, int> _amountInDeckPerUnit = new Dictionary<string, int>();

    for (int x = 0; x < GlobalConstants.GridSize.X; x++)
    {
      for (int y = 0; y < GlobalConstants.GridSize.Y; y++)
      {
        UnitInfo placedUnitInfo = placedUnitsGrid[x, y];
        if (placedUnitInfo != null)
        {
          if (_amountPlacedPerUnit.ContainsKey(placedUnitInfo.Id))
            _amountPlacedPerUnit[placedUnitInfo.Id] += 1;
          else
            _amountPlacedPerUnit[placedUnitInfo.Id] = 1;
        }
        
        if (!reloadLevel || !Decks.ContainsKey(_selectedDeck))
          continue;
        UnitInfo deckUnitInfo = Decks[_selectedDeck][x, y];
        if (deckUnitInfo != null)
        {
          if (_amountInDeckPerUnit.ContainsKey(deckUnitInfo.Id))
            _amountInDeckPerUnit[deckUnitInfo.Id] += 1;
          else
            _amountInDeckPerUnit[deckUnitInfo.Id] = 1;
        }
      }
    }

    if (reloadLevel)
    {
      foreach (string unitId in _amountInDeckPerUnit.Keys)
      {
        UnitInfo unitInfo = GlobalConstants.UnitsData[unitId];
        UnitGui unitGui = GD.Load<PackedScene>(_unitsSelectionScenePath).Instantiate<UnitGui>();
        unitGui!.Info = unitInfo;

        if (_amountInDeckPerUnit.ContainsKey(unitId))
          unitGui.Amount = _amountInDeckPerUnit[unitId];

        if (_amountPlacedPerUnit.ContainsKey(unitId))
          unitGui.Amount -= _amountPlacedPerUnit[unitId];

        _unitsList.AddChild(unitGui);
      }
    }
    else
    {
      foreach (UnitInfo availableUnit in AvailableUnits)
      {
        UnitGui unitGui = GD.Load<PackedScene>(_unitsSelectionScenePath).Instantiate<UnitGui>();
        unitGui!.Info = availableUnit;

        unitGui.Amount = AmountPerUnit[availableUnit.Id];
        if (_amountPlacedPerUnit.ContainsKey(availableUnit.Id))
          unitGui.Amount -= _amountPlacedPerUnit[availableUnit.Id];

        _unitsList.AddChild(unitGui);
      }
    }
  }

  private void AddUnitsSelectionBeforeLevel(UnitInfo[,] unitsGrid)
  {
    List<UnitInfo> units = new List<UnitInfo>();

    for (int x = 0; x < GlobalConstants.GridSize.X; x++)
    {
      for (int y = 0; y < GlobalConstants.GridSize.Y; y++)
      {
        UnitInfo unitInfo = unitsGrid[x, y];
        if (unitInfo != null && !units.Contains(unitInfo))
            units.Add(unitInfo);
      }
    }

    foreach (UnitInfo unitInfo in units)
    {
      // Add initial turrent selection unit
      UnitGui unitGui = GD.Load<PackedScene>(_unitsSelectionScenePath).Instantiate<UnitGui>();
      unitGui!.Info = unitInfo;
      unitGui.Amount = 0;
      _unitsList.AddChild(unitGui);
    }
  }

  // A search box and dropdowns between the hint and the list. Filtering only hides entries, so dragging is unchanged.
  private void BuildFilters()
  {
    VBoxContainer filters = new();
    filters.AddThemeConstantOverride("separation", 4);

    _search = new LineEdit { PlaceholderText = "Search name or ability", ClearButtonEnabled = true };
    filters.AddChild(_search);

    _typeFilter = MakeFilter("Any type", []);
    _rarityFilter = MakeFilter("Any rarity", Rarities);
    _slotsFilter = MakeFilter("Any size", []);
    _sort = MakeFilter("Sort: Name", ["Sort: Newest", "Sort: Fewest slots", "Sort: Most slots"]);
    HBoxContainer row = new();
    row.AddChild(_typeFilter);
    row.AddChild(_rarityFilter);
    filters.AddChild(row);

    HBoxContainer row2 = new();
    row2.AddChild(_slotsFilter);
    _hidePlaced = new CheckBox { Text = "Hide placed", SizeFlagsHorizontal = SizeFlags.ExpandFill };
    row2.AddChild(_hidePlaced);
    filters.AddChild(row2);
    filters.AddChild(_sort);

    _unitsSelectionContainer.AddChild(filters);
    _unitsSelectionContainer.MoveChild(filters, GetNode("UnitsSelectionContainer/ScrollContainer").GetIndex());
  }

  private static OptionButton MakeFilter(string any, IEnumerable<string> options)
  {
    OptionButton filter = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
    filter.AddItem(any);
    foreach (string option in options)
      filter.AddItem(UiHelpers.Capitalize(option));
    return filter;
  }

  private static string SlotsText(int slots) => slots == 1 ? "1 slot" : $"{slots} slots";

  // Types and sizes come from the unit data, which loads after this node is ready
  private void FillDataFilters()
  {
    foreach (string type in GlobalConstants.UnitsData.Values.SelectMany(u => u.Types).Distinct().OrderBy(t => t))
      _typeFilter.AddItem(UiHelpers.Capitalize(type));
    foreach (int slots in GlobalConstants.UnitsData.Values.Where(u => u.Stage >= 1 && u.Stage <= 5).Select(u => u.OccupiedCells.Count).Distinct().OrderBy(s => s))
      _slotsFilter.AddItem(SlotsText(slots));
  }

  private bool Matches(UnitGui unitGui)
  {
    UnitInfo unit = unitGui.Info;
    if (unit == null)
      return true;
    string search = _search.Text.Trim();
    if (search != "" && !unit.Name.Contains(search, System.StringComparison.OrdinalIgnoreCase)
        && !(unit.Description ?? "").Contains(search, System.StringComparison.OrdinalIgnoreCase))
      return false;
    if (_typeFilter.Selected > 0 && !unit.Types.Any(t => UiHelpers.Capitalize(t) == _typeFilter.GetItemText(_typeFilter.Selected)))
      return false;
    if (_rarityFilter.Selected > 0 && UiHelpers.Capitalize(unit.Rarity) != _rarityFilter.GetItemText(_rarityFilter.Selected))
      return false;
    if (_slotsFilter.Selected > 0 && SlotsText(unit.OccupiedCells.Count) != _slotsFilter.GetItemText(_slotsFilter.Selected))
      return false;
    if (_hidePlaced.ButtonPressed && unitGui.Amount <= 0)
      return false;
    return true;
  }

  // The collection keeps units in the order their first copy arrived, so a higher index is newer
  private IEnumerable<UnitGui> Sorted(List<UnitGui> unitGuis)
  {
    IOrderedEnumerable<UnitGui> sorted = _sort.Selected switch
    {
      1 => unitGuis.OrderByDescending(g => AvailableUnits.FindIndex(u => u.Id == g.Info?.Id)),
      2 => unitGuis.OrderBy(g => g.Info?.OccupiedCells.Count ?? 0),
      3 => unitGuis.OrderByDescending(g => g.Info?.OccupiedCells.Count ?? 0),
      _ => unitGuis.OrderBy(_ => 0),
    };
    return sorted.ThenBy(g => g.Info?.Name ?? "", System.StringComparer.OrdinalIgnoreCase);
  }

  // Amounts change as units are placed, so the filter and order are applied every frame while the list shows
  public override void _Process(double delta)
  {
    if (!_unitsSelectionContainer.IsVisibleInTree())
      return;
    if (_typeFilter.ItemCount == 1 && GlobalConstants.UnitsData.Count > 0)
      FillDataFilters();
    List<UnitGui> unitGuis = _unitsList.GetChildren().OfType<UnitGui>().Where(g => !g.IsQueuedForDeletion()).ToList();
    foreach (UnitGui unitGui in unitGuis)
      unitGui.Visible = Matches(unitGui);
    List<UnitGui> sorted = Sorted(unitGuis).ToList();
    if (!sorted.SequenceEqual(unitGuis))
      foreach (UnitGui unitGui in sorted)
        _unitsList.MoveChild(unitGui, -1);
  }

  private void ClearUnitsSelection()
  {
    foreach (var child in _unitsList.GetChildren())
    {
      child.QueueFree();
    }
  }

  public void ResetUnitsSelection(UnitInfo[,] placedUnitsGrid, bool reloadLevel)
  {
    ClearUnitsSelection();
    AddUnitsSelection(placedUnitsGrid, reloadLevel);
  }

  public void LoadBeforeLevel()
  {
    _processUnitChanges = false;
    _changeDeckButton.Visible = false;
    _decksContainer.Hide();
    _unitsSelectionContainer.Show();
    //_gridOverlay.ClearUnits();
    ClearUnitsSelection();
    AddUnitsSelectionBeforeLevel(Decks[_selectedDeck]);
  }

  public void LoadAfterLevel()
  {
    if (HasSelectedDeck)
    {
      ResetUnitsSelection(Decks[_selectedDeck], false);
      _gridOverlay.LoadDeck(Decks[_selectedDeck]);
    }
    _changeDeckButton.Visible = true;
    _processUnitChanges = true;
  }

  public void ReloadAfterLevel(UnitInfo[,] unitsGrid)
  {
    ResetUnitsSelection(unitsGrid, true);
    _gridOverlay.LoadDeck(unitsGrid);
  }

  // Each owned unit can be in only one of these decks: together they never use a unit more often than you own it
  public bool AreSeparate(IEnumerable<string> deckNames)
  {
    Dictionary<string, int> used = new();
    foreach (string deckName in deckNames)
    {
      foreach (UnitInfo unit in Decks[deckName])
      {
        if (unit == null)
          continue;
        used[unit.Id] = used.GetValueOrDefault(unit.Id) + 1;
        if (used[unit.Id] > AmountPerUnit.GetValueOrDefault(unit.Id))
          return false;
      }
    }
    return true;
  }

  public bool IsEmpty(string deckName)
  {
    return Decks[deckName].Cast<UnitInfo>().All(unit => unit == null);
  }

  // One unit less in the collection. Decks that now use it more often than you own it lose one.
  public void RemoveUnit(UnitInfo unitInfo)
  {
    if (!AmountPerUnit.ContainsKey(unitInfo.Id))
      return;
    AmountPerUnit[unitInfo.Id]--;
    if (AmountPerUnit[unitInfo.Id] <= 0)
    {
      AmountPerUnit.Remove(unitInfo.Id);
      AvailableUnits.RemoveAll(u => u.Id == unitInfo.Id);
    }

    int owned = AmountPerUnit.GetValueOrDefault(unitInfo.Id);
    foreach (UnitInfo[,] deck in Decks.Values)
    {
      List<Vector2I> cells = Board.Cells.Where(c => deck[c.X, c.Y]?.Id == unitInfo.Id).ToList();
      if (cells.Count > owned)
        deck[cells[^1].X, cells[^1].Y] = null!;
    }
  }

  // Shows the selected deck again, after units were added to or taken out of the collection.
  // Does nothing in a level or the hub: switching there would make the deck follow the board and empty with it.
  // Leaving them loads the deck again anyway.
  public void RefreshSelection()
  {
    if (_processUnitChanges && HasSelectedDeck && _unitsSelectionContainer.Visible)
      SwitchDeck(_selectedDeck);
  }

  // The collection holds the plain units; an upgraded enemy unit joins as its plain version
  public void AddUnit(UnitInfo unitInfo)
  {
    unitInfo = GlobalConstants.UnitsData[unitInfo.Id];
    if (AmountPerUnit.ContainsKey(unitInfo.Id))
      AmountPerUnit[unitInfo.Id]++;
    else
    {
      AvailableUnits.Add(unitInfo);
      AmountPerUnit[unitInfo.Id] = 1;
    }
    RefreshSelection();
  }

  public void LoadDecks()
  {
    // This function is called after main menu already set the public variables here correctly
    foreach (var child in _decksList.GetChildren())
    {
      child.QueueFree();
    }
    _decksContainer.Show();
    _unitsSelectionContainer.Hide();

    _emptyHint.Show();
    string newSelectedDeck = null!;
    foreach (var deck in Decks)
    {
      if (newSelectedDeck == null)
        newSelectedDeck = deck.Key;
      AddDeckButton(deck.Key);
    }

    _selectedDeck = newSelectedDeck;
    _gridOverlay.ClearUnits();
    ClearUnitsSelection();

    // The first deck is the selected one, so its units stand on the board
    if (HasSelectedDeck)
      SwitchDeck(_selectedDeck);
  }
}
