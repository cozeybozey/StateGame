using Godot;
using System;
using System.Collections.Generic;

public partial class Masochist : Unit
{
  // Damage gained is half of all damage taken this fight, rounded down, so single points add up
  private int _damageTaken;

  public override int ChangeHealth(int amount, GridEntity? unit)
  {
    int effectiveAmount = base.ChangeHealth(amount, unit);
    if (amount < 0)
    {
      int gainedBefore = _damageTaken / 2;
      _damageTaken -= amount;
      if (_damageTaken / 2 > gainedBefore)
        ChangeDamage(_damageTaken / 2 - gainedBefore);
    }
    return effectiveAmount;
  }

  public static new int ScorePlacement(Vector2I pos, UnitInfo unitInfo, UnitInfo[,] unitsGrid, TerrainInfo[,] terrainGrid, PropInfo[,] propsGrid)
  {
    // Strongly prefer front rows
    return pos.Y + GlobalFunctions.StandardUnitScorePlacement(pos, unitInfo, unitsGrid, terrainGrid, propsGrid);
  }
}
