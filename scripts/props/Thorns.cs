using Godot;
using System.Collections.Generic;

// Hurts the unit standing in it every turn of the world, whichever side it is on
public partial class Thorns : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Unit unit = unitsGrid[OccupiedMainCell.X, OccupiedMainCell.Y];
    if (unit != null && GodotObject.IsInstanceValid(unit))
      unit.ChangeHealth(-Damage, this);
  }
}
