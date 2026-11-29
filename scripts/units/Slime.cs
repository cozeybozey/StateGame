using Godot;
using System;
using System.Collections.Generic;

// Splits into a small slime on each of its four cells when it dies
public partial class Slime : Unit
{
  public override void DeathRattle(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    UnitInfo smallInfo = GlobalConstants.UnitsData["small_slime"];
    Node unitsNode = GetTree().CurrentScene.GetNode("Units");
    foreach (Vector2I cell in GetOccupiedCells())
    {
      unitsGrid[cell.X, cell.Y] = null!;
      Unit small = GD.Load<PackedScene>(smallInfo.ScenePath).Instantiate<Unit>();
      small.Initialize(smallInfo, Side, cell);
      small.SetPlayData(unitsGrid, terrainGrid, propsGrid, units, deadUnits, _activeUnitsLayer, _targetedCellsLayer);
      unitsNode.AddChild(small);
    }
    SpawnFloatingText("Split", GamePalette.Section(3));
  }
}
