using Godot;
using System.Collections.Generic;

// What a place on the world map is. Only fights, elites, gatekeepers and bosses have a battle.
public static class LevelKind
{
  public const string Hub = "hub";
  public const string Fight = "fight";
  public const string Recruit = "recruit";
  public const string Shop = "shop";
  public const string Elite = "elite";
  public const string Treasure = "treasure";
  public const string Event = "event";
  public const string Gatekeeper = "gatekeeper";
  public const string Boss = "boss";
}

public partial class LevelInfo : RefCounted
{
  public string Kind { get; set; } = LevelKind.Fight;
  // Counted from 0; the bosses are in tier WorldGenerator.NumTiers
  public int Tier { get; set; }
  public bool HasBattle => Kind is LevelKind.Fight or LevelKind.Elite or LevelKind.Gatekeeper or LevelKind.Boss;
  // Ids from LevelRules that apply in its battles
  public List<string> Rules { get; set; } = new();
  // Which event an event place holds, from Events
  public string EventId { get; set; } = "";
  // The step of its section's questline that winning this fight completes, or -1
  public int QuestStep { get; set; } = -1;
  // A side quest on a fight, from Quests, and whether it was met
  public string Challenge { get; set; } = "";
  public bool ChallengeDone { get; set; } = false;

	public string Id { get; set; }
	public string Name { get; set; }
	public bool Completed { get; set; }
	public bool Unlocked { get; set; }
  public int Layer { get; set; }
	public int LayerIndex { get; set; }
  public bool Boss { get; set; }
  public bool Gauntlet { get; set; }
  // Several rounds, and every unit can fight in only one of them
  public bool Tournament { get; set; }
	public List<UnitInfo> Rewards { get; set; }
	public int CoinsReward { get; set; }
  public int LevelSection { get; set; }
  public List<string> NextNodes { get; set; }
  public List<TerrainInfo[,]> Terrains { get; set; }
  public List<PropInfo[,]> Props { get; set; }
  public List<UnitInfo[,]> Units { get; set; }

	public LevelInfo(
		string id,
		string name,
		bool completed,
		bool unlocked,
		int layer,
		int layerIndex,
		bool boss,
		bool gauntlet,
		List<UnitInfo> rewards,
		int coinsReward,
		int levelSection,
		List<string> nextNodes,
    List<TerrainInfo[,]> terrains,
    List<PropInfo[,]> props,
    List<UnitInfo[,]> units,
    bool tournament = false)
	{
		Id = id;
		Name = name;
    Completed = completed;
		Unlocked = unlocked;
		Layer = layer;
		LayerIndex = layerIndex;
		Boss = boss;
		Gauntlet = gauntlet;
		Tournament = tournament;
		Rewards = rewards;
		CoinsReward = coinsReward;
		LevelSection = levelSection;
		NextNodes = nextNodes;
    Terrains = terrains;
		Props = props;
    Units = units;
	}
}
