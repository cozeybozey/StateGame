using Godot;
using System;
using System.Linq;

// Hurts enemies that hit it from right next to it
public partial class Thornback : Unit
{
  private const int Spikes = 2;
  // A thornback hurting another thornback does not start a chain of spikes
  private static bool _spiking = false;

  public override int ChangeHealth(int amount, GridEntity? source)
  {
    int result = base.ChangeHealth(amount, source);
    if (amount < 0 && !_spiking && source is Unit attacker && GodotObject.IsInstanceValid(attacker) && attacker.Side != Side && IsNextTo(attacker))
    {
      _spiking = true;
      attacker.ChangeHealth(-Spikes, this);
      _spiking = false;
    }
    return result;
  }

  private bool IsNextTo(Unit other)
  {
    return GetOccupiedCells().Any(a => other.GetOccupiedCells().Any(b => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) == 1));
  }
}
