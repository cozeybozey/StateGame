using Godot;
using System.Collections.Generic;

// Heals the unit standing in it every turn of the world, whichever side it is on
public partial class HealingSpring : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Unit unit = unitsGrid[OccupiedMainCell.X, OccupiedMainCell.Y];
    if (unit != null && unit.Health < unit.MaxHealth)
      unit.ChangeHealth(Damage, this);
  }
}
