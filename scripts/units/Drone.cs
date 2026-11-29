using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Flies over cover: attacks the closest enemy unit, whether it can see it or not
public partial class Drone : Unit
{
  public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    List<Vector2I> own = GetOccupiedCells();
    Vector2I? closest = units
      .Where(u => GodotObject.IsInstanceValid(u) && u.Side != Side && u.Health > 0)
      .SelectMany(u => u.GetOccupiedCells())
      .OrderBy(c => own.Min(o => (o - c).LengthSquared()))
      .Select(c => (Vector2I?)c)
      .FirstOrDefault();
    return closest == null ? new List<Vector2I>() : [closest.Value];
  }
}
