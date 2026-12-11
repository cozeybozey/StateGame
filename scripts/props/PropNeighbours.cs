using Godot;
using System.Collections.Generic;

// Finding what stands around a prop
public static class PropNeighbours
{
  // Every living unit on one of the eight cells around `at`, each counted once
  public static List<Unit> Units(Vector2I at, Unit[,] unitsGrid)
  {
    List<Unit> found = new();
    for (int dx = -1; dx <= 1; dx++)
    {
      for (int dy = -1; dy <= 1; dy++)
      {
        Vector2I cell = at + new Vector2I(dx, dy);
        if (cell == at || !GlobalFunctions.IsCellInsideGrid(cell))
          continue;
        Unit unit = unitsGrid[cell.X, cell.Y];
        if (unit != null && GodotObject.IsInstanceValid(unit) && !found.Contains(unit))
          found.Add(unit);
      }
    }
    return found;
  }
}
