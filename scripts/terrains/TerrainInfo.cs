using Godot;
using System.Collections.Generic;

public partial class TerrainInfo : RefCounted
{
	public string Id { get; set; }
	public string Name { get; set; }
	public Texture2D Texture { get; set; }
  public string ScenePath { get; set; }
	public List<Vector2I> OccupiedCells { get; set; }
	public string Description { get; set; }
	public string Rarity { get; set; }
	public bool Blocking { get; set; }
	// Hides the units behind it
	public bool BlocksSight { get; set; }
	// Units on it see over props, and are seen over them
	public bool HighGround { get; set; } = false;
	// A unit on it can only be seen from right next to it
	public bool Conceals { get; set; } = false;
	public List<string> Types { get; set; }

	public TerrainInfo(
		string id,
		string name,
		Texture2D texture,
		string scenePath,
		List<Vector2I> occupiedCells,
		string description,
		string rarity,
		bool blocking,
		bool blocksSight,
		List<string> types
	)
	{
		Id = id;
		Name = name;
		Texture = texture;
		ScenePath = scenePath;
		OccupiedCells = occupiedCells;
		Description = description;
    Rarity = rarity;
		Blocking = blocking;
		BlocksSight = blocksSight;
		Types = types;
	}
}
