using Godot;

// Attacks like an archer; when the fight starts, every other friendly holy unit gains max health
public partial class ChoirLeader : Unit
{
  private const int HealthGiven = 2;

  public override void GameStart()
  {
    base.GameStart();
    foreach (Unit unit in _units)
    {
      if (unit != this && unit.Side == Side && unit.Types.Contains("holy"))
        unit.ChangeMaxHealth(HealthGiven);
    }
  }
}
