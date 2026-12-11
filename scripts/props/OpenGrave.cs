using Godot;
using System.Collections.Generic;

// Every turn of the world, drags a badly hurt unit standing in it under, whichever side it is on
public partial class OpenGrave : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Unit unit = unitsGrid[OccupiedMainCell.X, OccupiedMainCell.Y];
    if (unit != null && GodotObject.IsInstanceValid(unit) && unit.Health > 0 && unit.Health <= Damage)
      unit.ChangeHealth(-unit.Health, this);
  }
}
