using Godot;
using System;
using System.Collections.Generic;

public partial class Fire : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    Unit unit = unitsGrid[OccupiedMainCell.X, OccupiedMainCell.Y];
    if (unit != null && !(Side && unit.Side && Relics.Has("ember_heart")))
      unit.ChangeHealth(-BurnDamage(), this);
  }

  // Relics and level rules make fire on one half of the board hotter
  private int BurnDamage()
  {
    int extra = Side ? (LevelRules.Has("blazing") ? 2 : 0) : (Relics.Has("hellfire_brand") ? 2 : 0);
    return Damage + extra;
  }
}
