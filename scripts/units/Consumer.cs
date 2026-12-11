using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Consumer : Unit
{
  private bool _shouldConsume = true;  // Start with a consume turn
  private int _consumedCount = 0; // number of units consumed

  public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    List<Vector2I> result = new();

    if (_shouldConsume)
    {
      // Only an ally that is already badly hurt, at half health or less, is worth consuming
      Tuple<Unit, Vector2I>? closestAlly = GetClosestUnit(units, u => u.Side == Side && u != this && u.Health * 2 <= u.MaxHealth);

      if (closestAlly != null)
      {
        result.Add(closestAlly.Item1.OccupiedMainCell);
      }
      else
      {
        // No valid ally to consume — fallback to attacking frontmost enemies this turn
        int numTargets = 1 + _consumedCount;
        List<Vector2I> enemies = FindFrontmostEnemies(unitsGrid, numTargets);
        result.AddRange(enemies);
      }
    }
    else
    {
      // Attack turn: target frontmost enemies. Number of targets = 1 + consumedCount
      int numTargets = 1 + _consumedCount;
      List<Vector2I> enemies = FindFrontmostEnemies(unitsGrid, numTargets);
      result.AddRange(enemies);
    }

    return result;
  }

  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    // If no targets, ensure we will attempt to consume next turn
    if (targets == null || targets.Count == 0)
    {
      _shouldConsume = true;
      return;
    }

    // With no ally to consume the targets are enemies, which it attacks instead
    bool attack = !_shouldConsume || targets.All(t => !GlobalFunctions.IsCellInsideGrid(t) || unitsGrid[t.X, t.Y]?.Side != Side);
    if (!attack)
    {
      // Consume attempt: only consume on consume-turn. If consumption succeeds, switch to attack next turn (false).
      Vector2I alliedTarget = targets[0];
      bool consumed = false;

      if (GlobalFunctions.IsCellInsideGrid(alliedTarget))
      {
        Unit ally = unitsGrid[alliedTarget.X, alliedTarget.Y];
        if (ally != null && ally.Side == Side && ally != this)
        {
          // Absorb ally's stats
          ChangeMaxHealth(4);
          ChangeDamage(4);

          // Remove the consumed unit
          ally.SpawnFloatingText("Consumed", Colors.Red);
          ally.Die();

          // An ally that splits on death leaves a piece on the cell this unit moves to, which is swallowed along with it
          Vector2I destination = ally.OccupiedMainCell;
          Unit leftover = unitsGrid[destination.X, destination.Y];
          if (leftover != null && leftover != this)
            leftover.Die();

          // Move to the ally's main cell (during play)
          MoveToCell(destination, true);

          consumed = true;
          _consumedCount++;
        }
      }

      // If we consumed a unit, next turn should be an attack turn. If we failed to consume, stay/return to consume behaviour.
      _shouldConsume = !consumed;
    }
    else
    {
      // Attack: deal damage to enemy targets only
      for (int i = 0; i < targets.Count; i++)
      {
        Vector2I t = targets[i];
        if (GlobalFunctions.IsCellInsideGrid(t))
        {
          Unit targetUnit = unitsGrid[t.X, t.Y];
          if (targetUnit != null && targetUnit.Side != Side)
          {
            targetUnit.ChangeHealth(-Damage, this);
          }
        }
      }

      // After attacking, next turn we attempt to consume
      _shouldConsume = true;
    }
  }

  private List<Vector2I> FindFrontmostEnemies(Unit[,] unitsGrid, int maxTargets)
  {
    List<Vector2I> foundPositions = new List<Vector2I>();
    List<Unit> foundUnits = new List<Unit>();
    if (maxTargets <= 0)
      return foundPositions;

    if (Side)
    {
      for (int y = GlobalConstants.GridSize.Y - 1; y >= 0; y--)
      {
        for (int x = 0; x < GlobalConstants.GridSize.X; x++)
        {
          Unit unit = unitsGrid[x, y];
          if (unitsGrid[x, y] != null && unitsGrid[x, y].Side != Side)
          {
            Vector2I pos = new Vector2I(x, y);
            if (!foundUnits.Contains(unit))
            {
              foundPositions.Add(pos);
              foundUnits.Add(unit);
            }
            if (foundUnits.Count >= maxTargets)
              return foundPositions;
          }
        }
      }
    }
    else
    {
      for (int y = 0; y < GlobalConstants.GridSize.Y; y++)
      {
        for (int x = 0; x < GlobalConstants.GridSize.X; x++)
        {
          if (unitsGrid[x, y] != null && unitsGrid[x, y].Side != Side)
          {
            Unit unit = unitsGrid[x, y];
            Vector2I pos = new Vector2I(x, y);
            if (!foundUnits.Contains(unit))
            {
              foundPositions.Add(pos);
              foundUnits.Add(unit);
            }
            if (foundUnits.Count >= maxTargets)
              return foundPositions;
          }
        }
      }
    }

    return foundPositions;
  }
}
