using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The home base in the middle of the map. It runs on a clock of completed places: every place you finish,
// a replayed fight too, moves it one step. The Market restocks and scouted units arrive on that clock.
public class Hub
{
  public const int RestockEvery = 3;
  public const int ScoutTime = 3;
  private const int MarketSize = 4;
  private const int ScoutOffers = 3;

  public int Clock = 0;
  public List<UnitInfo> Market = new();
  public int RestockAt = 0;
  public List<UnitInfo> ScoutOffer = new();
  public UnitInfo? Scouting = null;
  public int ScoutReadyAt = 0;
  // Where each building stands in the hub area, by its top-left cell
  public Dictionary<string, Vector2I> Buildings = new(HubArea.DefaultCells);

  private readonly Random _rng = new();

  public static int Price(UnitInfo unit) => 30 + 20 * unit.Stage;
  public static int SellPrice(UnitInfo unit) => Price(unit) / 2;

  public bool ScoutReady => Scouting != null && Clock >= ScoutReadyAt;

  // One more place is finished
  public void Advance(WorldMap map)
  {
    Clock++;
    if (Clock >= RestockAt)
      Restock(map);
  }

  // Basic units: from the sections you have reached, no stronger than the tiers that are open allow
  public void Restock(WorldMap map)
  {
    Market = Pool(map, StrongestStage(map)).OrderBy(_ => _rng.Next()).Take(MarketSize).ToList();
    RestockAt = Clock + RestockEvery;
  }

  // The Scout also offers units one stage stronger than the Market
  public void RefreshScoutOffer(WorldMap map)
  {
    ScoutOffer = Pool(map, StrongestStage(map) + 1).OrderByDescending(u => u.Stage).ThenBy(_ => _rng.Next()).Take(ScoutOffers).ToList();
  }

  public void StartScouting(UnitInfo unit)
  {
    Scouting = unit;
    ScoutReadyAt = Clock + ScoutTime;
    ScoutOffer.Clear();
  }

  public void FinishScouting(WorldMap map)
  {
    Scouting = null;
    RefreshScoutOffer(map);
  }

  private static int StrongestStage(WorldMap map)
  {
    int openTiers = Enumerable.Range(0, WorldGenerator.NumTiers).Count(map.IsTierOpen);
    return openTiers;
  }

  private static List<UnitInfo> Pool(WorldMap map, int maxStage)
  {
    HashSet<int> reached = map.Levels.Values
      .Where(l => l.Unlocked && l.Kind != LevelKind.Hub)
      .Select(l => l.LevelSection)
      .ToHashSet();
    // Before any section is open, the hub sells from all of them
    List<UnitInfo> pool = new LevelStore().Levels
      .Where(l => reached.Count == 0 ? l.Section >= 0 : reached.Contains(l.Section))
      .SelectMany(l => l.Units.Cast<UnitInfo>())
      .Where(u => u != null && u.Stage <= maxStage)
      .DistinctBy(u => u.Id)
      .ToList();
    return pool.Count > 0 ? pool : [GlobalConstants.UnitsData["archer"]];
  }

  public Godot.Collections.Dictionary Save()
  {
    return new Godot.Collections.Dictionary
    {
      { "clock", Clock },
      { "market", Ids(Market) },
      { "restockAt", RestockAt },
      { "scoutOffer", Ids(ScoutOffer) },
      { "scouting", Scouting?.Id ?? "" },
      { "scoutReadyAt", ScoutReadyAt },
      { "buildings", SaveBuildings() },
    };
  }

  public static Hub Load(Godot.Collections.Dictionary data)
  {
    string scouting = data["scouting"].AsString();
    return new Hub
    {
      Clock = data["clock"].AsInt32(),
      Market = Units(data["market"].AsGodotArray()),
      RestockAt = data["restockAt"].AsInt32(),
      ScoutOffer = Units(data["scoutOffer"].AsGodotArray()),
      Scouting = scouting != "" ? GlobalConstants.FindUnit(scouting) : null,
      ScoutReadyAt = data["scoutReadyAt"].AsInt32(),
      Buildings = data.ContainsKey("buildings") ? LoadBuildings(data["buildings"].AsGodotDictionary()) : new(HubArea.DefaultCells),
    };
  }

  private Godot.Collections.Dictionary SaveBuildings()
  {
    Godot.Collections.Dictionary cells = new();
    foreach ((string id, Vector2I cell) in Buildings)
      cells[id] = new Godot.Collections.Array { cell.X, cell.Y };
    return cells;
  }

  private static Dictionary<string, Vector2I> LoadBuildings(Godot.Collections.Dictionary data)
  {
    Dictionary<string, Vector2I> cells = new();
    foreach (KeyValuePair<Variant, Variant> entry in data)
    {
      Godot.Collections.Array cell = entry.Value.AsGodotArray();
      cells[entry.Key.AsString()] = new Vector2I(cell[0].AsInt32(), cell[1].AsInt32());
    }
    return cells;
  }

  private static Godot.Collections.Array Ids(List<UnitInfo> units)
  {
    Godot.Collections.Array ids = new();
    foreach (UnitInfo unit in units)
      ids.Add(unit.Id);
    return ids;
  }

  private static List<UnitInfo> Units(Godot.Collections.Array ids)
  {
    return ids.Select(id => GlobalConstants.FindUnit(id.AsString())).OfType<UnitInfo>().ToList();
  }
}
