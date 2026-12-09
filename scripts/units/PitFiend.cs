using Godot;
using System;
using System.Collections.Generic;
using System.Drawing;

public partial class PitFiend : Unit
{
  private const int HealthPerDemon = 2;

  protected override void Start()
  {
    _globalSignals.GridEntityDied += OnUnitDied;
    _globalSignals.GridEntitySpawned += OnUnitSpawned;
  }

  public override void GameStart()
  {
    int extraMaxHealth = 0;
    foreach (Unit unit in _units)
    {
      if (unit.Side == Side && unit.Types.Contains("demonic") && unit != this)
        extraMaxHealth += HealthPerDemon;
    }

    if (extraMaxHealth > 0)
      ChangeMaxHealth(extraMaxHealth);
  }

  private void OnUnitDied(GridEntity gridEntity)
  {
    if (!IsInsideTree() || gridEntity is not Unit unit)
      return;

    if (unit.Side == Side && unit.Types.Contains("demonic"))
      ChangeMaxHealth(-HealthPerDemon);
  }

  private void OnUnitSpawned(GridEntity gridEntity, bool playing)
  {
    if (!IsInsideTree() || gridEntity is not Unit unit || !playing)
      return;

    if (unit.Side == Side && unit.Types.Contains("demonic"))
      ChangeMaxHealth(HealthPerDemon);
  }

  public override void _ExitTree()
  {
    if (_globalSignals != null)
    {
      _globalSignals.GridEntityDied -= OnUnitDied;
      _globalSignals.GridEntitySpawned -= OnUnitSpawned;
    }
  }

  public static new int ScorePlacement(Vector2I pos, UnitInfo unitInfo, UnitInfo[,] unitsGrid, TerrainInfo[,] terrainGrid, PropInfo[,] propsGrid)
  {
    // Strongly prefer front rows
    return pos.Y + GlobalFunctions.StandardUnitScorePlacement(pos, unitInfo, unitsGrid, terrainGrid, propsGrid);
  }
}
