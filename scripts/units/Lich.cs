using Godot;
using System.Linq;

// Attacks like an archer; when the fight starts and every friendly unit is rotten, it grows much stronger
public partial class Lich : Unit
{
  private const int DamageGained = 3;
  private const int HealthGained = 8;

  public override void GameStart()
  {
    base.GameStart();
    if (_units.Where(u => u.Side == Side).All(u => u.Types.Contains("rotten")))
    {
      ChangeDamage(DamageGained);
      ChangeMaxHealth(HealthGained);
    }
  }
}
