using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Gives armor to the ally it can see with the least armor, up to a limit
public partial class Bellringer : Unit
{
  private const int MaxArmor = 3;

  public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Unit? target = units
      .Where(u => u != this && GodotObject.IsInstanceValid(u) && u.Side == Side && u.Armor < MaxArmor && LineOfSight.CanSeeUnit(GetOccupiedCells(), u, terrainGrid, propsGrid))
      .OrderBy(u => u.Armor)
      .ThenBy(u => GetOccupiedCells().Min(a => u.GetOccupiedCells().Min(b => (a - b).LengthSquared())))
      .FirstOrDefault();
    return target == null ? new List<Vector2I>() : [target.GetOccupiedCells()[0]];
  }

  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    foreach (Vector2I target in targets)
    {
      Unit targetUnit = unitsGrid[target.X, target.Y];
      if (targetUnit != null && targetUnit.Armor < MaxArmor)
        targetUnit.ChangeArmor(Math.Min(Damage, MaxArmor - targetUnit.Armor));
    }
  }
}
