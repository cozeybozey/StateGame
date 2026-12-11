using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The map of all levels. Sits inside a ScrollContainer, which is shown and hidden as a whole.
public partial class WorldMap : Panel
{
  private const float RingSpacing = 110f; // pixels between rings
  private const float InnerRadius = 190f; // pixels from the hub to the first ring
  private const int ButtonWidth = 84;
  private const int ButtonHeight = 48;

  // Sections whose gatekeeper has to be beaten to open the next tier
  public const int GatekeepersPerTier = 4;

  public Godot.Collections.Dictionary<string, LevelInfo> Levels = new();

  // Number of levels per [layer, section]
  public int[,] NodesPerLayer = new int[WorldGenerator.NumLayers, WorldGenerator.NumSections];

  public LevelInfo? SelectedLevel { get; private set; } = null;

  public event Action<LevelInfo>? LevelSelected;

  private readonly Dictionary<string, Button> _buttons = new();
  private readonly List<Label> _sectionLabels = new();
  private ScrollContainer _scroll = null!;
  private Vector2 _center;
  private bool _openedOnce = false;

  // Everything on the map lives in this layer, which is moved and scaled to pan and zoom.
  // The map itself fills its ScrollContainer and clips the layer.
  private Control _content = null!;
  private float _zoom = 1f;
  private const float MaxZoom = 1.75f;
  private const float ZoomStep = 1.15f;
  // Smallest zoom: the whole map fits with some room around it
  private float MinZoom => Mathf.Min(1f, Mathf.Min(Size.X, Size.Y) / MapSize * 0.9f);
  private static float MapSize => MapRadius * 2 + 300;

  // A press that moves this far becomes a drag, and does not select the place under it
  private const float DragThreshold = 6f;
  private bool _pressing = false;
  private bool _dragged = false;
  private Vector2 _pressPosition;

  public override void _Ready()
  {
    _scroll = GetParent<ScrollContainer>();
    _scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
    _scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
    SizeFlagsHorizontal = SizeFlags.ExpandFill;
    SizeFlagsVertical = SizeFlags.ExpandFill;
    ClipContents = true;
    _content = new Control { MouseFilter = MouseFilterEnum.Ignore };
    AddChild(_content);
    Resized += () => ApplyView(_content.Position);
  }

  public bool IsShown => _scroll.Visible;

  public void Open()
  {
    _scroll.Show();

    if (!_openedOnce)
    {
      _openedOnce = true;
      Callable.From(() => ApplyView(Size / 2 - _center * _zoom)).CallDeferred();
    }
  }

  // Moves the layer to `offset`, kept so the map never leaves the view
  private void ApplyView(Vector2 offset)
  {
    _zoom = Mathf.Clamp(_zoom, MinZoom, MaxZoom);
    Vector2 extent = Vector2.One * MapSize * _zoom;
    float x = extent.X <= Size.X ? (Size.X - extent.X) / 2 : Mathf.Clamp(offset.X, Size.X - extent.X, 0);
    float y = extent.Y <= Size.Y ? (Size.Y - extent.Y) / 2 : Mathf.Clamp(offset.Y, Size.Y - extent.Y, 0);
    _content.Position = new Vector2(x, y);
    _content.Scale = Vector2.One * _zoom;
    QueueRedraw();
  }

  // The point of the map under `point` stays there
  private void ZoomAt(Vector2 point, float factor)
  {
    Vector2 mapPoint = (point - _content.Position) / _zoom;
    _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
    ApplyView(point - mapPoint * _zoom);
  }

  private bool IsHovered()
  {
    Control? hovered = GetViewport().GuiGetHoveredControl();
    return hovered != null && (hovered == this || IsAncestorOf(hovered));
  }

  // The wheel zooms around the mouse, and a press anywhere on the map, buttons included, can drag it.
  // This runs before the buttons get the event, so a drag that ends on a button does not select it.
  public override void _Input(InputEvent @event)
  {
    if (!IsVisibleInTree())
      return;

    if (@event is InputEventMouseButton button)
    {
      if (button.Pressed && button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && IsHovered())
      {
        ZoomAt(GetLocalMousePosition(), button.ButtonIndex == MouseButton.WheelUp ? ZoomStep : 1 / ZoomStep);
        GetViewport().SetInputAsHandled();
      }
      else if (button.ButtonIndex == MouseButton.Left)
      {
        if (button.Pressed && IsHovered())
        {
          _pressing = true;
          _dragged = false;
          _pressPosition = button.Position;
        }
        else if (!button.Pressed)
          _pressing = false;
      }
    }
    else if (@event is InputEventMouseMotion motion && _pressing)
    {
      if (!_dragged && motion.Position.DistanceTo(_pressPosition) > DragThreshold)
        _dragged = true;
      if (_dragged)
        ApplyView(_content.Position + motion.Relative);
    }
  }

  public void Close()
  {
    _scroll.Hide();
  }

  // ---- Gates

  public int CountGatekeepersBeaten()
  {
    return Enumerable.Range(0, WorldGenerator.NumTiers).Sum(CountGatekeepersBeaten);
  }

  // Number of sections whose gatekeeper of this tier is beaten
  public int CountGatekeepersBeaten(int tier)
  {
    return Levels.Values
      .Where(l => l.Completed && WorldGenerator.IsGatekeeper(l) && l.Tier == tier)
      .Select(l => l.LevelSection)
      .Distinct()
      .Count();
  }

  public bool IsTierOpen(int tier)
  {
    return tier == 0 || CountGatekeepersBeaten(tier - 1) >= GatekeepersPerTier;
  }

  public bool IsOpen(LevelInfo level)
  {
    return level.Completed || IsTierOpen(level.Tier);
  }

  // Taking one branch of a fork closes the others until the tier's gatekeeper of that section is beaten.
  // Forks right after the hub or a gatekeeper never close.
  public bool IsClosed(LevelInfo level)
  {
    if (level.Completed || level.Kind is LevelKind.Hub or LevelKind.Gatekeeper or LevelKind.Boss)
      return false;

    List<LevelInfo> before = Levels.Values
      .Where(l => l.Completed && l.NextNodes.Contains(level.Id) && l.Kind != LevelKind.Hub && l.Kind != LevelKind.Gatekeeper)
      .ToList();
    if (before.Count == 0)
      return false;
    bool gateBeaten = Levels.Values.Any(l => l.Completed && l.Kind == LevelKind.Gatekeeper && l.LevelSection == level.LevelSection && l.Tier == level.Tier);
    if (gateBeaten)
      return false;
    return before.All(l => l.NextNodes.Any(id => id != level.Id && Levels[id].Completed));
  }

  private static bool IsActiveQuest(LevelInfo level) => Quests.IsTarget(level);

  // Shows every place again, after quests changed
  public void RefreshButtons()
  {
    foreach (LevelInfo level in Levels.Values)
    {
      if (_buttons.TryGetValue(level.Id, out Button? button))
      {
        button.Text = GetButtonText(level);
        StyleButton(level);
      }
    }
  }

  // Can be played or visited now
  public bool IsAvailable(LevelInfo level)
  {
    return level.Unlocked && IsOpen(level) && !IsClosed(level);
  }

  // Create the UI for the current contents of Levels
  public void Build()
  {
    SelectedLevel = null;
    foreach (Node child in _content.GetChildren())
      child.QueueFree();

    _center = Vector2.One * MapSize / 2.0f;

    foreach (LevelInfo level in Levels.Values.OrderBy(l => l.Layer).ThenBy(l => l.LayerIndex))
    {
      AddButton(level);
      if (level.Completed)
        ConnectToNextLevels(level);
    }
    AddSectionLabels();
    QueueRedraw();
  }

  // Update the map after a level was completed, and unlock the levels behind it
  public void ShowCompleted(LevelInfo level)
  {
    foreach (LevelInfo other in Levels.Values)
      StyleButton(other);
    QueueRedraw();
    foreach (string nextNodeId in level.NextNodes)
    {
      if (!Levels[nextNodeId].Unlocked)
      {
        Levels[nextNodeId].Unlocked = true;
        _buttons[nextNodeId].Visible = true;
      }
    }
    ConnectToNextLevels(level);
    PlaceSectionLabels();
  }

  private void AddButton(LevelInfo level)
  {
    Vector2 size = new Vector2(ButtonWidth, ButtonHeight);
    Button button = new();
    button.Text = GetButtonText(level);
    button.Visible = level.Unlocked;
    button.TooltipText = level.Name;
    button.CustomMinimumSize = size;
    button.Position = GetLevelPosition(level) - size / 2.0f; // center the button on the position
    button.AddThemeFontSizeOverride("font_size", Settings.FontSize(13));
    button.Pressed += () => Select(level);

    _buttons[level.Id] = button;
    StyleButton(level);
    _content.AddChild(button);
  }

  private void Select(LevelInfo level)
  {
    if (_dragged)
      return;
    LevelInfo? previous = SelectedLevel;
    SelectedLevel = level;
    if (previous != null && _buttons.ContainsKey(previous.Id))
      StyleButton(previous);
    StyleButton(level);
    LevelSelected?.Invoke(level);
  }

  // Map nodes only have room for a short name; the full one is in the level panel
  private static string GetButtonText(LevelInfo level)
  {
    if (level.Kind == LevelKind.Hub)
      return "Hub";
    if (level.Kind == LevelKind.Recruit)
      return "Recruit";
    if (level.Kind == LevelKind.Shop)
      return "Shop";
    if (level.Kind == LevelKind.Treasure)
      return "Treasure";
    if (level.Kind == LevelKind.Elite)
      return "Elite";
    if (level.Kind == LevelKind.Event)
      return "Event";
    if (level.Boss)
      return $"BOSS\n{level.Name}";
    if (WorldGenerator.IsGatekeeper(level))
      return level.Tournament ? $"Gate {level.Tier + 1}\nTournament" : $"Gate {level.Tier + 1}";
    if (level.Kind == LevelKind.Fight)
      return IsActiveQuest(level) ? "Quest" : "Fight";
    string number = $"{level.Layer + 1}-{level.LayerIndex + 1}";
    return level.Gauntlet ? $"Gauntlet\n{number}" : number;
  }

  // Filled = completed, outlined in the section's color = open. Bosses are red. Gatekeepers and gauntlets have a thick border.
  // Levels behind a closed gate are gray.
  private void StyleButton(LevelInfo level)
  {
    Button button = _buttons[level.Id];
    Color color = level.Layer == 0 ? GamePalette.Gold : level.Boss ? GamePalette.Enemy : GamePalette.Section(level.LevelSection);
    bool open = IsOpen(level) && !IsClosed(level);
    if (!open)
      color = GamePalette.Border;
    bool selected = level == SelectedLevel;
    int borderWidth = level.Boss || level.Gauntlet || level.Kind == LevelKind.Elite || WorldGenerator.IsGatekeeper(level) ? 4 : 2;
    Color background = level.Completed ? GamePalette.Panel.Lerp(color, 0.45f) : GamePalette.Panel.Lerp(color, 0.1f);
    Color border = selected ? Colors.White : IsActiveQuest(level) && open ? GamePalette.Gold : level.Completed ? new Color(color, 0.6f) : color;
    if (IsActiveQuest(level))
      borderWidth = 4;

    button.AddThemeColorOverride("font_color", level.Completed ? GamePalette.Text : color.Lightened(open ? 0.3f : 0.15f));
    button.AddThemeStyleboxOverride("normal", GamePalette.Box(background, border, borderWidth, 14));
    button.AddThemeStyleboxOverride("hover", GamePalette.Box(background.Lightened(0.12f), Colors.White, borderWidth, 14));
    button.AddThemeStyleboxOverride("pressed", GamePalette.Box(background.Darkened(0.2f), Colors.White, borderWidth, 14));
  }

  // Opens the section's places next to the hub
  public void OpenSection(int section)
  {
    LevelInfo hub = Levels.Values.First(l => l.Kind == LevelKind.Hub);
    foreach (string id in hub.NextNodes)
    {
      LevelInfo place = Levels[id];
      if (place.LevelSection != section || place.Unlocked)
        continue;
      place.Unlocked = true;
      if (_buttons.TryGetValue(id, out Button? button))
      {
        button.Visible = true;
        ConnectTo(hub, place);
      }
    }
  }

  // Lines only lead to places that are unlocked
  private void ConnectToNextLevels(LevelInfo level)
  {
    foreach (string nextNodeId in level.NextNodes)
      if (Levels[nextNodeId].Unlocked)
        ConnectTo(level, Levels[nextNodeId]);
  }

  private void ConnectTo(LevelInfo level, LevelInfo next)
  {
    Line2D line = new();
    line.Points = [GetLevelPosition(level), GetLevelPosition(next)];
    line.Width = 3.0f;
    line.Antialiased = true;
    line.DefaultColor = new Color(GamePalette.Section(next.LevelSection), 0.6f);
    _content.AddChild(line);
    _content.MoveChild(line, 0); // Make sure lines appear behind buttons
  }

  private void AddSectionLabels()
  {
    _sectionLabels.Clear();
    for (int section = 0; section < WorldGenerator.NumSections; section++)
    {
      Label label = new Label
      {
        Text = WorldGenerator.SectionNames[section].ToUpper(),
        HorizontalAlignment = HorizontalAlignment.Center,
        MouseFilter = MouseFilterEnum.Ignore,
        ThemeTypeVariation = "ValueLabel",
      };
      label.AddThemeColorOverride("font_color", GamePalette.Section(section));
      label.AddThemeFontSizeOverride("font_size", Settings.FontSize(13));
      label.AddThemeStyleboxOverride("normal", GamePalette.Box(GamePalette.Background, new Color(GamePalette.Section(section), 0.35f), 1, 10, 10, 2));
      // The section's emblem stands just left of its name
      label.AddChild(new TextureRect
      {
        Texture = GD.Load<Texture2D>($"res://sprites/hub/section_{WorldGenerator.SectionNames[section].ToLower()}.png"),
        TextureFilter = TextureFilterEnum.Nearest,
        Position = new Vector2(-30, -6),
        MouseFilter = MouseFilterEnum.Ignore,
      });
      _content.AddChild(label);
      _sectionLabels.Add(label);
    }
    PlaceSectionLabels();
  }

  // A name is centered in its section between the hub and the first ring
  private void PlaceSectionLabels()
  {
    for (int section = 0; section < _sectionLabels.Count; section++)
    {
      Label label = _sectionLabels[section];
      float radius = InnerRadius * 0.55f;
      Vector2 center = _center + Vector2.FromAngle(GetSectionAngle(section)) * radius;
      label.Position = center - label.GetCombinedMinimumSize() / 2;
    }
  }

  private static float RingRadius(int layer) => layer == 0 ? 0 : InnerRadius + (layer - 1) * RingSpacing;
  private static float MapRadius => RingRadius(WorldGenerator.NumLayers - 1) + RingSpacing;

  private static float GetSectionAngle(int section)
  {
    return section * (Mathf.Tau / WorldGenerator.NumSections) - Mathf.Pi / 2.0f;
  }

  private Vector2 GetLevelPosition(LevelInfo level)
  {
    if (level.Layer == 0)
      return _center;

    int nodesInLayer = NodesPerLayer[level.Layer, level.LevelSection];
    float radius = RingRadius(level.Layer);
    float nodeAngle = GetSectionAngle(level.LevelSection);

    if (nodesInLayer > 1)
    {
      // Shrink the cone based on how many nodes are in this layer
      float maxConeWidth = Mathf.Tau / WorldGenerator.NumSections * 0.95f; // 95% of available space per branch
      float coneWidth = Mathf.Min(maxConeWidth, (nodesInLayer + 3) * 0.15f);
      float margin = coneWidth * 0.1f;
      nodeAngle = nodeAngle - coneWidth / 2.0f + margin +
                  (float)level.LayerIndex / (nodesInLayer - 1) * (coneWidth - margin * 2);
    }

    return _center + new Vector2(Mathf.Cos(nodeAngle) * radius, Mathf.Sin(nodeAngle) * radius);
  }

  // Backdrop: a tinted wedge per section, a ring per layer, and a gate after every tier that is still closed
  public override void _Draw()
  {
    // Drawn in map coordinates, panned and zoomed like the layer with the places
    DrawSetTransform(_content.Position, 0, _content.Scale);
    float radius = RingRadius(WorldGenerator.NumLayers - 1) + RingSpacing / 2;
    float half = Mathf.Tau / WorldGenerator.NumSections / 2.0f;

    for (int section = 0; section < WorldGenerator.NumSections; section++)
    {
      float angle = GetSectionAngle(section);
      List<Vector2> wedge = [_center];
      for (int i = 0; i <= 24; i++)
        wedge.Add(_center + Vector2.FromAngle(angle - half + 2 * half * i / 24.0f) * radius);
      DrawColoredPolygon(wedge.ToArray(), new Color(GamePalette.Section(section), 0.06f));
    }

    for (int layer = 1; layer < WorldGenerator.NumLayers; layer++)
      DrawArc(_center, RingRadius(layer), 0, Mathf.Tau, 128, new Color(GamePalette.Border, 0.35f), 1.0f, true);

    Font font = GetThemeDefaultFont();
    for (int tier = 1; tier <= WorldGenerator.NumTiers; tier++)
    {
      if (IsTierOpen(tier))
        continue;

      // Just outside the ring of the previous tier's gatekeepers
      int gateLayer = Levels.Values.Where(l => l.Kind == LevelKind.Gatekeeper && l.Tier == tier - 1).Select(l => l.Layer).DefaultIfEmpty(0).Max();
      float gateRadius = RingRadius(gateLayer) + RingSpacing / 2;
      DrawArc(_center, gateRadius, 0, Mathf.Tau, 192, new Color(GamePalette.Gold, 0.55f), 3.0f, true);
      for (int section = 0; section < WorldGenerator.NumSections; section++)
      {
        string text = $"{CountGatekeepersBeaten(tier - 1)}/{GatekeepersPerTier} gatekeepers";
        Vector2 size = font.GetStringSize(text, fontSize: 13);
        Vector2 position = _center + Vector2.FromAngle(GetSectionAngle(section) + half) * gateRadius;
        DrawRect(new Rect2(position - size / 2 - new Vector2(8, 4), size + new Vector2(16, 8)), GamePalette.Background);
        DrawString(font, position + new Vector2(-size.X / 2, size.Y / 4), text, fontSize: 13, modulate: GamePalette.Gold);
      }
    }
  }
}
