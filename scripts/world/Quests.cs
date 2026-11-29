using System;
using System.Collections.Generic;
using System.Linq;

// A section's questline: one step on a fight of each tier. Finishing all steps changes the section's boss.
public record Questline(int Section, string Name, string[] Steps, string BossRule, string Finished);

public static class Quests
{
  public static readonly Questline[] Lines =
  [
    new(0, "The Earth Mother's shamans", ["Follow the drums", "Find the shamans' camp", "Break the totem circle", "Drive out the shamans"],
      "no_shamans", "The Earth Mother's shamans have left her."),
    new(1, "Michael's Archangel", ["Meet the fallen warden", "Free the chained priest", "Find the broken halo", "Turn the Archangel"],
      "no_archangel", "The Archangel no longer fights for Michael."),
    new(2, "The Nuke's commanders", ["Intercept the orders", "Find the command post", "Jam the signal", "Remove the sergeants"],
      "no_sergeants", "The sergeants are gone, so the Nuke charges slower."),
    new(3, "The Blob's crypts", ["Find the first crypt", "Seal the crypt", "Bless the grounds", "Lay the dead to rest"],
      "rest_in_peace", "The Blob's zombies no longer come back."),
    new(4, "Lucifer's succubi", ["Hear the whispers", "Find the pleasure garden", "Break the charm", "Free the succubi"],
      "no_succubi", "The succubi have left Lucifer."),
  ];

  public static Questline Line(int section) => Lines.First(l => l.Section == section);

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
