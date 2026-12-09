using Godot;
using System.Collections.Generic;

// Every turn of the world, the units of its side that stand next to it gain damage
public partial class WarBanner : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    HashSet<Unit> buffed = new();
    for (int dx = -1; dx <= 1; dx++)
    {
      for (int dy = -1; dy <= 1; dy++)
      {
        Vector2I cell = OccupiedMainCell + new Vector2I(dx, dy);
        if (!GlobalFunctions.IsCellInsideGrid(cell))
          continue;

        Unit unit = unitsGrid[cell.X, cell.Y];
        if (unit != null && unit.Side == Side && buffed.Add(unit))
          unit.ChangeDamage(Side && Relics.Has("war_drum") ? Relics.Amount("war_drum") : Damage);
      }
    }
  }
}
