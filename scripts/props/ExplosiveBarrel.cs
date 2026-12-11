using Godot;
using System.Collections.Generic;

// Cover that explodes when it is destroyed, hurting every unit around it and setting off other barrels
public partial class ExplosiveBarrel : Prop
{
  public override void DeathRattle(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    SpawnFloatingText("Boom", Colors.Orange);
    Sfx.Play(Sound.Explosion, -4);
    for (int dx = -1; dx <= 1; dx++)
    {
      for (int dy = -1; dy <= 1; dy++)
      {
        Vector2I cell = OccupiedMainCell + new Vector2I(dx, dy);
        if (!GlobalFunctions.IsCellInsideGrid(cell))
          continue;

        Unit unit = unitsGrid[cell.X, cell.Y];
        if (unit != null && IsInstanceValid(unit) && !(Side && unit.Side && Relics.Has("blast_padding")))
          unit.ChangeHealth(-Damage, this);

        Prop prop = propsGrid[cell.X, cell.Y];
        if (prop != null && prop != this && IsInstanceValid(prop) && prop.Damageable)
          prop.ChangeHealth(-Damage, this);
      }
    }
  }
}
