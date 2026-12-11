using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Short explanations of the game's keywords. Info panels list the ones their description uses.
public static class Glossary
{
  // Each keyword with the pattern that finds it in a description
  private static readonly (string Name, string Pattern, string Text)[] Terms =
  [
    ("Power", @"\bpower\b", "How much a unit deals, heals or gives each time it acts."),
    ("Armor", @"\barmor\b", "Every hit deals this much less damage."),
    ("Max health", @"\bmax health\b", "The most health a unit can have. Healing never goes above it."),
    ("Speed", @"\bspeed\b", "How fast the action bar fills. A unit acts each time its bar is full; at speed 0 it never acts."),
    ("Stun", @"\bstun", "A stunned unit skips its next action."),
    ("Deathrattle", @"\bdeathrattle\b", "Happens when the unit dies."),
    ("Visible", @"\b(visible|sees?|can see)\b", "A unit sees a cell when nothing that blocks sight stands on the line between them."),
    ("Blocks sight", @"\b(blocks? sight|see through)\b", "Units cannot see past it, so they cannot attack what is behind it."),
    ("Cover", @"\bcover\b", "Props and terrain that block sight. Attacks that need sight cannot reach a unit behind cover."),
    ("Fog", @"\b(fog|seen from right next to it)\b", "A unit in fog can only be seen from right next to it."),
    ("High ground", @"\b(high ground|see over props)\b", "Units on high ground see over props, and can be seen over them."),
    ("Frontmost", @"\bfrontmost\b", "Closest to the attacker's side of the board."),
    ("Summon", @"\b(summon|spawn)", "Puts a new unit or prop on the board for this fight only."),
    ("Nature", @"\bnature\b", "Bushes, rocks, pools of water and totems are nature props."),
    ("Burning", @"\b(burning|fire)\b", "Fire and wild fire hurt units standing in them at the end of each turn."),
    ("Turn of the world", @"\bturn of the world\b", $"Every {GlobalConstants.TurnsPerBoardUpdate} turns the world acts: props take their turn and zombies revive."),
  ];

  // "Name: explanation" lines for the keywords in the text, in the order of the list
  public static string Explain(string text, IEnumerable<string>? skip = null)
  {
    HashSet<string> skipped = skip?.ToHashSet() ?? new();
    return string.Join("\n", Terms
      .Where(term => !skipped.Contains(term.Name) && Regex.IsMatch(text, term.Pattern, RegexOptions.IgnoreCase))
      .Select(term => $"{term.Name}: {term.Text}"));
  }

  public static string Get(string name) => Terms.First(term => term.Name == name).Text;
}

// The "Keywords" text under a description in the info panels
public static class KeywordsLabel
{
  // Adds the label right after the description box of an info panel
  public static Godot.Label AddAfter(Godot.Control description)
  {
    Godot.Label label = new()
    {
      ThemeTypeVariation = "MutedLabel",
      AutowrapMode = Godot.TextServer.AutowrapMode.WordSmart,
      CustomMinimumSize = new Godot.Vector2(100, 0),
      Visible = false,
    };
    Godot.Node parent = description.GetParent();
    parent.AddChild(label);
    parent.MoveChild(label, description.GetIndex() + 1);
    return label;
  }

  public static void Show(Godot.Label label, string description)
  {
    label.Text = Glossary.Explain(description);
    label.Visible = label.Text != "";
  }
}
