using Godot;
using System;
using System.Collections.Generic;

public partial class Wraith : Unit
{
  private const float MissChance = 0.25f;

  public override int ChangeHealth(int amount, GridEntity? unit)
  {
    if (amount > 0 || _rng.Randf() >= MissChance)
      return base.ChangeHealth(amount, unit);
    else
    {
      SpawnFloatingText("Missed", Colors.Green);
      return 0;
    }
  }
}
