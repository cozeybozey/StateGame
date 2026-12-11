using Godot;
using System.Collections.Generic;
using System.Linq;

// Darkens the cells that the dragged or hovered unit cannot reach, and outlines what it would attack first.
// Healers show the allies they can see on their own half instead. Units that hit an area tint the cells around
// each target, and units that act on cells set by where they stand tint those cells. Hovering also works during a battle.
public partial class SightPreview : Node2D
{
  private Board _board = null!;
  private GridOverlay _grid = null!;
  private UnitInfo? _unit = null;
  private Vector2I _cell;
  private bool _side;

  public void Initialize(Board board, GridOverlay grid)
  {
    _board = board;
    _grid = grid;
    ZIndex = 15;
  }

  public override void _Process(double delta)
  {
    FindUnit();
    QueueRedraw();
  }

  private void FindUnit()
  {
    _unit = null;
    if (!_grid.IsVisibleInTree())
      return;

    Control hovered = GetViewport().GuiGetHoveredControl();
    Viewport viewport = GetViewport();
    Vector2I cell = _grid.GetCellUnderMouse(_grid.GetLocalMousePosition());

    if (viewport.GuiIsDragging() && !_board.InBattle)
    {
      if (viewport.GuiGetDragData().Obj is not DragPayload payload || !GlobalFunctions.IsCellInsideGrid(cell) || !_grid.CanPlace(payload, cell))
        return;
      _unit = payload.Unit;
      _cell = cell;
      _side = !_grid.EditsEnemySide;
    }
    else if ((hovered == null || hovered == _grid) && GlobalFunctions.IsCellInsideGrid(cell))
    {
      Unit unit = _board.UnitsGrid[cell.X, cell.Y];
      if (unit == null || !IsInstanceValid(unit))
        return;
      _unit = unit.GetStartInfo();
      _cell = unit.OccupiedMainCell;
      _side = unit.Side;
    }

    if (_unit != null && _unit.Targeting == "" && !HasPattern(_unit.Id))
      _unit = null;
  }

  public override void _Draw()
  {
    if (_unit == null)
      return;

    List<Vector2I> cells = _unit.OccupiedCells.ConvertAll(offset => _cell + offset);
    Vector2 tile = new(GlobalConstants.TileSize, GlobalConstants.TileSize);
    if (_unit.Targeting == "")
    {
      DrawPattern(cells, tile);
      return;
    }
    HashSet<Vector2I> reach = GetReach(cells);

    bool healer = _unit.Targeting == "allies";
    foreach (Vector2I cell in Board.Cells)
    {
      bool otherHalf = cell.Y < GlobalConstants.GridSize.Y / 2 == _side;
      if (otherHalf != healer && !reach.Contains(cell))
        DrawRect(new Rect2(CombatFx.CellCenter(cell) - tile / 2, tile), new Color(0, 0, 0, 0.5f));
    }

    foreach (List<Vector2I> target in GetTargets(cells, reach))
    {
      foreach (Vector2I cell in AreaAround(target[0]))
        DrawRect(new Rect2(CombatFx.CellCenter(cell) - tile / 2, tile), GamePalette.Enemy with { A = 0.3f });
      foreach (var edge in OverlayLayer.GetOutlineEdges(target, CombatFx.CellCenter, tile))
        DrawLine(edge.Item1, edge.Item2, healer ? GamePalette.Support : GamePalette.Enemy, 3f);
    }
  }

  // The cells this unit can hit: what it sees, or only the cells its beam or column passes. Random attacks pick from these.
  private HashSet<Vector2I> GetReach(List<Vector2I> cells)
  {
    Terrain[,] terrain = _board.TerrainGrid;
    Prop[,] props = _board.PropsGrid;
    IEnumerable<Vector2I> reach = _unit!.Targeting switch
    {
      "column" or "column_units" => cells.SelectMany(cell => UpToFirstUnit(LineOfSight.GetColumn(cell, _side, terrain, props))),
      "above" => Board.Cells.Where(cell => cell.Y < GlobalConstants.GridSize.Y / 2 == _side),
      "beam" => new[] { _cell, _cell + Vector2I.Right }.SelectMany(cell => LineOfSight.GetColumn(cell, _side, terrain, props)),
      "rows" => cells.SelectMany(cell => Enumerable.Range(0, GlobalConstants.GridSize.X)
        .Select(x => new Vector2I(x, GlobalConstants.GridSize.Y - cell.Y - 1))),
      _ => Board.Cells.Where(cell => LineOfSight.CanSee(cells, cell, terrain, props)),
    };
    return reach.ToHashSet();
  }

  // The cells of each enemy or prop that the next action would hit
  private List<List<Vector2I>> GetTargets(List<Vector2I> cells, HashSet<Vector2I> reach)
  {
    Terrain[,] terrain = _board.TerrainGrid;
    Prop[,] props = _board.PropsGrid;
    LineOfSight.Target? target = _unit!.Targeting switch
    {
      "closest" => LineOfSight.FindClosest(cells, _side, _board.Units, terrain, props),
      "farthest" => LineOfSight.FindFarthest(cells, _side, _board.Units, terrain, props),
      "column" => LineOfSight.FindInColumn(cells, _side, _board.UnitsGrid, terrain, props, hitsProps: true),
      "column_units" => LineOfSight.FindInColumn(cells, _side, _board.UnitsGrid, terrain, props, hitsProps: false),
      _ => null,
    };

    if (target != null)
      return [CellsOf(target.Cell, target.Obstacle)];

    if (_unit.Targeting is "column" or "column_units" or "random_cells" or "above")
      return [];

    // Healers can heal every ally they see
    if (_unit.Targeting == "allies")
    {
      return _board.Units
        .Where(u => IsInstanceValid(u) && u.Side == _side && !u.GetOccupiedCells().SequenceEqual(cells) && u.GetOccupiedCells().Any(reach.Contains))
        .Select(u => u.GetOccupiedCells())
        .ToList();
    }

    // Beams and rows hit every enemy they reach, and random attacks pick one of them
    return _board.Units
      .Where(u => IsInstanceValid(u) && u.Side != _side && u.GetOccupiedCells().Any(reach.Contains))
      .Select(u => u.GetOccupiedCells())
      .ToList();
  }

  // The cells hit along with a target, for units whose attack covers an area
  private List<Vector2I> AreaAround(Vector2I target)
  {
    IEnumerable<Vector2I> area = _unit!.Id switch
    {
      "bomber" => from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select target + new Vector2I(dx, dy),
      "archdemon" => [target, target + Vector2I.Up, target + Vector2I.Down, target + Vector2I.Left, target + Vector2I.Right],
      "paladin" => PaladinSquare(target),
      _ => [],
    };
    return area.Where(GlobalFunctions.IsCellInsideGrid).ToList();
  }

  // The 2 by 2 square a Paladin hits: it reaches away from the Paladin's side and stays inside the board
  private IEnumerable<Vector2I> PaladinSquare(Vector2I target)
  {
    int x0 = Mathf.Clamp(target.X, 0, GlobalConstants.GridSize.X - 2);
    bool enemyTarget = _board.UnitsGrid[target.X, target.Y] is Unit unit && !unit.Side;
    int y0 = Mathf.Clamp(enemyTarget ? target.Y - 1 : target.Y, 0, GlobalConstants.GridSize.Y - 2);
    return [new(x0, y0), new(x0 + 1, y0), new(x0, y0 + 1), new(x0 + 1, y0 + 1)];
  }

  // Units without a targeting rule that act on cells set by where they stand
  private static bool HasPattern(string id) => id is "nurse" or "booster" or "mover" or "beacon_of_light" or "blob" or "guardian"
    or "pusher" or "hellhound" or "wolf" or "avatar_of_nature" or "charger";

  // Tints the cells the unit acts on and outlines the units it would act on now
  private void DrawPattern(List<Vector2I> cells, Vector2 tile)
  {
    Terrain[,] terrain = _board.TerrainGrid;
    Prop[,] props = _board.PropsGrid;
    int forward = _side ? -1 : 1;
    bool support = _unit!.Id is "nurse" or "booster" or "mover" or "beacon_of_light" or "guardian";
    List<Vector2I> area = new();
    List<List<Vector2I>> targets = new();

    switch (_unit.Id)
    {
      case "nurse":
        area.Add(_cell + new Vector2I(0, forward));
        break;
      case "booster":
        area.Add(_cell + Vector2I.Right);
        break;
      case "mover" or "beacon_of_light" or "blob":
        area.AddRange(cells.SelectMany(c => from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select c + new Vector2I(dx, dy)).Distinct().Where(c => !cells.Contains(c)));
        break;
      case "guardian":
        foreach (Vector2I cell in cells)
          for (Vector2I behind = cell - new Vector2I(0, forward); GlobalFunctions.IsCellInsideGrid(behind) && !cells.Contains(behind); behind -= new Vector2I(0, forward))
            area.Add(behind);
        break;
      case "pusher":
        for (int x = cells.Min(c => c.X) - 1; x >= 0; x--)
          area.Add(new Vector2I(x, _cell.Y));
        break;
      case "charger":
        if (LineOfSight.FindFarthest(cells, _side, _board.Units, terrain, props) is LineOfSight.Target farthest)
          targets.Add(CellsOf(farthest.Cell, farthest.Obstacle));
        break;
      default:
        // Jumpers and the Avatar of Nature go for the enemy unit closest to their side of the board
        Unit? frontmost = _board.Units
          .Where(u => IsInstanceValid(u) && u.Side != _side)
          .OrderByDescending(u => _side ? u.OccupiedMainCell.Y : -u.OccupiedMainCell.Y)
          .ThenBy(u => u.OccupiedMainCell.X)
          .FirstOrDefault();
        if (frontmost != null)
          targets.Add(frontmost.GetOccupiedCells());
        break;
    }

    Color color = support ? GamePalette.Support : GamePalette.Enemy;
    area = area.Where(GlobalFunctions.IsCellInsideGrid).ToList();
    foreach (Vector2I cell in area)
      DrawRect(new Rect2(CombatFx.CellCenter(cell) - tile / 2, tile), color with { A = 0.25f });

    // Units in the tinted cells that it would act on: allies for supporters, anyone for the rest
    targets.AddRange(_board.Units
      .Where(u => IsInstanceValid(u) && (!support || u.Side == _side) && !u.GetOccupiedCells().SequenceEqual(cells) && u.GetOccupiedCells().Any(area.Contains))
      .Select(u => u.GetOccupiedCells()));
    foreach (List<Vector2I> target in targets)
      foreach (var edge in OverlayLayer.GetOutlineEdges(target, CombatFx.CellCenter, tile))
        DrawLine(edge.Item1, edge.Item2, color, 3f);
  }

  // The column ends at the first unit in it
  private List<Vector2I> UpToFirstUnit(List<Vector2I> column)
  {
    int end = column.FindIndex(cell => _board.UnitsGrid[cell.X, cell.Y] != null);
    return end < 0 ? column : column.GetRange(0, end + 1);
  }

  private List<Vector2I> CellsOf(Vector2I cell, bool obstacle)
  {
    Unit unit = _board.UnitsGrid[cell.X, cell.Y];
    return unit != null && !obstacle ? unit.GetOccupiedCells() : [cell];
  }
}
