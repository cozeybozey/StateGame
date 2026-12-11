using System.Collections.Generic;
using System.Linq;

// What happened in the current or last fight, shown with the battle stats afterwards
public static class FightLog
{
  private const int MaxLines = 400;

  public static readonly List<string> Lines = new();
  public static bool Active { get; private set; }
  public static int Turn { get; set; }

  // Units on each side when the fight started, and how many of them and of later ones died
  public static int PlayerStart { get; private set; }
  public static int EnemyStart { get; private set; }
  public static int PlayerDeaths { get; private set; }
  public static int EnemyDeaths { get; private set; }

  public static void Begin(IEnumerable<Unit> units)
  {
    Lines.Clear();
    Turn = 0;
    PlayerDeaths = EnemyDeaths = 0;
    PlayerStart = units.Count(u => u.Side);
    EnemyStart = units.Count(u => !u.Side);
    Active = true;
  }

  public static void End() => Active = false;

  public static void Add(string text)
  {
    if (!Active || Lines.Count >= MaxLines)
      return;
    Lines.Add($"Turn {Turn}: {text}");
    if (Lines.Count == MaxLines)
      Lines.Add("The log stops here.");
  }

  // A unit's name with the side it fights for
  public static string Name(GridEntity entity)
  {
    return entity is Unit unit ? $"{unit.DisplayName} ({(unit.Side ? "yours" : "enemy")})" : entity.DisplayName;
  }

  public static void UnitDied(Unit unit, GridEntity? killer)
  {
    if (!Active)
      return;
    if (unit.Side)
      PlayerDeaths++;
    else
      EnemyDeaths++;
    Add(killer != null && killer != unit && Godot.GodotObject.IsInstanceValid(killer) ? $"{Name(unit)} was defeated by {Name(killer)}" : $"{Name(unit)} was defeated");
  }
}
