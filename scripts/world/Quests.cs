using System;
using System.Collections.Generic;
using System.Linq;

// A section's questline, given by a character in the hub: one step on a fight of each tier, each with its own reward.
// Once every step is done and the section's boss is beaten, the character hands over the section's legendary unit.
public record Questline(int Section, string Name, string[] Steps, string Legendary, string Npc, string Intro);

public static class Quests
{
  public static readonly Questline[] Lines =
  [
    new(0, "The Avatar's grove", ["Follow the drums", "Find the shamans' camp", "Break the totem circle", "Wake the old grove"], "avatar_of_nature",
      "Fern the druid", "The old grove is waking, and it is angry. Help me find out why, and its guardian might fight for you."),
    new(1, "The fallen Archangel", ["Meet the fallen warden", "Free the chained priest", "Find the broken halo", "Mend the halo"], "archangel",
      "Sister Aurel", "An Archangel fell from the light. If we mend what broke, she could fight for us."),
    new(2, "Project Nuke", ["Intercept the orders", "Find the command post", "Steal the core", "Jam the launch codes"], "nuke",
      "Engineer Volt", "The machine city keeps a weapon they call the Nuke. I want it on our side, not pointed at us."),
    new(3, "The Blob's crypts", ["Find the first crypt", "Seal the crypt", "Bless the grounds", "Feed the hungry dark"], "blob",
      "Mort the gravedigger", "Something hungry grows in the crypts. Feed it the right way, and it will follow you instead."),
    new(4, "The Archdemon's pact", ["Hear the whispers", "Find the pleasure garden", "Break the charm", "Sign in blood"], "archdemon",
      "Ash the demon", "An Archdemon is willing to make a pact. Do the work, and it serves you. I take a small cut, of course."),
  ];

  // Sections whose questline was accepted in the hub; steps only count once it is
  public static readonly HashSet<int> Accepted = new();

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
