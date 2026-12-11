using Godot;
using System.Collections.Generic;

// Attacks like an archer; when the fight starts, the allies directly left and right of it gain armor
public partial class Rootwarden : Unit
{
  private const int ArmorGiven = 1;

  public override void GameStart()
  {
    base.GameStart();
    foreach (Unit unit in NeighbourAllies())
      unit.ChangeArmor(ArmorGiven);
  }

  // Allies on a cell directly left or right of one of its cells, each counted once
  private HashSet<Unit> NeighbourAllies()
  {
    HashSet<Unit> found = new();
    foreach (Vector2I cell in GetOccupiedCells())
    {
      foreach (Vector2I side in new[] { Vector2I.Left, Vector2I.Right })
      {
        Vector2I next = cell + side;
        if (!GlobalFunctions.IsCellInsideGrid(next))
          continue;
        Unit unit = _unitsGrid[next.X, next.Y];
        if (unit != null && unit != this && unit.Side == Side)
          found.Add(unit);
      }
    }
    return found;
  }
}
