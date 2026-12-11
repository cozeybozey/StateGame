using Godot;
using System.Collections.Generic;

// Every turn of the world, slows the unit standing in it, whichever side it is on, but never to a standstill
public partial class SapPool : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Unit unit = unitsGrid[OccupiedMainCell.X, OccupiedMainCell.Y];
    if (unit != null && GodotObject.IsInstanceValid(unit) && unit.Speed > 1)
      unit.ChangeSpeed(-1);
  }
}
