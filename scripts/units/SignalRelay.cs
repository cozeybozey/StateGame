using Godot;
using System.Collections.Generic;
using System.Linq;

// Attacks like an archer, with +1 damage for each other friendly machine in its row when the fight starts
public partial class SignalRelay : Unit
{
  public override void GameStart()
  {
    base.GameStart();
    HashSet<int> rows = GetOccupiedCells().Select(c => c.Y).ToHashSet();
    int machines = _units.Count(u => u != this && u.Side == Side && u.Types.Contains("machinery") && u.GetOccupiedCells().Any(c => rows.Contains(c.Y)));
    if (machines > 0)
      ChangeDamage(machines);
  }
}
