using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Creates the world: a hub in the middle, and five sections around it. Each section has four tiers and a boss.
// A tier is a small map of rows of places that branch and meet again at its gatekeeper.
public class WorldGenerator
{
  public const int NumSections = 5;
  public const int NumTiers = 4;
  public const int RowsPerTier = 3;
  // The hub, every tier's rows and gatekeeper, and the boss, as rings around the hub
  public const int NumLayers = 1 + NumTiers * (RowsPerTier + 1) + 1;
  public static readonly string[] SectionNames = ["Earth", "Heaven", "Future", "Graveyard", "Hell"];

  // Designed levels name their place with a design layer: 2t + 1 for a fight of tier t, 2t + 2 for its gatekeeper
  public const int DesignLayers = NumTiers * 2;
  // Fights a section offers in a tier, which designed levels of the section fill first
  public static int FightsInTier(int tier) => tier == 0 ? 3 : 4;

  private const int CoinsPerWin = 20;
  private const int CoinsPerTier = 5;
  private const int TournamentCoinsFactor = 3;
  private const int UnitsOffered = 3;

  // Name and levels.json id of each section's boss
  private static readonly (string Name, string LevelId)[] Bosses =
    [("Earth Mother", "earth_mother"), ("Michael", "michael"), ("Nuke", "nuke"), ("Blob", "blob"), ("Lucifer", "lucifer")];

  private readonly Random _rng;
  private readonly LevelGenerator _levelGenerator;
  private readonly LevelStore _levelStore = new();
  // Events already used per section, so a section's events differ while there are enough
  private readonly Dictionary<int, HashSet<string>> _usedEvents = new();

  public WorldGenerator(Random rng)
  {
    _rng = rng;
    _levelGenerator = new LevelGenerator(rng);
  }

  public static bool IsBossLevel(string levelId)
  {
    return Bosses.Any(boss => boss.LevelId == levelId);
  }

  public static int? GetBossSection(string levelId)
  {
    int index = Array.FindIndex(Bosses, boss => boss.LevelId == levelId);
    return index >= 0 ? index : null;
  }

  public static bool IsGatekeeper(LevelInfo level)
  {
    return level.Kind == LevelKind.Gatekeeper;
  }

  public static bool IsGateDesignLayer(int designLayer)
  {
    return designLayer % 2 == 0;
  }

  public static int GetDesignTier(int designLayer)
  {
    return (designLayer - 1) / 2;
  }

  public static string DescribeDesignLayer(int designLayer)
  {
    return $"Tier {GetDesignTier(designLayer) + 1} {(IsGateDesignLayer(designLayer) ? "gatekeeper" : "fight")}";
  }

  // The ring of a tier's first row and of its gatekeeper
  public static int FirstLayer(int tier) => 1 + tier * (RowsPerTier + 1);
  public static int GateLayer(int tier) => FirstLayer(tier) + RowsPerTier;

  // What each row of a tier holds, from the hub outwards. A tier opens with fights, so the recruit camps
  // cannot all be visited right away, and every path through a tier passes at least two fights.
  // The middle row also has an event, and from tier 2 on an elite and sometimes treasure instead of the shop.
  private List<string>[] TierRows(int tier) => tier == 0
    ? [[LevelKind.Fight, LevelKind.Fight], [LevelKind.Recruit, LevelKind.Shop, LevelKind.Event], [LevelKind.Fight]]
    : [[LevelKind.Fight, LevelKind.Fight], [LevelKind.Recruit, _rng.NextDouble() < TreasureChance ? LevelKind.Treasure : LevelKind.Shop, LevelKind.Elite, LevelKind.Event], [LevelKind.Fight, LevelKind.Fight]];

  private const double TreasureChance = 0.3;
  // Part of an elite's units that are upgraded, on top of its tier's share
  private const double EliteUpgrades = 0.4;
  // Part of the units upgraded in each tier's fights and gatekeepers, so the late tiers lead up to the bosses
  public static readonly double[] FightUpgrades = [0, 0, 0.2, 0.35];
  public static readonly double[] GateUpgrades = [0, 0, 0.35, 0.5];

  // A copy of the board with about `share` of its units upgraded
  public static LevelBoard Strengthen(LevelBoard board, double share, Random rng)
  {
    if (share <= 0)
      return board;
    UnitInfo[,] units = (UnitInfo[,])board.Units.Clone();
    foreach (Vector2I cell in Board.Cells)
    {
      if (units[cell.X, cell.Y] != null && rng.NextDouble() < share)
        units[cell.X, cell.Y] = units[cell.X, cell.Y].Upgrade();
    }
    return board with { Units = units };
  }

  private static double TierShare(double[] shares, int tier) => shares[Math.Clamp(tier, 0, shares.Length - 1)];

  // A level outside the world, to try out a design
  public static LevelInfo CreateTestLevel(DesignedLevel level, int section)
  {
    LevelBoard board = new LevelGenerator(new Random()).CreateDesignedLevel(level, section);
    return new LevelInfo("Test", level.Name, completed: false, unlocked: true, layer: 0, layerIndex: 0, boss: false, gauntlet: false,
      rewards: [], coinsReward: 0, section, nextNodes: [], [board.Terrain], [board.Props], [board.Units]) { Rules = level.Rules.ToList() };
  }

  // Fills `levels` by id, and `nodesPerLayer` with the number of places per [layer, section]
  public void Generate(Godot.Collections.Dictionary<string, LevelInfo> levels, int[,] nodesPerLayer)
  {
    LevelInfo hub = MakePlace("Start", "Hub", LevelKind.Hub, 0, 0, 0, 0, [], [], 0);
    hub.Unlocked = true;
    hub.Completed = true;
    levels[hub.Id] = hub;
    for (int section = 0; section < NumSections; section++)
      nodesPerLayer[0, section] = 1;

    // The rows of each section's tiers, kept to add the bridges between sections afterwards
    List<LevelInfo>[,][] tiers = new List<LevelInfo>[NumSections, NumTiers][];
    for (int q = 0; q < NumSections; q++)
    {
      List<LevelInfo> previous = [hub];
      for (int tier = 0; tier < NumTiers; tier++)
      {
        tiers[q, tier] = CreateTier(levels, nodesPerLayer, q, tier, previous);
        LevelInfo gate = CreateGatekeeper(q, tier);
        levels[gate.Id] = gate;
        nodesPerLayer[gate.Layer, q] = 1;
        foreach (LevelInfo place in tiers[q, tier][^1])
          place.NextNodes.Add(gate.Id);
        previous = [gate];
      }

      LevelInfo boss = CreateBoss(q);
      boss.QuestStep = Array.FindIndex(Quests.Line(q).Steps, s => s.Kind == QuestKind.Boss);
      levels[boss.Id] = boss;
      nodesPerLayer[boss.Layer, q] = 1;
      previous[0].NextNodes.Add(boss.Id);
    }

    // Each fight quest of a section's questline is marked on a fight of its tier, the boss quest on the boss, and
    // every tier has a challenge on another fight
    for (int q = 0; q < NumSections; q++)
    {
      for (int tier = 0; tier < NumTiers; tier++)
      {
        List<LevelInfo> fights = tiers[q, tier].SelectMany(row => row).Where(p => p.Kind == LevelKind.Fight).OrderBy(_ => _rng.Next()).ToList();
        fights[0].QuestStep = Quests.Index(Quests.Line(q), QuestKind.Fight, tier);
        if (fights.Count > 1)
          fights[1].Challenge = _rng.Next(2) == 0 ? Quests.Flawless : Quests.FewSlots;
      }
    }

    // One bridge per tier after the first: from a middle row into the next section's last row, across their border
    for (int tier = 1; tier < NumTiers; tier++)
    {
      int q = _rng.Next(NumSections);
      List<LevelInfo> from = tiers[q, tier][1], to = tiers[(q + 1) % NumSections, tier][2];
      from[^1].NextNodes.Add(to[0].Id);
    }
  }

  private List<LevelInfo>[] CreateTier(Godot.Collections.Dictionary<string, LevelInfo> levels, int[,] nodesPerLayer, int section, int tier, List<LevelInfo> previous)
  {
    Queue<DesignedLevel> fights = new(PickFights(section, tier));
    List<UnitInfo> pool = UnitPool(section, tier);
    List<LevelInfo>[] rows = TierRows(tier).Select(kinds => kinds.OrderBy(_ => _rng.Next()).ToList()).Select((kinds, row) =>
    {
      int layer = FirstLayer(tier) + row;
      nodesPerLayer[layer, section] = kinds.Count;
      return kinds.Select((kind, index) =>
      {
        string id = $"Q{section}_T{tier}_R{row}_N{index}";
        LevelInfo place = kind switch
        {
          LevelKind.Fight => CreateFight(id, fights.Dequeue(), section, tier, layer, index),
          LevelKind.Recruit => MakePlace(id, "Recruit camp", kind, section, tier, layer, index, PickUnits(pool), [], 0),
          LevelKind.Elite => CreateElite(id, section, tier, layer, index),
          LevelKind.Treasure => MakePlace(id, "Treasure", kind, section, tier, layer, index, [], [], 0),
          LevelKind.Event => CreateEvent(id, section, tier, layer, index),
          _ => MakePlace(id, "Shop", kind, section, tier, layer, index, PickUnits(pool), [], 0),
        };
        levels[id] = place;
        return place;
      }).ToList();
    }).ToArray();

    // The previous tier's gatekeeper opens every place of the first row. After the hub they open when you
    // first talk to the section's character (see WorldMap.OpenSection).
    foreach (LevelInfo before in previous)
      before.NextNodes.AddRange(rows[0].Select(place => place.Id));
    for (int row = 1; row < rows.Length; row++)
      ConnectRows(rows[row - 1], rows[row]);
    return rows;
  }

  // The section's own designed fights of the tier first, then fights of other sections of the same tier
  private List<DesignedLevel> PickFights(int section, int tier)
  {
    int designLayer = 2 * tier + 1;
    List<DesignedLevel> all = _levelStore.Levels.Where(l => l.Layer == designLayer && l.Round == 0 && l.Section >= 0).ToList();
    return all.Where(l => l.Section == section).OrderBy(_ => _rng.Next())
      .Concat(all.Where(l => l.Section != section).OrderBy(_ => _rng.Next()))
      .Take(FightsInTier(tier))
      .ToList();
  }

  // Units that the section's levels up to this tier fight with: what its recruit camps and shops offer
  private List<UnitInfo> UnitPool(int section, int tier)
  {
    return _levelStore.Levels
      .Where(l => l.Section == section && l.Layer <= 2 * tier + 2)
      .SelectMany(l => l.Units.Cast<UnitInfo>())
      .Where(u => u != null)
      .DistinctBy(u => u.Id)
      .ToList();
  }

  private List<UnitInfo> PickUnits(List<UnitInfo> pool)
  {
    return pool.OrderBy(_ => _rng.Next()).Take(UnitsOffered).ToList();
  }

  private LevelInfo CreateFight(string id, DesignedLevel designed, int section, int tier, int layer, int index)
  {
    LevelBoard board = Strengthen(_levelGenerator.CreateDesignedLevel(designed, designed.Section), TierShare(FightUpgrades, tier), _rng);
    LevelInfo fight = MakePlace(id, designed.Name, LevelKind.Fight, section, tier, layer, index, [], [board], CoinsPerWin + tier * CoinsPerTier);
    fight.Rules = designed.Rules.ToList();
    return fight;
  }

  private LevelInfo CreateEvent(string id, int section, int tier, int layer, int index)
  {
    if (!_usedEvents.ContainsKey(section))
      _usedEvents[section] = new();
    EventInfo picked = Events.Pick(section, _rng, _usedEvents[section]);
    _usedEvents[section].Add(picked.Id);
    LevelInfo place = MakePlace(id, picked.Title, LevelKind.Event, section, tier, layer, index, [], [], 0);
    place.EventId = picked.Id;
    return place;
  }

  // A fight of the tier made harder: some of its units are upgraded and it gets a rule. Beating it gives a relic.
  private LevelInfo CreateElite(string id, int section, int tier, int layer, int index)
  {
    List<DesignedLevel> all = _levelStore.Levels.Where(l => l.Layer == 2 * tier + 1 && l.Round == 0 && l.Section >= 0).ToList();
    DesignedLevel designed = all.Where(l => l.Section == section).Concat(all).OrderBy(_ => _rng.Next()).First();
    LevelBoard board = Strengthen(_levelGenerator.CreateDesignedLevel(designed, designed.Section), Math.Min(1, EliteUpgrades + TierShare(FightUpgrades, tier)), _rng);

    LevelInfo elite = MakePlace(id, $"Elite: {designed.Name}", LevelKind.Elite, section, tier, layer, index, [], [board], (CoinsPerWin + tier * CoinsPerTier) * 2);
    List<LevelRuleInfo> rules = LevelRules.All.ToList();
    elite.Rules = designed.Rules.Append(rules[_rng.Next(rules.Count)].Id).Distinct().ToList();
    return elite;
  }

  // The rounds of a tournament share the gatekeeper's place
  private LevelInfo CreateGatekeeper(int section, int tier)
  {
    string id = $"Q{section}_T{tier}_Gate";
    int designLayer = 2 * tier + 2;
    List<DesignedLevel> here = _levelStore.Levels.Where(l => l.Section == section && l.Layer == designLayer).ToList();
    List<DesignedLevel> rounds = here.Where(l => l.Round > 0).OrderBy(l => l.Round).ToList();
    int coins = (CoinsPerWin + tier * CoinsPerTier) * 2;
    if (rounds.Count > 0)
    {
      List<LevelBoard> roundBoards = rounds.Select(round => _levelGenerator.CreateDesignedLevel(round, section)).ToList();
      List<UnitInfo> roundRewards = PickRewards(roundBoards);
      roundBoards = roundBoards.Select(round => Strengthen(round, TierShare(GateUpgrades, tier), _rng)).ToList();
      LevelInfo tournament = MakePlace(id, rounds[0].Name, LevelKind.Gatekeeper, section, tier, GateLayer(tier), 0, roundRewards, roundBoards, coins * TournamentCoinsFactor);
      tournament.Tournament = true;
      tournament.Rules = rounds[0].Rules.ToList();
      return tournament;
    }

    DesignedLevel? designed = here.FirstOrDefault();
    LevelBoard board = designed != null ? _levelGenerator.CreateDesignedLevel(designed, section) : _levelGenerator.CreateRandomLevel(designLayer + 1, section);
    List<UnitInfo> rewards = PickRewards([board]);
    board = Strengthen(board, TierShare(GateUpgrades, tier), _rng);
    LevelInfo gatekeeper = MakePlace(id, designed?.Name ?? $"{SectionNames[section]} gate {tier + 1}", LevelKind.Gatekeeper, section, tier, GateLayer(tier), 0, rewards, [board], coins);
    gatekeeper.Rules = designed?.Rules.ToList() ?? new();
    return gatekeeper;
  }

  // The final fight against the Keeper, which is not a place on the map
  public LevelInfo CreateKeeperFight()
  {
    LevelBoard board = _levelGenerator.CreateDesignedLevel(_levelStore.Get("keeper"), 1);
    LevelInfo keeper = MakePlace(KeeperId, "The Keeper", LevelKind.Boss, -1, NumTiers, NumLayers - 1, 0, [], [board], 0);
    keeper.Boss = true;
    return keeper;
  }

  public const string KeeperId = "Keeper";

  // A fight that an event starts on its own place
  public LevelInfo CreateEventFight(LevelInfo place, string levelId)
  {
    LevelBoard board = _levelGenerator.CreateDesignedLevel(_levelStore.Get(levelId), place.LevelSection);
    return MakePlace(place.Id + EventFightSuffix, place.Name, LevelKind.Fight, place.LevelSection, place.Tier, place.Layer, place.LayerIndex, [], [board], 0);
  }

  public const string EventFightSuffix = "_Fight";

  private LevelInfo CreateBoss(int section)
  {
    (string bossName, string levelId) = Bosses[section];
    LevelBoard board = _levelGenerator.CreateDesignedLevel(_levelStore.Get(levelId), section);
    LevelInfo boss = MakePlace($"Q{section}_Boss", bossName, LevelKind.Boss, section, NumTiers, NumLayers - 1, 0, [], [board], CoinsPerWin * 5);
    boss.Boss = true;
    return boss;
  }

  private LevelInfo MakePlace(string id, string name, string kind, int section, int tier, int layer, int index, List<UnitInfo> rewards, List<LevelBoard> boards, int coins)
  {
    return new LevelInfo(
      id: id,
      name: name,
      completed: false,
      unlocked: false,
      layer: layer,
      layerIndex: index,
      boss: false,
      gauntlet: false,
      rewards: rewards,
      coinsReward: coins,
      levelSection: section,
      nextNodes: new List<string>(),
      terrains: boards.Select(b => b.Terrain).ToList(),
      props: boards.Select(b => b.Props).ToList(),
      units: boards.Select(b => b.Units).ToList())
    {
      Kind = kind,
      Tier = tier,
    };
  }

  // Levels of several boards offer 3 different units from all of them
  private List<UnitInfo> PickRewards(List<LevelBoard> boards)
  {
    return boards
      .SelectMany(board => board.Units.Cast<UnitInfo>())
      .Where(u => u != null)
      .DistinctBy(u => u.Id)
      .OrderBy(_ => _rng.Next())
      .Take(UnitsOffered)
      .ToList();
  }

  // Every place links to one or two places of the next row, and no two links cross
  private void ConnectRows(List<LevelInfo> inner, List<LevelInfo> outer)
  {
    int innerCount = inner.Count;
    int outerCount = outer.Count;

    // Pass 1: map each inner node to its proportional outer node
    for (int i = 0; i < innerCount; i++)
    {
      int mapped = Mathf.Clamp(
          Mathf.RoundToInt((float)i / (innerCount == 1 ? 1 : innerCount - 1) * (outerCount - 1)),
          0, outerCount - 1);
      if (!inner[i].NextNodes.Contains(outer[mapped].Id))
        inner[i].NextNodes.Add(outer[mapped].Id);
    }

    // Ensure every outer node has at least one incoming connection
    for (int j = 0; j < outerCount; j++)
    {
      if (!inner.Any(n => n.NextNodes.Contains(outer[j].Id)))
      {
        int closest = Mathf.Clamp(
            Mathf.RoundToInt((float)j / (outerCount == 1 ? 1 : outerCount - 1) * (innerCount - 1)),
            0, innerCount - 1);
        inner[closest].NextNodes.Add(outer[j].Id);
      }
    }

    // Pass 2: add extra adjacent connections, using actual connected ranges to prevent crossings
    for (int i = 0; i < innerCount; i++)
    {
      if (_rng.Next(0, 3) == 0)
        continue;

      List<int> connected = Enumerable.Range(0, outerCount)
          .Where(j => inner[i].NextNodes.Contains(outer[j].Id))
          .ToList();

      int leftmost = connected.Min();
      int rightmost = connected.Max();

      // Never go past what neighboring inner nodes connect to
      int strictLeft = i > 0
          ? Enumerable.Range(0, outerCount)
              .Where(j => inner[i - 1].NextNodes.Contains(outer[j].Id))
              .DefaultIfEmpty(0).Max()
          : 0;

      int strictRight = i < innerCount - 1
          ? Enumerable.Range(0, outerCount)
              .Where(j => inner[i + 1].NextNodes.Contains(outer[j].Id))
              .DefaultIfEmpty(outerCount - 1).Min()
          : outerCount - 1;

      if (leftmost - 1 >= 0 && leftmost - 1 >= strictLeft && _rng.NextDouble() < 0.5)
        inner[i].NextNodes.Add(outer[leftmost - 1].Id);

      if (rightmost + 1 <= outerCount - 1 && rightmost + 1 <= strictRight && _rng.NextDouble() < 0.5)
        inner[i].NextNodes.Add(outer[rightmost + 1].Id);
    }
  }
}
