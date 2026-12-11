using Godot;
using System.Collections.Generic;

// When destroyed, a zombie joins the side of the board the grave stands on.
// The zombie counts as dead, so it rises like other zombies the next time the world acts.
public partial class CursedGrave : Prop
{
  public override void DeathRattle(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    UnitInfo zombieInfo = GlobalConstants.UnitsData["zombie"];
    Unit zombie = GD.Load<PackedScene>(zombieInfo.ScenePath).Instantiate<Unit>();
    zombie.Initialize(zombieInfo, Side, OccupiedMainCell);
    deadUnits.Add(zombie);
    SpawnFloatingText("A zombie stirs", GamePalette.Section(3));
    Sfx.Play(Sound.Rise, -6);
  }
}
