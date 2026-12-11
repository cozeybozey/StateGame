using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The final boss: hits the 3 closest visible enemy units, and grows stronger as its own side falls
public partial class Keeper : Unit
{
  private const int Targets = 3;

  protected override void Start()
  {
    _globalSignals.GridEntityDied += OnUnitDied;
  }

  public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    List<LineOfSight.Target> visible = LineOfSight.FindVisibleEnemies(GetOccupiedCells(), Side, units, terrainGrid, propsGrid);
    if (visible.Count == 0)
      return SelectTarget(LineOfSight.FindClosest(GetOccupiedCells(), Side, units, terrainGrid, propsGrid));

    List<Vector2I> own = GetOccupiedCells();
    return visible
      .OrderBy(t => own.Min(c => (c - t.Cell).LengthSquared()))
      .Take(Targets)
      .Select(t => t.Cell)
      .ToList();
  }

  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    foreach (Vector2I target in targets)
    {
      Unit targetUnit = unitsGrid[target.X, target.Y];
      if (targetUnit != null)
        targetUnit.ChangeHealth(-Damage, this);
      else if (propsGrid[target.X, target.Y] is Prop prop && prop.Damageable)
        prop.ChangeHealth(-Damage, this);
    }
  }

  private void OnUnitDied(GridEntity gridEntity)
  {
    if (!IsInsideTree() || gridEntity is not Unit unit || unit == this)
      return;

    if (unit.Side == Side)
      ChangeDamage(1);
  }

  public override void _ExitTree()
  {
    if (_globalSignals != null)
      _globalSignals.GridEntityDied -= OnUnitDied;
  }
}
