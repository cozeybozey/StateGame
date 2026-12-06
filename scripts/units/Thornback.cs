using Godot;
using System;

// Hurts every enemy unit that hits it, from any distance
public partial class Thornback : Unit
{
  private const int Spikes = 1;
  // A thornback hurting another thornback does not start a chain of spikes
  private static bool _spiking = false;

  public override int ChangeHealth(int amount, GridEntity? source)
  {
    int result = base.ChangeHealth(amount, source);
    if (amount < 0 && !_spiking && source is Unit attacker && GodotObject.IsInstanceValid(attacker) && attacker.Side != Side)
    {
      _spiking = true;
      attacker.ChangeHealth(-Spikes, this);
      _spiking = false;
    }
    return result;
  }
}
