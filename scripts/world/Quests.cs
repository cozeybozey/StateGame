using System;
using System.Collections.Generic;
using System.Linq;

// A section's questline: one step on a fight of each tier, each with its own reward.
// Once every step is done and the section's boss is beaten, the section's legendary unit joins you.
public record Questline(int Section, string Name, string[] Steps, string Legendary);

public static class Quests
{
  public static readonly Questline[] Lines =
  [
    new(0, "The Avatar's grove", ["Follow the drums", "Find the shamans' camp", "Break the totem circle", "Wake the old grove"], "avatar_of_nature"),
    new(1, "The fallen Archangel", ["Meet the fallen warden", "Free the chained priest", "Find the broken halo", "Mend the halo"], "archangel"),
    new(2, "Project Nuke", ["Intercept the orders", "Find the command post", "Steal the core", "Jam the launch codes"], "nuke"),
    new(3, "The Blob's crypts", ["Find the first crypt", "Seal the crypt", "Bless the grounds", "Feed the hungry dark"], "blob"),
    new(4, "The Archdemon's pact", ["Hear the whispers", "Find the pleasure garden", "Break the charm", "Sign in blood"], "archdemon"),
  ];

  // Sections whose legendary unit already joined you
  public static readonly HashSet<int> LegendariesGiven = new();

  public static Questline Line(int section) => Lines.First(l => l.Section == section);

  // Steps on tiers 1 and 3 give a unit of the section, steps on tiers 2 and 4 a relic
  public static bool StepGivesRelic(int tier) => tier % 2 == 1;

  public static string StepReward(int tier) => StepGivesRelic(tier) ? "a relic" : "a unit of the section";

  // ---- Challenges: side quests on fights that pay coins when you win under a condition

  public const string Flawless = "flawless";
  public const string FewSlots = "slots";

  // At most this many unit slots for a few-slots challenge, per tier
  public static readonly int[] SlotLimits = [4, 7, 11, 15];

  public static int ChallengeCoins(int tier) => 40 + 20 * tier;

  public static string Describe(string challenge, int tier)
  {
    return challenge == Flawless ? "Win without losing a unit" : $"Win with at most {SlotLimits[Math.Min(tier, SlotLimits.Length - 1)]} unit slots";
  }

  // Whether a won battle met the challenge
  public static bool Met(string challenge, int tier, int slotsUsed, bool lostUnits)
  {
    return challenge == Flawless ? !lostUnits : slotsUsed <= SlotLimits[Math.Min(tier, SlotLimits.Length - 1)];
  }
}
