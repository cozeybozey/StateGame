using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Blob : Unit
{
  private Vector2I _newOccupiedMainCell;
  private List<Vector2I> _newOccupiedCells = new List<Vector2I>();

  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    // A consumed unit can split into new units on cells that were already cleared, so go on until all are empty
    while (!_dead && targets.Select(t => unitsGrid[t.X, t.Y]).FirstOrDefault(u => u != null && u != this) is Unit unit)
    {
      // Consume the unit by killing it and gaining its stats
      unit.SpawnFloatingText("Consumed", Colors.Red);
      ChangeMaxHealth(unit.MaxHealth);
      ChangeDamage(unit.Damage);
      ChangeArmor(unit.Armor);
      ChangeSpeed(unit.Speed);
      unit.Die();
    }

    // The death of a consumed unit can kill this one, and without targets there is no room to grow
    if (_dead || targets.Count == 0)
      return;

    List<Vector2I> oldOccupiedCells = GetOccupiedCells();
    MoveToCell(_newOccupiedMainCell, true);
    OccupiedCells = new List<Vector2I>(_newOccupiedCells);
    Vector2I cellDimensions = GlobalFunctions.CellsToDimensions(OccupiedCells);
    Vector2I relPos = GlobalFunctions.GetRelPosInCells(OccupiedCells, OccupiedCells[0]);
    GlobalPosition = GlobalFunctions.CellToGlobalPosition(OccupiedMainCell, cellDimensions.X, cellDimensions.Y, relPos);
    _globalSignals.EmitSignal(GlobalSignals.SignalName.SizeChanged, this, new Godot.Collections.Array<Vector2I>(oldOccupiedCells));
    StopMove();
    _restScale = GlobalFunctions.CellsToDimensions(OccupiedCells);
    _sprite.Scale = _restScale;
    LayoutBars();
  }

  public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Vector2I currentDimensions = GlobalFunctions.CellsToDimensions(OccupiedCells);
    int currentSize = currentDimensions.X; // Can also use Y here cause unit should be square
    int newSize = currentSize + 1;

    // Build list of valid directions to expand (as topLeft offsets)
    // Each direction shifts the square's topLeft and grows it by 1
    var candidates = new List<Vector2I>
    {
        new Vector2I(OccupiedMainCell.X, OccupiedMainCell.Y), // downRight: topLeft stays, bottom-right grows
        new Vector2I(OccupiedMainCell.X - 1, OccupiedMainCell.Y), // downLeft:  topLeft shifts left, bottom-left grows
        new Vector2I(OccupiedMainCell.X, OccupiedMainCell.Y - 1), // upRight:   topLeft shifts up, top-right grows
        new Vector2I(OccupiedMainCell.X - 1, OccupiedMainCell.Y - 1), // upLeft:    topLeft shifts up-left
    };

    var valid = candidates.Where(c =>
        c.X >= 0 &&
        c.Y >= 0 &&
        c.X + newSize <= GlobalConstants.GridSize.X &&
        c.Y + newSize <= GlobalConstants.GridSize.Y
    ).ToList();

    if (valid.Count == 0) return [];

    Random random = new();
    Vector2I chosen = valid[random.Next(valid.Count)];
    _newOccupiedMainCell = chosen;

    // Collect all cells in the new square, minus the ones already occupied
    List<Vector2I> newCells = new();
    _newOccupiedCells.Clear();
    for (int y = 0; y < newSize; y++)
    {
      for (int x = 0; x < newSize; x++)
      {
        var cell = new Vector2I(x, y);
        _newOccupiedCells.Add(cell);
        bool alreadyOwned =
            x + _newOccupiedMainCell.X >= OccupiedMainCell.X && x + _newOccupiedMainCell.X < OccupiedMainCell.X + currentSize &&
            y + _newOccupiedMainCell.Y >= OccupiedMainCell.Y && y + _newOccupiedMainCell.Y < OccupiedMainCell.Y + currentSize;
        if (!alreadyOwned)
          newCells.Add(cell + _newOccupiedMainCell);
      }
    }

    return newCells;
  }

  public static new int ScorePlacement(Vector2I pos, UnitInfo unitInfo, UnitInfo[,] unitsGrid, TerrainInfo[,] terrainGrid, PropInfo[,] propsGrid)
  {
    int score = 0;
    foreach (Vector2I cell in GlobalFunctions.GetSurroundingCells(pos, unitInfo.OccupiedCells, false, includeDiagonals: true))
    {
      if (unitsGrid[cell.X, cell.Y] != null)
        score += 5; // Favor placements that can consume more units
    }

    return score;
  }
}
