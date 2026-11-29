using Godot;
using System;
using System.Collections.Generic;

public partial class UnitInfo : RefCounted
{
	public string Id { get; set; }
	public string Name { get; set; }
	public Texture2D Texture { get; set; }
  public string ScenePath { get; set; }
	public List<Vector2I> OccupiedCells { get; set; }
	public int Cost { get; set; }
	public int MaxHealth { get; set; }
	public int Health { get; set; }
	public int Damage { get; set; }
	public int Armor { get; set; }
	public int Speed { get; set; }
	public string Description { get; set; }
	public string Rarity { get; set; }
	public List<string> Types { get; set; }
	public int Stage { get; set; }
	// How the unit picks what it attacks: frontmost, farthest, column, beam or rows. Empty for units the preview shows nothing for.
	public string Targeting { get; set; } = "";
	// A stronger version of the unit, made by Upgrade
	public bool Upgraded { get; set; } = false;
  public Func<Vector2I, UnitInfo, UnitInfo[,], TerrainInfo[,], PropInfo[,], int> ScorePlacement { get; set; } = (pos, unitInfo, unitsGrid, terrainGrid, propsGrid) => 0;

  // Half again as much health, and 1 more damage when the unit deals damage. Its name gets a + to tell it apart.
  public UnitInfo Upgrade()
  {
    if (Upgraded)
      return this;
    return new UnitInfo(Id, $"{Name}+", Texture, ScenePath, OccupiedCells, Cost, MaxHealth + MaxHealth / 2, Health + Health / 2,
      Damage > 0 ? Damage + 1 : 0, Armor, Speed, Description, Rarity, Types, Stage)
    {
      Targeting = Targeting,
      ScorePlacement = ScorePlacement,
      Upgraded = true,
    };
  }

  public UnitInfo(
		string id,
		string name,
		Texture2D texture,
		string scenePath,
		List<Vector2I> occupiedCells,
		int cost,
		int maxHealth,
		int health,
		int damage,
		int armor,
		int speed,
		string description,
		string rarity,
		List<string> types,
		int stage)
	{

    Id = id;
		Name = name;
		Texture = texture;
		ScenePath = scenePath;
		OccupiedCells = occupiedCells;
		Cost = cost;
		MaxHealth = maxHealth;
		Health = health;
		Damage = damage;
		Armor = armor;
		Speed = speed;
		Description = description;
    Rarity = rarity;
		Types = types;
		Stage = stage;
  }
}
