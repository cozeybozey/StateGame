using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Tracks damage and healing per unit, and shows it after a battle with a summary and the fight log
public partial class BattleStats : PanelContainer
{
  // A C# dictionary keeps the unit reference after the unit's node is freed
  private readonly Dictionary<Unit, UnitActivity> _activity = new();

  private MenuButton _statisticButton = null!;
  private VBoxContainer[] _lists = null!;
  private Label _summary = null!;
  private VBoxContainer _log = null!;
  // Lists are filled when first shown, since a big battle has hundreds of rows
  private readonly bool[] _filled = new bool[4];
  private int _shown = 0;

  // Bar styles, shared by every row
  private static readonly StyleBoxFlat BarBackground = GamePalette.Box(GamePalette.Background, GamePalette.Background, 0, 4, 0, 0);
  private static readonly StyleBoxFlat PlayerBar = GamePalette.Box(GamePalette.Side(true), GamePalette.Panel, 0, 4, 0, 0);
  private static readonly StyleBoxFlat EnemyBar = GamePalette.Box(GamePalette.Side(false), GamePalette.Panel, 0, 4, 0, 0);

  public override void _Ready()
  {
    _statisticButton = GetNode<MenuButton>("VBoxContainer/Header/StatisticsButton");
    _statisticButton.GetPopup().IdPressed += OnStatisticSelected;

    // In the order of the statistic button's menu
    _lists =
    [
      GetNode<VBoxContainer>("VBoxContainer/DamageDealt/VBoxContainer"),
      GetNode<VBoxContainer>("VBoxContainer/DamageTaken/VBoxContainer"),
      GetNode<VBoxContainer>("VBoxContainer/HealingDone/VBoxContainer"),
      MakeLogList(),
    ];
    _log = _lists[3];
    _statisticButton.GetPopup().AddItem("Fight log", 3);

    _summary = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(380, 0) };
    Node column = GetNode("VBoxContainer");
    column.AddChild(_summary);
    column.MoveChild(_summary, GetNode("VBoxContainer/Header").GetIndex() + 1);

    GlobalSignals signals = GetNode<GlobalSignals>("/root/GlobalSignals");
    signals.DamageDealt += (entity, amount) => Record(entity, a => a.DamageDealt += amount);
    signals.DamageTaken += (entity, amount) => Record(entity, a => a.DamageTaken += amount);
    signals.HealingDone += (entity, amount) => Record(entity, a => a.HealingDone += amount);
    signals.HealingReceived += (entity, amount) => Record(entity, a => a.HealingReceived += amount);
  }

  public void Track(Unit unit)
  {
    _activity[unit] = new UnitActivity(0, 0, 0, 0);
  }

  public void Forget(Unit unit)
  {
    _activity.Remove(unit);
  }

  private void Record(GridEntity entity, Action<UnitActivity> change)
  {
    if (entity is Unit unit && _activity.TryGetValue(unit, out UnitActivity? activity))
      change(activity);
  }

  public void ShowStats()
  {
    Array.Fill(_filled, false);
    FillList(_shown);
    _summary.Text = Summary();
    Show();
  }

  private void FillList(int index)
  {
    if (_filled[index])
      return;
    _filled[index] = true;
    switch (index)
    {
      case 0: Fill(_lists[0], a => a.DamageDealt); break;
      case 1: Fill(_lists[1], a => a.DamageTaken); break;
      case 2: Fill(_lists[2], a => a.HealingDone); break;
      default:
        foreach (string line in FightLog.Lines.DefaultIfEmpty("Nothing happened."))
          _log.AddChild(new Label { Text = line, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(360, 0) });
        break;
    }
  }

  // How long the fight lasted, what each side lost and who did the most
  private string Summary()
  {
    // Units that appear during the fight, and zombies that revive, can be defeated more than once, so defeats are counted apart from the starting armies
    string text = $"The fight lasted {FightLog.Turn} turns. You started with {FightLog.PlayerStart} units and the enemy with {FightLog.EnemyStart}. "
      + $"Your units were defeated {Times(FightLog.PlayerDeaths)}, the enemy's {Times(FightLog.EnemyDeaths)}.";
    List<KeyValuePair<Unit, UnitActivity>> mine = _activity.Where(e => e.Key.Side).ToList();
    if (mine.Count > 0 && mine.MaxBy(e => e.Value.DamageDealt) is { Value.DamageDealt: > 0 } best)
      text += $" Your {best.Key.DisplayName} dealt the most damage: {best.Value.DamageDealt}.";
    if (mine.Count > 0 && mine.MaxBy(e => e.Value.HealingDone) is { Value.HealingDone: > 0 } healer)
      text += $" Your {healer.Key.DisplayName} healed the most: {healer.Value.HealingDone}.";
    return text;
  }

  private static string Times(int count) => count == 1 ? "once" : $"{count} times";

  // A scrolling list like the stat lists, placed after them
  private VBoxContainer MakeLogList()
  {
    ScrollContainer scroll = new() { Visible = false, CustomMinimumSize = new Vector2(0, 190), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    VBoxContainer list = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    scroll.AddChild(list);
    Node column = GetNode("VBoxContainer");
    column.AddChild(scroll);
    column.MoveChild(scroll, GetNode("VBoxContainer/HealingDone").GetIndex() + 1);
    return list;
  }

  public void Reset()
  {
    _activity.Clear();
    Hide();
    foreach (VBoxContainer list in _lists)
      foreach (Node child in list.GetChildren())
        child.QueueFree();
  }

  private void Fill(VBoxContainer list, Func<UnitActivity, int> getValue)
  {
    List<(Unit Unit, int Value)> rows = _activity
        .Select(entry => (entry.Key, getValue(entry.Value)))
        .OrderByDescending(row => row.Item2)
        .ToList();
    foreach ((Unit unit, int value) in rows)
      list.AddChild(MakeRow(unit, value, rows[0].Value));
  }

  private static HBoxContainer MakeRow(Unit unit, int value, int maxValue)
  {
    HBoxContainer row = new();
    row.AddThemeConstantOverride("separation", 8);
    row.CustomMinimumSize = new Vector2(0, 26);

    row.AddChild(new TextureRect
    {
      Texture = unit.Texture,
      CustomMinimumSize = new Vector2(24, 24),
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
    });

    row.AddChild(new Label
    {
      Text = unit.DisplayName,
      CustomMinimumSize = new Vector2(130, 0),
      TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
    });

    ProgressBar bar = new ProgressBar
    {
      MaxValue = Mathf.Max(1, maxValue),
      Value = value,
      ShowPercentage = false,
      CustomMinimumSize = new Vector2(0, 12),
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };
    bar.AddThemeStyleboxOverride("background", BarBackground);
    bar.AddThemeStyleboxOverride("fill", unit.Side ? PlayerBar : EnemyBar);
    row.AddChild(bar);

    row.AddChild(new Label
    {
      Text = value.ToString(),
      CustomMinimumSize = new Vector2(44, 0),
      HorizontalAlignment = HorizontalAlignment.Right,
      ThemeTypeVariation = "ValueLabel",
    });

    row.AddChild(new Control { CustomMinimumSize = new Vector2(6, 0) }); // Keeps the value clear of the scrollbar
    return row;
  }

  private void OnStatisticSelected(long id)
  {
    _shown = (int)id;
    FillList(_shown);
    for (int i = 0; i < _lists.Length; i++)
      _lists[i].GetParent<ScrollContainer>().Visible = i == id;
    _statisticButton.Text = _statisticButton.GetPopup().GetItemText((int)id);
  }
}
