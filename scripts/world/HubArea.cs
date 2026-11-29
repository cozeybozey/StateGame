using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The hub as a place on the board. Its buildings and characters stand on the grid: a click opens a building or
// talks to a character, and a drag moves either.
public partial class HubArea : Node2D
{
  public record Building(string Id, string Name, string TexturePath, Vector2I Size);

  public static readonly Building[] Buildings =
  [
    new("market", "Market", "res://sprites/hub/market.png", new Vector2I(2, 2)),
    new("scout", "Scout", "res://sprites/hub/scout.png", new Vector2I(2, 2)),
    new("npc_keeper", "The Keeper", "res://sprites/hub/npc_keeper.png", Vector2I.One),
    new("npc_earth", "Fern", "res://sprites/hub/npc_earth.png", Vector2I.One),
    new("npc_heaven", "Aurel", "res://sprites/hub/npc_heaven.png", Vector2I.One),
    new("npc_future", "Volt", "res://sprites/hub/npc_future.png", Vector2I.One),
    new("npc_graveyard", "Mort", "res://sprites/hub/npc_graveyard.png", Vector2I.One),
    new("npc_hell", "Ash", "res://sprites/hub/npc_hell.png", Vector2I.One),
  ];

  // The characters who give a section's questline, in section order
  public static readonly string[] SectionNpcs = ["npc_earth", "npc_heaven", "npc_future", "npc_graveyard", "npc_hell"];

  // Where buildings stand in a new world
  public static readonly Dictionary<string, Vector2I> DefaultCells = new()
  {
    ["market"] = new Vector2I(5, 7),
    ["scout"] = new Vector2I(9, 7),
    ["npc_keeper"] = new Vector2I(7, 5),
    ["npc_earth"] = new Vector2I(4, 5),
    ["npc_heaven"] = new Vector2I(11, 5),
    ["npc_future"] = new Vector2I(4, 10),
    ["npc_graveyard"] = new Vector2I(11, 10),
    ["npc_hell"] = new Vector2I(7, 10),
  };

  public event Action<string>? BuildingOpened;
  // Which buildings are built; the others are not shown
  public Func<string, bool> IsBuilt = _ => true;
  // Characters with something new for you get a mark above them
  public Func<string, bool> HasNews = _ => false;
  public bool Active { get; private set; } = false;

  private const float DragDistance = 6f;

  private Board _board = null!;
  private GridOverlay _grid = null!;
  private Dictionary<string, Vector2I> _cells = new();
  private readonly Dictionary<string, Texture2D> _textures = new();
  private string? _pressed = null;
  private Vector2I _grabOffset;
  private Vector2 _pressPosition;
  private bool _dragged = false;

  public void Initialize(Board board, GridOverlay grid)
  {
    _board = board;
    _grid = grid;
    ZIndex = 5;
    foreach (Building building in Buildings)
      _textures[building.Id] = GD.Load<Texture2D>(building.TexturePath);
  }

  // Shows the hub on the board. The buildings' cells are shared with the hub, so a move is kept in saves.
  public void Open(Dictionary<string, Vector2I> cells)
  {
    _cells = cells;
    foreach (Building building in Built)
    {
      if (!_cells.ContainsKey(building.Id))
        _cells[building.Id] = DefaultCells[building.Id];
    }

    _board.Clear();
    foreach (Vector2I cell in Board.Cells)
    {
      bool plaza = cell.X >= 3 && cell.X <= 12 && cell.Y >= 4 && cell.Y <= 11;
      _board.SetTerrain(cell, GlobalConstants.TerrainsData[plaza ? "stone_floor" : "grass"]);
    }
    foreach (Vector2I cell in new[] { new Vector2I(1, 2), new Vector2I(14, 3), new Vector2I(2, 13), new Vector2I(13, 14), new Vector2I(1, 9) })
      _board.SetProp(cell, GlobalConstants.PropsData["bush"]);

    Active = true;
    Show();
    QueueRedraw();
  }

  public void Close()
  {
    Active = false;
    _pressed = null;
    Hide();
    _board.Clear();
  }

  public override void _Input(InputEvent @event)
  {
    if (!Active)
      return;

    Control hovered = GetViewport().GuiGetHoveredControl();
    bool overBoard = hovered == null || hovered == _grid;
    Vector2I cell = _grid.GetCellUnderMouse(_grid.GetLocalMousePosition());

    if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
    {
      if (button.Pressed && overBoard)
      {
        _pressed = BuildingAt(cell);
        if (_pressed != null)
        {
          _grabOffset = cell - _cells[_pressed];
          _pressPosition = button.Position;
          _dragged = false;
        }
      }
      else if (!button.Pressed && _pressed != null)
      {
        string released = _pressed;
        _pressed = null;
        if (!_dragged)
          BuildingOpened?.Invoke(released);
      }
    }
    else if (@event is InputEventMouseMotion motion && _pressed != null)
    {
      if (motion.Position.DistanceTo(_pressPosition) > DragDistance)
        _dragged = true;
      Vector2I target = cell - _grabOffset;
      if (_dragged && target != _cells[_pressed] && Fits(_pressed, target))
        _cells[_pressed] = target;
    }
    QueueRedraw();
  }

  private IEnumerable<Building> Built => Buildings.Where(b => IsBuilt(b.Id));

  private string? BuildingAt(Vector2I cell)
  {
    return Built.FirstOrDefault(b => _cells.ContainsKey(b.Id) && CellsOf(b, _cells[b.Id]).Contains(cell))?.Id;
  }

  private static IEnumerable<Vector2I> CellsOf(Building building, Vector2I topLeft)
  {
    for (int x = 0; x < building.Size.X; x++)
      for (int y = 0; y < building.Size.Y; y++)
        yield return topLeft + new Vector2I(x, y);
  }

  // Inside the board, not on another building or a bush
  private bool Fits(string id, Vector2I topLeft)
  {
    Building building = Buildings.First(b => b.Id == id);
    HashSet<Vector2I> taken = Built.Where(b => b.Id != id).SelectMany(b => CellsOf(b, _cells[b.Id])).ToHashSet();
    return CellsOf(building, topLeft).All(c => GlobalFunctions.IsCellInsideGrid(c) && !taken.Contains(c) && _board.PropsGrid[c.X, c.Y] == null);
  }

  public override void _Draw()
  {
    if (!Active)
      return;

    float tile = GlobalConstants.TileSize;
    Font font = ThemeDB.FallbackFont;
    Vector2I mouseCell = _grid.GetCellUnderMouse(_grid.GetLocalMousePosition());
    string? hovered = _pressed ?? BuildingAt(mouseCell);

    foreach (Building building in Built)
    {
      Vector2 topLeft = CombatFx.CellCenter(_cells[building.Id]) - new Vector2(tile, tile) / 2;
      Rect2 rect = new(topLeft, (Vector2)building.Size * tile);
      DrawTextureRect(_textures[building.Id], rect, false);
      if (building.Id == hovered)
        DrawRect(rect, GamePalette.Gold, false, 2f);
      if (HasNews(building.Id))
      {
        Vector2 mark = new(rect.GetCenter().X, rect.Position.Y - 4);
        DrawCircle(mark, 9f, GamePalette.Gold);
        DrawString(font, mark + new Vector2(-3, 6), "!", HorizontalAlignment.Left, -1, 16, GamePalette.Background);
      }

      Vector2 size = font.GetStringSize(building.Name, HorizontalAlignment.Left, -1, 13);
      Vector2 at = new(rect.Position.X + (rect.Size.X - size.X) / 2, rect.End.Y + 14);
      DrawRect(new Rect2(at - new Vector2(4, 12), size + new Vector2(8, 4)), new Color(GamePalette.Background, 0.85f));
      DrawString(font, at, building.Name, HorizontalAlignment.Left, -1, 13, GamePalette.Text);
    }
  }
}
