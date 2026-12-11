using Godot;
using System.Linq;

// Attacks like an archer; when the fight starts, every friendly demon behind it in its column gains damage
public partial class Warlord : Unit
{
  private const int DamageGiven = 1;

  public override void GameStart()
  {
    base.GameStart();
    Vector2I main = OccupiedMainCell;
    foreach (Unit unit in _units.Where(u => u != this && u.Side == Side && u.Types.Contains("demonic")))
    {
      // Behind is further from the enemy: lower rows for the player, higher rows for the enemy
      bool behind = unit.GetOccupiedCells().Any(c => c.X == main.X && (Side ? c.Y > main.Y : c.Y < main.Y));
      if (behind)
        unit.ChangeDamage(DamageGiven);
    }
  }
}
