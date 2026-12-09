using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Amount is the number in the relic's effect, such as the damage it gives. Relics that only switch something on have 0.
public record RelicInfo(string Id, string Name, string Description, int Section, int Amount);

// Lasting bonuses for the player's army. Each one rewards a way of playing instead of making everything stronger.
// Some act when a battle starts (ApplyBattleStart); the others are checked by the unit or prop they change.
public static class Relics
{
  // Relics of no particular section
  public const int AnySection = -1;

  // Read from relics.json by GameData
  public static RelicInfo[] All = [];

  public static readonly HashSet<string> Owned = new();

  // Whether the Halo saved a unit in the current battle
  private static bool _haloUsed = false;

  public static RelicInfo Get(string id) => All.First(r => r.Id == id);
  public static bool Has(string id) => Owned.Contains(id);

  // The number in the effect of a relic, or 0 when the player does not have it
  public static int Amount(string id) => Has(id) ? Get(id).Amount : 0;

  // Relics not owned yet, those of the section first
  public static List<RelicInfo> Offer(int section, int count, Random rng)
  {
    return All.Where(r => !Owned.Contains(r.Id))
      .OrderBy(r => r.Section == section ? 0 : 1)
      .ThenBy(_ => rng.Next())
      .Take(count)
      .ToList();
  }

  public static void ApplyBattleStart(Board board)
  {
    _haloUsed = false;
    List<Unit> mine = board.Units.Where(u => u.Side).ToList();
    foreach (Unit unit in mine)
    {
      TerrainInfo terrain = board.TerrainGrid[unit.OccupiedMainCell.X, unit.OccupiedMainCell.Y].StartTerrainInfo;
      bool machine = unit.Types.Contains("machinery");
      if (Has("climbing_gear") && terrain.HighGround)
        unit.ChangeDamage(Amount("climbing_gear"));
      if (Has("shroud") && terrain.Conceals)
        unit.ChangeDamage(Amount("shroud"));
      if (Has("pack_collar") && unit.Id == "wolf")
        unit.ChangeMaxHealth(Amount("pack_collar"));
      if (Has("prayer_beads") && unit.GetStartInfo().Targeting == "allies")
        unit.ChangeDamage(Amount("prayer_beads"));
      if (Has("watchtower_lens") && unit.Id == "sniper")
        unit.ChangeDamage(Amount("watchtower_lens"));
      if (Has("spare_parts") && machine)
        unit.ChangeMaxHealth(Amount("spare_parts"));
      if (Has("power_grid") && machine)
        unit.ActionProgress = GlobalConstants.ActionBarSize * Amount("power_grid") / 100;
      if (Has("shield_wall") && mine.Any(tank => tank.Id == "tank" && IsRightBehind(unit, tank)))
        unit.ChangeArmor(Amount("shield_wall"));
    }

    if (Has("seed_pouch"))
    {
      List<Vector2I> free = Board.Cells
        .Where(c => c.Y >= GlobalConstants.GridSize.Y / 2 && board.UnitsGrid[c.X, c.Y] == null && board.PropsGrid[c.X, c.Y] == null && !board.TerrainGrid[c.X, c.Y].Blocking)
        .OrderBy(_ => GD.Randi())
        .Take(Amount("seed_pouch"))
        .ToList();
      foreach (Vector2I cell in free)
        board.SetProp(cell, GlobalConstants.PropsData["bush"]);
    }
  }

  // The cell behind a unit of the player is the one below it
  private static bool IsRightBehind(Unit unit, Unit tank)
  {
    return unit != tank && tank.GetOccupiedCells().Any(c => unit.GetOccupiedCells().Contains(c + Vector2I.Down));
  }

  // Called when a unit of the player would die. Returns whether the Halo keeps it alive.
  public static bool SavedByHalo(Unit unit)
  {
    if (!unit.Side || !Has("halo") || _haloUsed)
      return false;
    _haloUsed = true;
    return true;
  }

  // A unit of the player died: with the Bone Charm, the closest other unit of the player grows stronger
  public static void OnUnitDied(Unit dead, IEnumerable<Unit> units)
  {
    if (!dead.Side || !Has("bone_charm"))
      return;
    Unit? closest = units
      .Where(u => u != dead && u.Side && GodotObject.IsInstanceValid(u))
      .OrderBy(u => u.OccupiedMainCell.DistanceSquaredTo(dead.OccupiedMainCell))
      .FirstOrDefault();
    closest?.ChangeDamage(Amount("bone_charm"));
  }
}

public record LevelRuleInfo(string Id, string Name, string Description);

// Rules a level can have, like relics for the enemy. Elites get one at random, and the level editor can add them to any level.
public static class LevelRules
{
  public static readonly LevelRuleInfo[] All =
  [
    new("fierce", "Fierce", "Enemy units start with +1 damage."),
    new("armored", "Armored", "Enemy units start with +1 armor."),
    new("tough", "Tough", "Enemy units start with +3 max health."),
    new("swift", "Swift", "Enemy units start with a quarter of their action bar filled."),
    new("blazing", "Blazing", "Fire on your half deals 2 more damage."),
    new("fortified", "Fortified", "Props on the enemy half have double health."),
  ];

  // The rules of the battle being fought
  public static readonly HashSet<string> Active = new();

  public static LevelRuleInfo Get(string id) => All.First(r => r.Id == id);
  public static bool Has(string id) => Active.Contains(id);

  public static void ApplyBattleStart(Board board, IEnumerable<string> rules)
  {
    Active.Clear();
    Active.UnionWith(rules);
    foreach (Unit unit in board.Units.Where(u => !u.Side))
    {
      if (Has("fierce"))
        unit.ChangeDamage(1);
      if (Has("armored"))
        unit.ChangeArmor(1);
      if (Has("tough"))
        unit.ChangeMaxHealth(3);
      if (Has("swift"))
        unit.ActionProgress = GlobalConstants.ActionBarSize / 4;
    }
    if (Has("fortified"))
    {
      foreach (Prop prop in board.Props.Where(p => !p.Side && p.Damagable))
        prop.ChangeMaxHealth(prop.MaxHealth);
    }
  }
}
