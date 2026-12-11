using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Every turn of the world, zaps the closest unit within reach, whichever side it is on
public partial class TeslaCoil : Prop
{
  private const int Reach = 3;

  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Vector2I at = OccupiedMainCell;
    Unit? target = units
      .Where(u => GodotObject.IsInstanceValid(u) && u.Health > 0)
      .Select(u => (Unit: u, Distance: u.GetOccupiedCells().Min(c => Math.Max(Math.Abs(c.X - at.X), Math.Abs(c.Y - at.Y)))))
      .Where(t => t.Distance <= Reach)
      .OrderBy(t => t.Distance)
      .ThenBy(_ => GD.Randi())
      .Select(t => t.Unit)
      .FirstOrDefault();
    if (target == null)
      return;
    SpawnFloatingText("Zap", GamePalette.Section(2));
    Sfx.Play(Sound.Laser, -8);
    target.ChangeHealth(-Damage, this);
  }
}
