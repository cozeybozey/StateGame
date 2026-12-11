using Godot;
using System.Collections.Generic;

// Every turn of the world, every unit next to it trades health for damage, whichever side it is on
public partial class DemonIdol : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    foreach (Unit unit in PropNeighbours.Units(OccupiedMainCell, unitsGrid))
    {
      unit.ChangeDamage(1);
      unit.ChangeHealth(-Damage, this);
    }
  }
}
