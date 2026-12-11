using Godot;
using System.Collections.Generic;

// The scene behind the start menu: the emblem above the title, and a small army from each section standing on its
// own coloured ground along the bottom, bobbing like units on the board
public partial class StartScreenArt : Control
{
  // Three units from each section, in section order
  private static readonly string[][] Armies =
  [
    ["wolf", "archer", "shaman"],
    ["cherub", "cleric", "templar"],
    ["drone", "turret", "pusher"],
    ["zombie", "ghoul", "wraith"],
    ["imp", "vampire", "succubus"],
  ];

  private const float UnitScale = 2f;
  private const float BobStep = 0.55f;

  private readonly List<Texture2D?[]> _armies = new();
  private Texture2D _logo = null!;
  private float _time;

  public override void _Ready()
  {
    MouseFilter = MouseFilterEnum.Ignore;
    TextureFilter = TextureFilterEnum.Nearest;
    _logo = GD.Load<Texture2D>("res://sprites/icon/icon_pixel.png");
  }

  // The unit data loads after the menus are built, so the armies are looked up on the first draw that can find them
  private void LoadArmies()
  {
    if (_armies.Count > 0 || GlobalConstants.UnitsData == null || GlobalConstants.UnitsData.Count == 0)
      return;
    foreach (string[] names in Armies)
    {
      Texture2D?[] army = new Texture2D?[names.Length];
      for (int i = 0; i < army.Length; i++)
        army[i] = GlobalConstants.UnitsData.TryGetValue(names[i], out UnitInfo? info) ? info.Texture : null;
      _armies.Add(army);
    }
  }

  public override void _Process(double delta)
  {
    if (!IsVisibleInTree())
      return;
    _time += (float)delta;
    QueueRedraw();
  }

  public override void _Draw()
  {
    Vector2 size = Size;
    LoadArmies();

    // A faint board under everything
    float cell = 48;
    Color light = new(GamePalette.Panel, 0.55f);
    for (int y = 0; y * cell < size.Y; y++)
    {
      for (int x = 0; x * cell < size.X; x++)
      {
        if ((x + y) % 2 == 0)
          DrawRect(new Rect2(x * cell, y * cell, cell, cell), light);
      }
    }

    // The emblem above the title
    Vector2 logoSize = _logo.GetSize() * 1.5f;
    DrawTextureRect(_logo, new Rect2(new Vector2((size.X - logoSize.X) / 2, size.Y * 0.07f), logoSize), false);

    // One stretch of ground per section along the bottom, with its army on it
    float groundY = size.Y - 24;
    float stretch = size.X / Armies.Length;
    float unit = 32 * UnitScale;
    for (int section = 0; section < Armies.Length; section++)
    {
      float left = section * stretch;
      Color color = GamePalette.Section(section);
      DrawRect(new Rect2(left, groundY, stretch, size.Y - groundY), new Color(color, 0.18f));
      DrawRect(new Rect2(left, groundY, stretch, 3), new Color(color, 0.6f));

      if (section >= _armies.Count)
        continue;
      Texture2D?[] army = _armies[section];
      float armyWidth = army.Length * unit;
      float start = left + (stretch - armyWidth) / 2;
      for (int i = 0; i < army.Length; i++)
      {
        Texture2D? texture = army[i];
        if (texture == null)
          continue;
        // Each unit bobs on its own beat, one pixel of art at a time
        bool up = (int)((_time + (section * 3 + i) * 0.37f) / BobStep) % 2 == 1;
        Vector2 drawSize = texture.GetSize() * UnitScale;
        Vector2 position = new(start + i * unit + (unit - drawSize.X) / 2, groundY - drawSize.Y + 2 - (up ? UnitScale : 0));
        DrawTextureRect(texture, new Rect2(position, drawSize), false);
      }
    }
  }
}
