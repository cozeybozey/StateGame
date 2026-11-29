using Godot;
using System;
using System.Collections.Generic;

// Hits the closest enemy it can see and gains +1 speed for every 4 times an ally takes damage
public partial class Sadist : Unit
{
  private const int HitsPerSpeed = 4;
  private int _allyHits;

  protected override void Start()
  {
    _globalSignals.DamageTaken += OnDamageTaken;
  }

  private void OnDamageTaken(GridEntity entity, int amount)
  {
    if (!IsInsideTree() || Health <= 0 || amount <= 0 || entity is not Unit unit || unit == this || unit.Side != Side)
      return;
    _allyHits++;
    if (_allyHits % HitsPerSpeed == 0)
      ChangeSpeed(1);
  }

  public override void _ExitTree()
  {
    if (_globalSignals != null)
      _globalSignals.DamageTaken -= OnDamageTaken;
  }
}
