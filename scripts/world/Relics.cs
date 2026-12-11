using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// BaseAmount is the number in the relic's effect, such as the damage it gives. Relics without a number have 0.
// Text shows the amount in place of "{amount}".
public record RelicInfo(string Id, string Name, string Text, int Section, int BaseAmount, string Rarity)
{
  // The Holy Grail makes the number of every relic 1 higher
  public int Amount => BaseAmount > 0 && Relics.Has("holy_grail") ? BaseAmount + 1 : BaseAmount;
  public string Description => Text.Replace("{amount}", Amount.ToString());
  public Texture2D? Icon => ResourceLoader.Exists($"res://sprites/icons/relic_{Id}.png") ? GD.Load<Texture2D>($"res://sprites/icons/relic_{Id}.png") : null;

  // The name, with the rarity unless it is common
  public string Title => Rarity == "common" ? Name : $"{Name} ({Rarity})";
}

// Lasting bonuses for the player's army. Each one rewards a way of playing instead of making everything stronger.
// Some act when a battle starts (ApplyBattleStart); the others are checked by the unit or prop they change.
public static class Relics
{
  // Relics of no particular section
  public const int AnySection = -1;

  // Read from relics.json by GameData
  public static RelicInfo[] All = [];

  public static readonly HashSet<string> Owned = new();

  // Chance that an offered relic has this rarity, relative to the other rarities that still have relics to offer
  private static readonly (string Rarity, int Weight)[] RarityWeights = [("common", 60), ("rare", 25), ("epic", 12), ("legendary", 3)];

  // Whether the Halo saved a unit, and Grave Dirt brought one back, in the current battle
  private static bool _haloUsed = false;
  private static bool _graveDirtUsed = false;

  public static RelicInfo Get(string id) => All.First(r => r.Id == id);
  public static bool Has(string id) => Owned.Contains(id);

  // The number in the effect of a relic, or 0 when the player does not have it
  public static int Amount(string id) => Has(id) ? Get(id).Amount : 0;

  // Relics not owned yet. Each one's rarity is rolled first; within the rarity, relics of the section and of no section come first.
  public static List<RelicInfo> Offer(int section, int count, Random rng)
  {
    List<RelicInfo> left = All.Where(r => !Owned.Contains(r.Id)).ToList();
    List<RelicInfo> offer = new();
    while (offer.Count < count && left.Count > 0)
    {
      string rarity = RollRarity(left, rng);
      RelicInfo relic = left.Where(r => r.Rarity == rarity)
        .OrderBy(r => r.Section == section || r.Section == AnySection ? 0 : 1)
        .ThenBy(_ => rng.Next())
        .First();
      offer.Add(relic);
      left.Remove(relic);
    }
    return offer;
  }

  private static string RollRarity(List<RelicInfo> relics, Random rng)
  {
    List<(string Rarity, int Weight)> weights = RarityWeights.Where(w => relics.Any(r => r.Rarity == w.Rarity)).ToList();
    int roll = rng.Next(weights.Sum(w => w.Weight));
    foreach ((string rarity, int weight) in weights)
    {
      if (roll < weight)
        return rarity;
      roll -= weight;
    }
    return relics[0].Rarity;
  }

  // Before the player places units: the Elixir of Strength marks a cell where a unit can stand.
  // The cell follows from the level's id, so trying a level again does not move it.
  public static void ApplySetup(Board board, string levelId)
  {
    if (!Has("elixir_of_strength"))
      return;
    List<Vector2I> cells = Board.Cells
      .Where(c => c.Y >= GlobalConstants.GridSize.Y / 2 && !board.TerrainGrid[c.X, c.Y].Blocking && !(board.PropsGrid[c.X, c.Y]?.Blocking ?? false))
      .OrderBy(c => $"{levelId} {c}".Hash())
      .ToList();
    if (cells.Count > 0)
      board.MarkCell(cells[0], Amount("elixir_of_strength"));
  }

  public static void ApplyBattleStart(Board board)
  {
    _haloUsed = false;
    _graveDirtUsed = false;
    List<Unit> mine = board.Units.Where(u => u.Side).ToList();

    if (Has("spartan_helmet") && mine.Sum(u => u.OccupiedCells.Count) * 2 < board.MaxUnitSlots)
    {
      foreach (Unit unit in mine)
        unit.ChangeSpeed(unit.Speed);
    }
    if (Has("flanking_bow"))
    {
      // The frontmost one when several are as far to the right
      Unit? rightmost = mine.OrderByDescending(u => u.GetOccupiedCells().Max(c => c.X)).ThenBy(u => u.GetOccupiedCells().Min(c => c.Y)).FirstOrDefault();
      rightmost?.ChangeDamage(Amount("flanking_bow"));
    }
    if (Has("elixir_of_strength") && board.MarkedCell is Vector2I marked && board.UnitsGrid[marked.X, marked.Y] is Unit strengthened && strengthened.Side)
    {
      strengthened.ChangeDamage(Amount("elixir_of_strength"));
      strengthened.ChangeSpeed(Amount("elixir_of_strength"));
      strengthened.ChangeMaxHealth(Amount("elixir_of_strength"));
    }
    board.ClearMark();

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

  // A unit died in battle, and its cells are free again
  public static void OnUnitDied(Unit dead, Board board)
  {
    if (!dead.Side)
      return;

    if (Has("bone_charm"))
    {
      Unit? closest = board.Units
        .Where(u => u.Side && GodotObject.IsInstanceValid(u))
        .OrderBy(u => u.OccupiedMainCell.DistanceSquaredTo(dead.OccupiedMainCell))
        .FirstOrDefault();
      closest?.ChangeDamage(Amount("bone_charm"));
    }

    // Before the Witch's Plague, whose damage can set off more deaths and end the battle
    if (Has("grave_dirt") && !_graveDirtUsed && dead.Id != "zombie")
    {
      _graveDirtUsed = true;
      dead.Summon(GlobalConstants.UnitsData["zombie"], true, dead.OccupiedMainCell, "Back as a zombie");
    }

    if (Has("witchs_plague"))
    {
      List<Unit> enemies = board.Units.Where(u => !u.Side && u.Health > 0).ToList();
      if (enemies.Count > 0)
        enemies[GD.RandRange(0, enemies.Count - 1)].ChangeHealth(-Amount("witchs_plague"), dead);
    }
  }

  // With the Overclocker, every buff also makes the player's machinery units faster
  public static int SpeedFromBuff(Unit unit)
  {
    return unit.Side && unit.Types.Contains("machinery") ? Amount("overclocker") : 0;
  }

  // Damage that a unit standing in fire takes. Relics and level rules make fire on one half of the board hotter,
  // and the Ember Heart halves what the player's units take, rounded up.
  public static int FireDamage(Prop fire, Unit unit)
  {
    int extra = fire.Side ? (LevelRules.Has("blazing") ? 2 : 0) : Amount("hellfire_brand");
    int damage = fire.Damage + extra;
    return unit.Side && Has("ember_heart") ? (damage + 1) / 2 : damage;
  }

  // The world acted: the Bloody Mary adds a pool of blood on the player's half
  public static void OnWorldActed(Board board)
  {
    if (!Has("bloody_mary"))
      return;
    PropInfo blood = GlobalConstants.PropsData["pool_of_blood"];
    List<Vector2I> cells = Board.Cells
      .Where(c => c.Y >= GlobalConstants.GridSize.Y / 2 && !board.TerrainGrid[c.X, c.Y].Blocking
        && GlobalFunctions.CanSpawnProp(blood, c, board.UnitsGrid, board.TerrainGrid, board.PropsGrid))
      .ToList();
    if (cells.Count > 0)
      board.SpawnProp(blood, cells[GD.RandRange(0, cells.Count - 1)], placed: false).SpawnFloatingText("Created", Colors.Green);
  }
}

public record LevelRuleInfo(string Id, string Name, string Description);

// Rules a level can have, like relics for the enemy. Elites get one at random, and the level editor can add them to any level.
public static class LevelRules
{
  public static readonly LevelRuleInfo[] All =
  [
    new("fierce", "Fierce", "Enemy units start with +1 power."),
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
      foreach (Prop prop in board.Props.Where(p => !p.Side && p.Damageable))
        prop.ChangeMaxHealth(prop.MaxHealth);
    }
  }
}
