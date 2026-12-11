using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public record EffectInfo(string Id, string Name, string Description, bool Curse);

// What events leave behind: effects that last a number of won fights, curses that last until they are removed,
// and units that are hired for a number of won fights.
public static class Effects
{
  public class Active
  {
    public string Id = "";
    // Won fights left; a curse has none and stays until removed
    public int FightsLeft = 0;
  }

  public class Hired
  {
    public UnitInfo Unit = null!;
    public int FightsLeft = 0;
  }

  public static readonly EffectInfo[] All =
  [
    new("fire_half", "Embers", "Fights start with fire on 3 cells of your half.", false),
    new("totems", "Carved totem", "Fights start with a Totem of Earth on your half.", false),
    new("flooded", "Flooded", "Fights start with water on 4 cells of your front row.", false),
    new("blessed", "Blessed", "Your units start fights with +2 max health.", false),
    new("tired", "Tired", "Your units start fights with -2 max health.", false),
    new("overclocked", "Overclocked", "Your machinery units start fights with half their action bar filled.", false),
    new("haunted", "Haunted", "Fights start with 3 gravestones in the way on your half.", true),
    new("weakened", "Weakened", "Your units start fights with 1 less power.", true),
  ];

  public static readonly List<Active> Current = new();
  public static readonly List<Hired> HiredUnits = new();

  public static EffectInfo Get(string id) => All.First(e => e.Id == id);
  public static Texture2D? Icon(string id) => ResourceLoader.Exists($"res://sprites/icons/effect_{id}.png") ? GD.Load<Texture2D>($"res://sprites/icons/effect_{id}.png") : null;
  public static bool Has(string id) => Current.Any(e => e.Id == id);
  public static bool HasCurse => Current.Any(e => Get(e.Id).Curse);

  // A second time the same effect adds its fights
  public static void Add(string id, int fights = 0)
  {
    Active? existing = Current.FirstOrDefault(e => e.Id == id);
    if (existing != null)
      existing.FightsLeft += fights;
    else
      Current.Add(new Active { Id = id, FightsLeft = fights });
  }

  public static void RemoveCurse()
  {
    Active? curse = Current.FirstOrDefault(e => Get(e.Id).Curse);
    if (curse != null)
      Current.Remove(curse);
  }

  public static void Clear()
  {
    Current.Clear();
    HiredUnits.Clear();
  }

  // Before you place your units: effects that change the board
  public static void ApplySetup(Board board)
  {
    int front = GlobalConstants.GridSize.Y / 2;
    if (Has("flooded"))
    {
      foreach (Vector2I cell in FreeCells(board, c => c.Y == front, 4))
        board.SetTerrain(cell, GlobalConstants.TerrainsData["water"]);
    }
    if (Has("haunted"))
    {
      foreach (Vector2I cell in FreeCells(board, c => c.Y >= front, 3))
        board.SetProp(cell, GlobalConstants.PropsData["gravestone"]);
    }
  }

  // When the battle starts
  public static void ApplyBattleStart(Board board)
  {
    foreach (Unit unit in board.Units.Where(u => u.Side))
    {
      if (Has("blessed"))
        unit.ChangeMaxHealth(2);
      if (Has("tired") && unit.MaxHealth > 2)
        unit.ChangeMaxHealth(-2);
      if (Has("weakened") && unit.Damage > 1)
        unit.ChangeDamage(-1);
      if (Has("overclocked") && unit.Types.Contains("machinery"))
        unit.ActionProgress = GlobalConstants.ActionBarSize / 2;
    }

    int front = GlobalConstants.GridSize.Y / 2;
    if (Has("fire_half"))
    {
      foreach (Vector2I cell in FreeCells(board, c => c.Y >= front, 3, allowUnits: true))
        board.SetProp(cell, GlobalConstants.PropsData["fire"]);
    }
    if (Has("totems"))
    {
      foreach (Vector2I cell in FreeCells(board, c => c.Y >= front, 1))
        board.SetProp(cell, GlobalConstants.PropsData["totem_of_earth"]);
    }
  }

  private static List<Vector2I> FreeCells(Board board, Func<Vector2I, bool> where, int count, bool allowUnits = false)
  {
    return Board.Cells
      .Where(c => where(c) && board.PropsGrid[c.X, c.Y] == null && !board.TerrainGrid[c.X, c.Y].Blocking && (allowUnits || board.UnitsGrid[c.X, c.Y] == null))
      .OrderBy(_ => GD.Randi())
      .Take(count)
      .ToList();
  }

  // A fight was won: effects and hired units count down. Returns the hired units whose time is up.
  public static List<UnitInfo> FightWon()
  {
    foreach (Active effect in Current.Where(e => !Get(e.Id).Curse))
      effect.FightsLeft--;
    Current.RemoveAll(e => !Get(e.Id).Curse && e.FightsLeft <= 0);

    foreach (Hired hired in HiredUnits)
      hired.FightsLeft--;
    List<UnitInfo> leaving = HiredUnits.Where(h => h.FightsLeft <= 0).Select(h => h.Unit).ToList();
    HiredUnits.RemoveAll(h => h.FightsLeft <= 0);
    return leaving;
  }

  public static Godot.Collections.Dictionary Save()
  {
    Godot.Collections.Array effects = new();
    foreach (Active effect in Current)
      effects.Add(new Godot.Collections.Dictionary { { "id", effect.Id }, { "fights", effect.FightsLeft } });
    Godot.Collections.Array hired = new();
    foreach (Hired unit in HiredUnits)
      hired.Add(new Godot.Collections.Dictionary { { "id", unit.Unit.Id }, { "fights", unit.FightsLeft } });
    return new Godot.Collections.Dictionary { { "effects", effects }, { "hired", hired } };
  }

  public static void Load(Godot.Collections.Dictionary data)
  {
    Clear();
    foreach (Godot.Collections.Dictionary effect in data["effects"].AsGodotArray())
    {
      if (All.Any(e => e.Id == effect["id"].AsString()))
        Current.Add(new Active { Id = effect["id"].AsString(), FightsLeft = effect["fights"].AsInt32() });
    }
    foreach (Godot.Collections.Dictionary unit in data["hired"].AsGodotArray())
    {
      if (GlobalConstants.FindUnit(unit["id"].AsString()) is UnitInfo hired)
        HiredUnits.Add(new Hired { Unit = hired, FightsLeft = unit["fights"].AsInt32() });
    }
  }
}
