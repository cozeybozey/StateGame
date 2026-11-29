using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// A choice an event offers. Available says whether you can take it now; Choose does it and returns what happened.
public record EventOption(string Label, Func<World, LevelInfo, bool> Available, Func<World, LevelInfo, string> Choose);

// A short story with a choice. Events of a section only appear there; the others appear anywhere.
public record EventInfo(string Id, int Section, string Title, string Text, EventOption[] Options);

public static class Events
{
  private const int AnySection = -1;
  private static readonly Random _rng = new();

  // "a Wolf" or "an Imp"
  private static string An(string name, bool start)
  {
    string article = "aeiouAEIOU".Contains(name[0]) ? "an" : "a";
    return $"{(start ? char.ToUpper(article[0]) + article[1..] : article)} {name}";
  }

  private static bool Always(World world, LevelInfo place) => true;
  private static Func<World, LevelInfo, bool> Costs(int coins) => (world, place) => world.Coins >= coins;
  private static EventOption Leave(string label = "Leave") => new(label, Always, (world, place) => "You move on.");

  public static readonly EventInfo[] All =
  [
    new("deserter", AnySection, "The deserter",
      "A deserter from this section's army asks to join you, if one of your units takes their place in the enemy ranks.",
      [
        new("Trade a unit for them", (world, place) => world.UnitCount > 1, (world, place) =>
        {
          UnitInfo lost = world.LoseRandomUnit()!;
          UnitInfo joined = world.SectionUnit(place, 1);
          world.GainUnit(joined);
          return $"Your {lost.Name} leaves. {An(joined.Name, true)} joins you.";
        }),
        Leave("Send them away"),
      ]),
    new("mercenaries", AnySection, "Mercenary camp",
      "Seasoned fighters offer their swords for a while.",
      [
        new("Hire one for 3 fights (40 coins)", Costs(40), (world, place) =>
        {
          world.GainCoins(-40);
          UnitInfo hired = world.SectionUnit(place, 2);
          world.HireUnit(hired, 3);
          return $"{An(hired.Name, true)} fights for you for your next 3 won fights.";
        }),
        Leave(),
      ]),
    new("old_map", AnySection, "The old map",
      "A traveller sells a map that shows a hidden path into the next section.",
      [
        new("Buy the map (30 coins)", Costs(30), (world, place) =>
        {
          world.GainCoins(-30);
          return world.RevealBridge(place) ? "A new path opens into the next section." : "The map shows nothing you did not know.";
        }),
        Leave(),
      ]),
    new("wolf_den", 0, "Wolf den",
      "Wolf cubs play in a den by a dying campfire.",
      [
        new("Take a wolf", Always, (world, place) => { world.GainUnit(GlobalConstants.UnitsData["wolf"]); return "A wolf joins you."; }),
        new("Take two wolves", Always, (world, place) =>
        {
          world.GainUnit(GlobalConstants.UnitsData["wolf"]);
          world.GainUnit(GlobalConstants.UnitsData["wolf"]);
          Effects.Add("fire_half", 2);
          return "Two wolves join you, but the embers follow you: your next 2 fights start with fire on your half.";
        }),
      ]),
    new("totem_carver", 0, "Totem carver",
      "An old carver offers a totem for your camp, or coins for the wood you carry.",
      [
        new("Take the totem", Always, (world, place) => { Effects.Add("totems", 3); return "Your next 3 fights start with a Totem of Earth on your half."; }),
        new("Sell your wood (40 coins)", Always, (world, place) => { world.GainCoins(40); return "You get 40 coins."; }),
      ]),
    new("flooded_ford", 0, "Flooded ford",
      "The river has risen over the ford.",
      [
        new("Wade through", Always, (world, place) => { Effects.Add("flooded", 1); return "Your next fight starts with water on your front row."; }),
        new("Pay the ferry (30 coins)", Costs(30), (world, place) => { world.GainCoins(-30); return "You cross dry."; }),
      ]),
    new("confession", 1, "Confession",
      "A priest offers a relic to anyone who sends a demon away.",
      [
        new("Give up a demonic unit", (world, place) => world.Owns(u => u.Types.Contains("demonic")), (world, place) =>
        {
          UnitInfo lost = world.LoseUnit(u => u.Types.Contains("demonic"))!;
          RelicInfo? relic = world.GainRelic(place);
          return relic != null ? $"Your {lost.Name} leaves. You get {relic.Name}: {relic.Description}" : $"Your {lost.Name} leaves, and the priest blesses you.";
        }),
        Leave(),
      ]),
    new("pilgrims", 1, "Pilgrims",
      "Pilgrims ask for an escort. One of their guards would join you, but the road is long.",
      [
        new("Escort them", Always, (world, place) =>
        {
          UnitInfo joined = world.SectionUnit(place, 1);
          world.GainUnit(joined);
          Effects.Add("tired", 2);
          return $"{An(joined.Name, true)} joins you. Your units start the next 2 fights with 2 less max health.";
        }),
        Leave(),
      ]),
    new("blessed_spring", 1, "Blessed spring",
      "The water of this spring is said to make you hardier.",
      [
        new("Drink (40 coins)", Costs(40), (world, place) => { world.GainCoins(-40); Effects.Add("blessed", 3); return "Your units start the next 3 fights with 2 more max health."; }),
        Leave(),
      ]),
    new("scrap_pile", 2, "Scrap pile",
      "Under the scrap something might still work.",
      [
        new("Dig", Always, (world, place) =>
        {
          if (_rng.NextDouble() < 0.5)
            return "You find only rust.";
          UnitInfo machine = world.SectionUnit(place, 1, u => u.Types.Contains("machinery"));
          world.GainUnit(machine);
          return $"You dig out {An(machine.Name, false)} that still works.";
        }),
        Leave(),
      ]),
    new("overclock", 2, "Overclock",
      "A mechanic can push your machines past what they were built for.",
      [
        new("Overclock (30 coins)", Costs(30), (world, place) => { world.GainCoins(-30); Effects.Add("overclocked", 3); return "Your machinery units start the next 3 fights with half their action bar filled."; }),
        Leave(),
      ]),
    new("open_grave", 3, "Open grave",
      "Something stirs in a freshly dug grave. There are coins in it too.",
      [
        new("Raise the dead", Always, (world, place) => { world.GainUnit(GlobalConstants.UnitsData["zombie"]); return "A zombie joins you."; }),
        new("Take the coins (60)", Always, (world, place) => { world.GainCoins(60); Effects.Add("haunted"); return "You get 60 coins, and the dead follow you: you are Haunted until a curse is lifted."; }),
      ]),
    new("plague_doctor", 3, "Plague doctor",
      "A doctor in a bird mask can lift a curse, for a price.",
      [
        new("Lift a curse (50 coins)", (world, place) => world.Coins >= 50 && Effects.HasCurse, (world, place) => { world.GainCoins(-50); Effects.RemoveCurse(); return "The curse is lifted."; }),
        Leave(),
      ]),
    new("blood_pact", 4, "Blood pact",
      "A demon offers power. It always takes something back.",
      [
        new("Give up a unit for a relic", (world, place) => world.UnitCount > 1, (world, place) =>
        {
          UnitInfo lost = world.LoseRandomUnit()!;
          RelicInfo? relic = world.GainRelic(place);
          return relic != null ? $"Your {lost.Name} is gone. You get {relic.Name}: {relic.Description}" : $"Your {lost.Name} is gone, for nothing.";
        }),
        new("Take a relic and a curse", Always, (world, place) =>
        {
          RelicInfo? relic = world.GainRelic(place);
          Effects.Add("weakened");
          return (relic != null ? $"You get {relic.Name}: {relic.Description}\n" : "") + "You are Weakened until a curse is lifted.";
        }),
        Leave(),
      ]),
    new("gambling_demon", 4, "Gambling demon",
      "A demon offers a bet: double or nothing, roughly.",
      [
        new("Bet 50 coins", Costs(50), (world, place) =>
        {
          world.GainCoins(-50);
          if (_rng.NextDouble() < 0.5)
            return "You lose the bet.";
          world.GainCoins(120);
          return "You win 120 coins.";
        }),
        Leave(),
      ]),
  ];

  public static EventInfo Get(string id) => All.First(e => e.Id == id);

  // An event for a section's place: first its own events, then events of any section, each once while there are enough
  public static EventInfo Pick(int section, Random rng, ICollection<string> used)
  {
    List<EventInfo> own = All.Where(e => e.Section == section && !used.Contains(e.Id)).ToList();
    List<EventInfo> any = All.Where(e => e.Section == AnySection && !used.Contains(e.Id)).ToList();
    List<EventInfo> options = own.Count > 0 ? own : any.Count > 0 ? any : All.Where(e => e.Section == section || e.Section == AnySection).ToList();
    return options[rng.Next(options.Count)];
  }
}
