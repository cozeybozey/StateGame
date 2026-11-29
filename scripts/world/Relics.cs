using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public record RelicInfo(string Id, string Name, string Description, int Section);

// Lasting bonuses for the player's army. Each one rewards a way of playing instead of making everything stronger.
// Some act when a battle starts (ApplyBattleStart); the others are checked by the unit or prop they change.
public static class Relics
{
  // Relics of no particular section
  public const int AnySection = -1;

  public static readonly RelicInfo[] All =
  [
    new("climbing_gear", "Climbing Gear", "Your units that start on high ground get +1 damage.", 0),
    new("seed_pouch", "Seed Pouch", "Every fight starts with 2 bushes on free cells of your half.", 0),
    new("pack_collar", "Pack Collar", "Your wolves get +2 max health.", 0),
    new("ember_heart", "Ember Heart", "Fire on your half does not hurt your units.", 0),
    new("halo", "Halo", "The first of your units to die in a fight stays alive with 1 health.", 1),
    new("prayer_beads", "Prayer Beads", "Your healers and supporters start with +1 damage, so they heal and give more.", 1),
    new("shield_wall", "Shield Wall", "Your units right behind a tank get +1 armor.", 1),
    new("watchtower_lens", "Watchtower Lens", "Your snipers get +2 damage.", 1),
    new("spare_parts", "Spare Parts", "Your machinery units get +3 max health.", 2),
    new("blast_padding", "Blast Padding", "Barrels on your half do not hurt your units.", 2),
    new("power_grid", "Power Grid", "Your machinery units start with a quarter of their action bar filled.", 2),
    new("grave_dirt", "Grave Dirt", "Your zombies come back with +2 damage.", 3),
    new("shroud", "Shroud", "Your units that start in fog get +1 damage.", 3),
    new("bone_charm", "Bone Charm", "When one of your units dies, your closest unit gains +1 damage.", 3),
    new("blood_chalice", "Blood Chalice", "Pools of blood heal all your units, not only demons.", 4),
    new("hellfire_brand", "Hellfire Brand", "Fire on the enemy half deals 2 more damage.", 4),
    new("iron_will", "Iron Will", "Betrayers cannot switch your units.", 4),
    new("war_drum", "War Drum", "Your war banners give +2 damage instead of +1.", AnySection),
  ];

  public static readonly HashSet<string> Owned = new();

  // Whether the Halo saved a unit in the current battle
  private static bool _haloUsed = false;

  public static RelicInfo Get(string id) => All.First(r => r.Id == id);
  public static bool Has(string id) => Owned.Contains(id);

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
        unit.ChangeDamage(1);
      if (Has("shroud") && terrain.Conceals)
        unit.ChangeDamage(1);
      if (Has("pack_collar") && unit.Id == "wolf")
        unit.ChangeMaxHealth(2);
      if (Has("prayer_beads") && unit.GetStartInfo().Targeting == "allies")
        unit.ChangeDamage(1);
      if (Has("watchtower_lens") && unit.Id == "sniper")
        unit.ChangeDamage(2);
      if (Has("spare_parts") && machine)
        unit.ChangeMaxHealth(3);
      if (Has("power_grid") && machine)
        unit.ActionProgress = GlobalConstants.ActionBarSize / 4;
      if (Has("shield_wall") && mine.Any(tank => tank.Id == "tank" && IsRightBehind(unit, tank)))
        unit.ChangeArmor(1);
    }

    if (Has("seed_pouch"))
    {
      List<Vector2I> free = Board.Cells
        .Where(c => c.Y >= GlobalConstants.GridSize.Y / 2 && board.UnitsGrid[c.X, c.Y] == null && board.PropsGrid[c.X, c.Y] == null && !board.TerrainGrid[c.X, c.Y].Blocking)
        .OrderBy(_ => GD.Randi())
        .Take(2)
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
    closest?.ChangeDamage(1);
  }
}

// A rule can take units of one kind off the enemy half before you place yours. Quest rules only come from questlines.
public record LevelRuleInfo(string Id, string Name, string Description, string Removes = "", bool Quest = false);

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
    new("no_shamans", "No shamans", "The shamans have left.", Removes: "shaman", Quest: true),
    new("no_archangel", "No Archangel", "The Archangel no longer fights here.", Removes: "archangel", Quest: true),
    new("no_sergeants", "No sergeants", "The sergeants are gone.", Removes: "sergeant", Quest: true),
    new("rest_in_peace", "Rest in peace", "Enemy zombies do not come back.", Quest: true),
    new("no_succubi", "No succubi", "The succubi have left.", Removes: "succubus", Quest: true),
  ];

  // The rules of the battle being fought
  public static readonly HashSet<string> Active = new();

  public static LevelRuleInfo Get(string id) => All.First(r => r.Id == id);
  public static bool Has(string id) => Active.Contains(id);

  // Rules that elites can get at random
  public static IEnumerable<LevelRuleInfo> Random => All.Where(r => !r.Quest);

  // Before you place your units: rules that take enemy units away
  public static void ApplySetup(Board board, IEnumerable<string> rules)
  {
    HashSet<string> removed = All.Where(r => rules.Contains(r.Id) && r.Removes != "").Select(r => r.Removes).ToHashSet();
    foreach (Unit unit in board.Units.Where(u => !u.Side && removed.Contains(u.Id)).ToList())
      unit.Remove();
  }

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
