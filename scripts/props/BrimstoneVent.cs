using Godot;
using System.Collections.Generic;
using System.Linq;

// Every turn of the world, sets fire to a random cell next to it that can burn
public partial class BrimstoneVent : Prop
{
  public override bool ActsWithWorld => true;

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    PropInfo fireInfo = GlobalConstants.PropsData["fire"];
    Vector2I at = OccupiedMainCell;
    List<Vector2I> cells = new();
    for (int dx = -1; dx <= 1; dx++)
    {
      for (int dy = -1; dy <= 1; dy++)
      {
        Vector2I cell = at + new Vector2I(dx, dy);
        if (cell != at && GlobalFunctions.CanSpawnProp(fireInfo, cell, unitsGrid, terrainGrid, propsGrid))
          cells.Add(cell);
      }
    }
    if (cells.Count == 0)
      return;

    Vector2I target = cells.OrderBy(_ => GD.Randi()).First();
    Prop fire = GD.Load<PackedScene>(fireInfo.ScenePath).Instantiate<Prop>();
    fire.Initialize(fireInfo, target);
    Sfx.Play(Sound.Fire, -10);
    GetTree().CurrentScene.GetNode("Props").AddChild(fire);
  }
}
