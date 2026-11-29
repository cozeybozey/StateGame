using Godot;
using System.Collections.Generic;
using System.Linq;

// Every turn of the world, drains every unit next to it, whichever side it is on
public partial class SoulLantern : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Vector2I at = OccupiedMainCell;
    List<Unit> next = new();
    for (int dx = -1; dx <= 1; dx++)
    {
      for (int dy = -1; dy <= 1; dy++)
      {
        Vector2I cell = at + new Vector2I(dx, dy);
        if (cell == at || !GlobalFunctions.IsCellInsideGrid(cell))
          continue;
        Unit unit = unitsGrid[cell.X, cell.Y];
        if (unit != null && GodotObject.IsInstanceValid(unit) && !next.Contains(unit))
          next.Add(unit);
      }
    }
    foreach (Unit unit in next.ToList())
      unit.ChangeHealth(-Damage, this);
  }
}
