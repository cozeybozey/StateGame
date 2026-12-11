using Godot;
using System.Collections.Generic;
using System.Linq;

// Every turn of the world, heals every unit next to it, whichever side it is on
public partial class SunAltar : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    foreach (Unit unit in PropNeighbours.Units(OccupiedMainCell, unitsGrid))
    {
      if (unit.Health < unit.MaxHealth)
        unit.ChangeHealth(Mathf.Min(Damage, unit.MaxHealth - unit.Health), this);
    }
  }
}
