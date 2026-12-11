using Godot;
using System.Collections.Generic;

// Every turn of the world, carries the unit standing on it one cell to the right, whichever side it is on
public partial class ConveyorBelt : Prop
{
  // Units already carried in the current turn of the world, so a row of belts moves a unit one cell, not the whole row
  private static readonly HashSet<Unit> Carried = new();
  private static ulong _carriedFrame;

  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    ulong frame = Engine.GetProcessFrames();
    if (frame != _carriedFrame)
    {
      Carried.Clear();
      _carriedFrame = frame;
    }

    Unit unit = unitsGrid[OccupiedMainCell.X, OccupiedMainCell.Y];
    if (unit == null || !GodotObject.IsInstanceValid(unit) || Carried.Contains(unit))
      return;
    Vector2I target = unit.OccupiedMainCell + Vector2I.Right;
    if (GlobalFunctions.CanMoveToCell(unit, target, unitsGrid, terrainGrid, propsGrid))
    {
      Carried.Add(unit);
      unit.MoveToCell(target, playing: true);
    }
  }
}
