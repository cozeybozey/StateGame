using Godot;
using System;
using System.Collections.Generic;

// Grows from every death on the board: +1 max health whenever any other unit dies
public partial class BoneCollector : Unit
{
  protected override void Start()
  {
    _globalSignals.GridEntityDied += OnDied;
  }

  private void OnDied(GridEntity entity)
  {
    if (!IsInsideTree() || entity is not Unit unit || unit == this || Health <= 0)
      return;
    ChangeMaxHealth(1);
  }

  public override void _ExitTree()
  {
    if (_globalSignals != null)
      _globalSignals.GridEntityDied -= OnDied;
  }
}
