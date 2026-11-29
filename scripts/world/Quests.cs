using System;
using System.Collections.Generic;
using System.Linq;

public enum QuestKind
{
  // Win battles in the section, from the quest's tier on, to find items
  Collect,
  // Win the fight marked for the quest
  Fight,
  // Beat the section's boss, which holds the section's legendary unit
  Boss,
}

public enum QuestReward { Coins, Unit, Relic, Legendary }

// One quest of a questline. Ask is what the character says when giving it, Found is shown when the quest is done in
// the world, and Report is what the character says when you come back. "{boss}" stands for the section's boss.
public record Quest(string Name, QuestKind Kind, int Tier, QuestReward Reward, string Ask, string Found, string Report,
  string Item = "", string Items = "", int Count = 0);

// A section's questline: a character in the hub gives its quests one at a time
public record Questline(int Section, string Name, string Legendary, string Npc, Quest[] Steps);

public static class Quests
{
  public static readonly Questline[] Lines =
  [
    new(0, "The Avatar's grove", "avatar_of_nature", "Fern the druid",
    [
      new("Earth samples", QuestKind.Collect, 0, QuestReward.Coins,
        "Something is wrong with the nature of things. I need some samples of earth to look into it. Will you find them for me?",
        "That should be enough earth for Fern.",
        "This soil is dry to the roots, as if something drank the life out of it. And at night I hear drums.",
        "earth sample", "earth samples", 3),
      new("Follow the drums", QuestKind.Fight, 1, QuestReward.Unit,
        "Follow the drums. Find out who is playing them.",
        "The drummers were shamans, singing to a circle of totems.",
        "Shamans feeding totems? Totems carry life somewhere. We need to know where to."),
      new("Totem shards", QuestKind.Collect, 2, QuestReward.Relic,
        "Bring me shards of their totems. I can read where the life goes.",
        "That should be enough shards for Fern.",
        "Every shard points the same way: to the old grove, and its guardian, the Avatar of Nature.",
        "totem shard", "totem shards", 3),
      new("Break the circle", QuestKind.Fight, 3, QuestReward.Unit,
        "The Avatar is drinking the land dry. Break the great totem circle, so it cannot feed.",
        "The great circle falls. Far away, something roars.",
        "It is weaker now, but awake and angry. It went to {boss}."),
      new("Stop the Avatar", QuestKind.Boss, 3, QuestReward.Legendary,
        "End this. Beat {boss} and the Avatar of Nature at the edge of the world.",
        "The Avatar falls, and the land breathes again.",
        "Without all that stolen life, the Avatar is a guardian again. It wants to make things right, and it will fight for you."),
    ]),
    new(1, "The fallen Archangel", "archangel", "Sister Aurel",
    [
      new("Fallen feathers", QuestKind.Collect, 0, QuestReward.Coins,
        "The light above us flickers. Bring me feathers from the angels you fight, so I can see why.",
        "That should be enough feathers for Aurel.",
        "These feathers are burnt at the tips. Angels do not burn themselves. A priest in chains was seen nearby. He may know more.",
        "burnt feather", "burnt feathers", 3),
      new("The chained priest", QuestKind.Fight, 1, QuestReward.Unit,
        "Free the chained priest. I want to hear what he saw.",
        "The priest whispers one word before he faints: \"Archangel.\"",
        "He says the Archangel burns those who doubt her. He was the last one who doubted."),
      new("The broken halo", QuestKind.Collect, 2, QuestReward.Relic,
        "Her halo cracked when she started burning her own. Bring me its pieces.",
        "That should be every piece of the halo.",
        "She broke her halo herself. A halo judges the one who wears it, and she wants no judge.",
        "halo fragment", "halo fragments", 3),
      new("The high temple", QuestKind.Fight, 3, QuestReward.Unit,
        "She hides in the high temple. Clear the way there.",
        "The temple doors open. Behind them burns a fire that never goes out.",
        "She stands at {boss}'s side now. Both must fall."),
      new("Bring her down", QuestKind.Boss, 3, QuestReward.Legendary,
        "Bring her down. Beat {boss} and the Archangel.",
        "The Archangel falls, and her fire goes out.",
        "I mended her halo. She remembers who she was, and she asked to fight with you."),
    ]),
    new(2, "Project Nuke", "nuke", "Engineer Volt",
    [
      new("Circuit boards", QuestKind.Collect, 0, QuestReward.Coins,
        "The machines march in step, as if they follow one clock. Bring me circuit boards from their wrecks.",
        "That should be enough boards for Volt.",
        "Every board carries the same signal: orders, from one place, counting down.",
        "circuit board", "circuit boards", 3),
      new("The command post", QuestKind.Fight, 1, QuestReward.Unit,
        "Track the signal back. It comes from a command post.",
        "The command post is empty. Its screens show one word: NUKE.",
        "The Nuke isn't a weapon they use. It's the one giving the orders."),
      new("Power cores", QuestKind.Collect, 2, QuestReward.Relic,
        "Steal power cores from their machines. With enough of them I can trace its power.",
        "That should be enough cores for Volt.",
        "These cores are charged for a launch. The countdown is real.",
        "power core", "power cores", 3),
      new("Jam the codes", QuestKind.Fight, 3, QuestReward.Unit,
        "Jam the launch codes at their relay tower, before the count runs out.",
        "The countdown stops at three.",
        "It knows we're coming. It pulled back to the edge of the world, where it is strongest."),
      new("Shut it down", QuestKind.Boss, 3, QuestReward.Legendary,
        "Shut it down. Beat the Nuke at the edge of the world.",
        "The Nuke goes quiet.",
        "I rewired it. No more orders, no more countdown. It's on our side now."),
    ]),
    new(3, "The Blob's crypts", "blob", "Mort the gravedigger",
    [
      new("Grave dirt", QuestKind.Collect, 0, QuestReward.Coins,
        "The dead won't stay buried. Bring me dirt from the graves they crawl out of, and I'll find out why.",
        "That should be enough dirt for Mort.",
        "This isn't dirt, it's slime. Something wet is moving under the graves.",
        "jar of grave dirt", "jars of grave dirt", 3),
      new("The first crypt", QuestKind.Fight, 1, QuestReward.Unit,
        "Open the first crypt and look inside.",
        "The crypt is empty. The walls are wet, and the bones are gone.",
        "Something is eating the dead. No wonder they get up and run."),
      new("Slime", QuestKind.Collect, 2, QuestReward.Relic,
        "Bring me some of that slime. I want to know what it eats.",
        "That should be enough slime for Mort.",
        "It eats everything, and it grows. The old gravediggers called it the Blob.",
        "blob of slime", "blobs of slime", 3),
      new("Seal the crypts", QuestKind.Fight, 3, QuestReward.Unit,
        "Seal the deep crypts, so it can't feed.",
        "The crypts are sealed. Below, something hungry pounds the stone.",
        "It's starving, and it crawled off to the edge of the world to grow."),
      new("Finish it", QuestKind.Boss, 3, QuestReward.Legendary,
        "Finish it. Beat the Blob at the edge of the world.",
        "The Blob splits apart and stops moving.",
        "One small piece was left, and it follows me around like a dog. Take it. It eats whatever you point it at."),
    ]),
    new(4, "The Archdemon's pact", "archdemon", "Ash the demon",
    [
      new("Brimstone", QuestKind.Collect, 0, QuestReward.Coins,
        "I need brimstone. A small favour between friends. Bring me some, and I'll tell you a secret.",
        "That should be enough brimstone for Ash.",
        "The secret: I made a pact with the Archdemon. Now it wants more than I promised.",
        "lump of brimstone", "lumps of brimstone", 3),
      new("The whispers", QuestKind.Fight, 1, QuestReward.Unit,
        "Its whispers come from the deep pits. Find out what it is planning.",
        "The whispers repeat one thing, over and over: you.",
        "It wants you, not me. Well. That changes things."),
      new("The torn pact", QuestKind.Collect, 2, QuestReward.Relic,
        "Our pact was torn up and scattered all over Hell. Bring me the pieces.",
        "That should be the whole pact.",
        "With the pact whole, I can see its weak spot: it is bound by its own word.",
        "piece of the pact", "pieces of the pact", 3),
      new("Break the charm", QuestKind.Fight, 3, QuestReward.Unit,
        "Its succubi keep its army charmed. Break their charm.",
        "The charm breaks, and its army scatters.",
        "It ran to {boss}. Cornered demons fight the hardest."),
      new("Break the pact", QuestKind.Boss, 3, QuestReward.Legendary,
        "Beat {boss} and the Archdemon. I'll handle the paperwork.",
        "The Archdemon falls to its knees.",
        "I rewrote the pact. It serves you now. I take a small cut, of course."),
    ]),
  ];

  // Per section: the quest the character gives next or that is under way (Steps.Length once the questline is done),
  // whether you took it, how many items it found, and whether it waits to be handed in
  public static readonly int[] Current = new int[Lines.Length];
  public static readonly bool[] Taken = new bool[Lines.Length];
  public static readonly int[] Collected = new int[Lines.Length];
  public static readonly bool[] Ready = new bool[Lines.Length];

  public static Questline Line(int section) => Lines.First(l => l.Section == section);

  public static Quest? CurrentQuest(int section) => Finished(section) ? null : Line(section).Steps[Current[section]];

  public static bool Finished(int section) => Current[section] >= Line(section).Steps.Length;

  public static int Index(Questline line, QuestKind kind, int tier) => Array.FindIndex(line.Steps, q => q.Kind == kind && q.Tier == tier);

  // A place the quest under way asks you to win
  public static bool IsTarget(LevelInfo level)
  {
    int section = level.LevelSection;
    return level.QuestStep >= 0 && section >= 0 && section < Lines.Length && Taken[section] && !Ready[section] && level.QuestStep == Current[section];
  }

  public static int RewardCoins(Quest quest) => 50 + 25 * quest.Tier;

  public static string DescribeReward(Questline line, Quest quest) => quest.Reward switch
  {
    QuestReward.Coins => $"{RewardCoins(quest)} coins",
    QuestReward.Unit => "a unit of the section",
    QuestReward.Relic => "a relic",
    _ => $"the legendary {GlobalConstants.UnitsData[line.Legendary].Name}",
  };

  public static string Say(string text, string boss) => text.Replace("{boss}", boss);

  public static string A(string item) => ("aeiou".Contains(item[0]) ? "an " : "a ") + item;

  public static void Clear()
  {
    Array.Clear(Current);
    Array.Clear(Taken);
    Array.Clear(Collected);
    Array.Clear(Ready);
  }

  public static Godot.Collections.Dictionary Save()
  {
    Godot.Collections.Array lines = new();
    for (int s = 0; s < Lines.Length; s++)
      lines.Add(new Godot.Collections.Dictionary { { "current", Current[s] }, { "taken", Taken[s] }, { "collected", Collected[s] }, { "ready", Ready[s] } });
    return new Godot.Collections.Dictionary { { "lines", lines } };
  }

  public static void Load(Godot.Collections.Dictionary data)
  {
    Clear();
    Godot.Collections.Array lines = data["lines"].AsGodotArray();
    for (int s = 0; s < Math.Min(lines.Count, Lines.Length); s++)
    {
      Godot.Collections.Dictionary line = lines[s].AsGodotDictionary();
      Current[s] = line["current"].AsInt32();
      Taken[s] = line["taken"].AsBool();
      Collected[s] = line["collected"].AsInt32();
      Ready[s] = line["ready"].AsBool();
    }
  }

  // Saves from before quest chains marked one fight per tier: those of a tier with a fight quest point to it, and
  // the bosses point to the last quest
  public static void MarkOldPlaces(IEnumerable<LevelInfo> levels)
  {
    foreach (LevelInfo level in levels.Where(l => l.LevelSection >= 0 && l.LevelSection < Lines.Length))
    {
      Questline line = Line(level.LevelSection);
      if (level.Boss)
        level.QuestStep = Array.FindIndex(line.Steps, q => q.Kind == QuestKind.Boss);
      else if (level.QuestStep >= 0)
        level.QuestStep = Index(line, QuestKind.Fight, level.Tier);
    }
  }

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
