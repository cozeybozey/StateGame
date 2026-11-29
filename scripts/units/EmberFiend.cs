using Godot;
using System;
using System.Collections.Generic;

// Hits the closest enemy it can see and sets the cell it hit on fire
public partial class EmberFiend : Unit
{
  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    base.Act(targets, unitsGrid, terrainGrid, propsGrid, units, deadUnits);

    PropInfo fireInfo = GlobalConstants.PropsData["fire"];
    foreach (Vector2I target in targets)
    {
      if (!GlobalFunctions.CanSpawnProp(fireInfo, target, unitsGrid, terrainGrid, propsGrid))
        continue;
      Prop fire = GD.Load<PackedScene>(fireInfo.ScenePath).Instantiate<Prop>();
      fire.Initialize(fireInfo, target);
      GetTree().CurrentScene.GetNode("Props").AddChild(fire);
    }
  }
}
