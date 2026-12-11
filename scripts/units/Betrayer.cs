using Godot;
using System;
using System.Collections.Generic;

public partial class Betrayer : Unit
{
  Unit? _targetUnit = null;

  public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    // Only enemies it can see are turned
    List<Unit> availableUnits = new List<Unit>();
    foreach (Unit unit in units)
    {
      bool protectedByIronWill = !Side && unit.Side && Relics.Has("iron_will");
      if (unit.Side != Side && !protectedByIronWill && LineOfSight.CanSee(GetOccupiedCells(), unit.OccupiedMainCell, terrainGrid, propsGrid))
        availableUnits.Add(unit);
    }

    if (availableUnits.Count == 0)
      return new List<Vector2I>();

    _targetUnit = availableUnits[_rng.RandiRange(0, availableUnits.Count - 1)];

    return [_targetUnit.OccupiedMainCell];
  }

  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    if (_targetUnit != null)
    {
      _targetUnit.SwitchSides();
    }
  }
}
