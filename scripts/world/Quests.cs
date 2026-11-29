using System;
using System.Collections.Generic;
using System.Linq;

public enum QuestKind
{
  // Win battles in the section, from the quest's tier on, to find items
  Collect,
  // Defeat enemy units of some kinds in battles of the section, from the quest's tier on
  Slay,
  // Win a battle in the section, from the quest's tier on, while doing something special (a feat)
  Feat,
  // Win a battle in the section, from the quest's tier on, with a unit of a kind on your side
  WinWith,
  // Pay coins to the character
  Pay,
  // Win the fight marked for the quest
  Fight,
  // Beat the section's boss, which holds the section's legendary unit
  Boss,
}

public enum QuestReward { Coins, Unit, Relic, Legendary }

// One quest of a questline. Ask is what the character says when giving it, Found is shown when the quest is done in
// the world, and Report is what the character says when you come back. "{boss}" stands for the section's boss.
// Count is how many items, defeated units or coins the quest needs, or the feat's number. Target holds the unit ids
// for Slay (comma separated) and WinWith, or the feat for Feat. Items names what is counted.
public record Quest(string Name, QuestKind Kind, int Tier, QuestReward Reward, string Ask, string Found, string Report,
  string Item = "", string Items = "", int Count = 0, string Target = "");

// A section's questline: a character in the hub gives its quests one at a time. Once Reveal quests are handed in,
// the character knows the legendary unit is behind the trouble.
public record Questline(int Section, string Name, string Legendary, string Npc, int Reveal, Quest[] Steps);

public static class Quests
{
  // Feats
  public const string Flawless = "flawless";
  public const string FewSlots = "slots";
  public const string Fires = "fires";

  public static readonly Questline[] Lines =
  [
    new(0, "The Avatar's grove", "avatar_of_nature", "Fern the druid", 3,
    [
      new("Earth samples", QuestKind.Collect, 0, QuestReward.Coins,
        "Something is wrong with the nature of things. I need some samples of earth to look into it. Will you find them for me?",
        "That should be enough earth for Fern.",
        "This soil is dry to the roots, as if something drank the life out of it. And the elementals have gone wild.",
        Item: "earth sample", Items: "earth samples", Count: 3),
      new("Wild elementals", QuestKind.Slay, 1, QuestReward.Unit,
        "The elementals are attacking anyone they see. Calm 5 of them, and tell me what you find.",
        "The elementals fall apart. Their cores are hollow, drained like the soil.",
        "Hollow cores... Something is drinking their life. And at night I hear drums, out where the druids gather.",
        Items: "elementals", Count: 5, Target: "earth_elemental,water_elemental,fire_elemental"),
      new("Follow the drums", QuestKind.Fight, 2, QuestReward.Relic,
        "Follow the drums. Find out who is playing them, and for whom.",
        "The druids drum to a circle of totems, and every totem points to the old grove.",
        "The old grove... Its guardian, the Avatar of Nature, is drinking the land dry, and the druids feed it."),
      new("A druid's welcome", QuestKind.WinWith, 3, QuestReward.Unit,
        "The grove only lets druids pass. Win one of them over, and win a fight in Earth with a Druid on your side.",
        "With the druid at your side, the grove's roots pull back. The way in is open.",
        "The grove let you in. But the Avatar has already gone to {boss}.",
        Target: "druid"),
      new("Stop the Avatar", QuestKind.Boss, 3, QuestReward.Legendary,
        "End this. Beat {boss} and the Avatar of Nature at the edge of the world.",
        "The Avatar falls, and the land breathes again.",
        "Without all that stolen life, the Avatar is a guardian again. It wants to make things right, and it will fight for you."),
    ]),
    new(1, "The fallen Archangel", "archangel", "Sister Aurel", 3,
    [
      new("Show mercy", QuestKind.Feat, 0, QuestReward.Coins,
        "The angels fight without mercy lately. Show them another way: win a fight in Heaven without losing a single unit.",
        "Not one of yours fell. The angels watch you differently now.",
        "They talked to me afterwards. Their feathers are burnt at the tips, and they will not say why. A priest in chains was seen nearby.",
        Target: Flawless),
      new("The chained priest", QuestKind.Fight, 1, QuestReward.Unit,
        "Free the chained priest. I want to hear what he saw.",
        "The priest whispers one word before he faints: \"Archangel.\"",
        "He says the Archangel burns those who doubt her. He was the last one who doubted."),
      new("The broken halo", QuestKind.Collect, 2, QuestReward.Relic,
        "Her halo cracked when she started burning her own. Bring me its pieces.",
        "That should be every piece of the halo.",
        "She broke her halo herself. A halo judges the one who wears it, and the Archangel wants no judge.",
        Item: "halo fragment", Items: "halo fragments", Count: 3),
      new("The temple guard", QuestKind.Slay, 3, QuestReward.Unit,
        "Her templars guard the high temple. Get through 8 of them.",
        "The temple guard is broken. Behind its doors burns a fire that never goes out.",
        "She has fled to {boss}'s side. Both must fall.",
        Items: "templars", Count: 8, Target: "templar"),
      new("Bring her down", QuestKind.Boss, 3, QuestReward.Legendary,
        "Bring her down. Beat {boss} and the Archangel.",
        "The Archangel falls, and her fire goes out.",
        "I mended her halo. She remembers who she was, and she asked to fight with you."),
    ]),
    new(2, "Project Nuke", "nuke", "Engineer Volt", 3,
    [
      new("Scrap the turrets", QuestKind.Slay, 0, QuestReward.Coins,
        "The machines march in step, as if they follow one clock. Take down 4 of their turrets, so I can read their chips.",
        "That should be enough wrecked turrets for Volt.",
        "Every chip carries the same signal: orders, from one place. I need a scanner to trace it.",
        Items: "turrets", Count: 4, Target: "turret"),
      new("The scanner", QuestKind.Pay, 1, QuestReward.Unit,
        "The parts for a scanner cost 100 coins. Pay for them, and I'll throw in one of my own machines.",
        "",
        "The scanner works! The signal comes from a command post, deep in the machine city.",
        Count: 100),
      new("The command post", QuestKind.Fight, 2, QuestReward.Relic,
        "Track the signal to the command post and take it.",
        "The command post is empty. Its screens show one word: NUKE.",
        "The Nuke isn't a weapon they use. It's the one giving the orders, and it's counting down."),
      new("Explosives on legs", QuestKind.WinWith, 3, QuestReward.Unit,
        "To blow up its relay towers we need explosives that can walk. Win a fight in the Future with a Bomber on your side.",
        "The Bomber walks right up to a relay tower, and the tower goes up in flames.",
        "That'll do. With its towers gone, the Nuke is cut off at the edge of the world.",
        Target: "bomber"),
      new("Shut it down", QuestKind.Boss, 3, QuestReward.Legendary,
        "Shut it down. Beat the Nuke at the edge of the world.",
        "The Nuke goes quiet.",
        "I rewired it. No more orders, no more countdown. It's on our side now."),
    ]),
    new(3, "The Blob's crypts", "blob", "Mort the gravedigger", 2,
    [
      new("Grave dirt", QuestKind.Collect, 0, QuestReward.Coins,
        "The dead won't stay buried. Bring me dirt from the graves they crawl out of, and I'll find out why.",
        "That should be enough dirt for Mort.",
        "This isn't dirt, it's slime. Something wet is moving under the graves.",
        Item: "jar of grave dirt", Items: "jars of grave dirt", Count: 3),
      new("Sneak in", QuestKind.Feat, 1, QuestReward.Unit,
        "Sneak a small party into the crypts: win a fight in the Graveyard with at most 6 unit slots.",
        "You slip into the crypts unseen. The bones are gone, and the walls are wet.",
        "Something is eating the dead. The old gravediggers had a name for it: the Blob.",
        Count: 6, Target: FewSlots),
      new("Put them to rest", QuestKind.Slay, 2, QuestReward.Relic,
        "The dead run from the Blob, straight at us. Put 10 of them back to rest.",
        "The graves are quiet again.",
        "With the dead at rest, the Blob is starving. Soon it will come up for the living.",
        Items: "zombies, ghouls or wraiths", Count: 10, Target: "zombie,ghoul,wraith"),
      new("Seal the crypts", QuestKind.Fight, 3, QuestReward.Unit,
        "Seal the deep crypts, so it can't feed.",
        "The crypts are sealed. Below, something hungry pounds the stone.",
        "It's starving, and it crawled off to the edge of the world to grow."),
      new("Finish it", QuestKind.Boss, 3, QuestReward.Legendary,
        "Finish it. Beat the Blob at the edge of the world.",
        "The Blob splits apart and stops moving.",
        "One small piece was left, and it follows me around like a dog. Take it. It eats whatever you point it at."),
    ]),
    new(4, "The Archdemon's pact", "archdemon", "Ash the demon", 3,
    [
      new("A small loan", QuestKind.Pay, 0, QuestReward.Coins,
        "Lend me 50 coins. A small debt, nothing to worry about. I'll pay you back, I swear.",
        "",
        "See? Paid back, with interest. Now, the truth: I owe more than coins. I made a pact, and something is collecting.",
        Count: 50),
      new("The whispers", QuestKind.Fight, 1, QuestReward.Unit,
        "Its whispers come from the deep pits. Find out what it is planning.",
        "The whispers repeat one thing, over and over: you.",
        "It wants you, not me. Well. That changes things. Its fire burns differently from the rest; I would know it anywhere."),
      new("Read the flames", QuestKind.Feat, 2, QuestReward.Relic,
        "Hellfire burns differently. Set 8 cells burning at once in a fight in Hell, and I'll read the flames.",
        "The flames twist into a name.",
        "The flames spell it out: the Archdemon. My partner in the pact.",
        Count: 8, Target: Fires),
      new("Break the charm", QuestKind.Slay, 3, QuestReward.Unit,
        "Its succubi keep its army charmed. Defeat 5 of them.",
        "The charm breaks, and its army scatters.",
        "It ran to {boss}. Cornered demons fight the hardest.",
        Items: "succubi", Count: 5, Target: "succubus"),
      new("Break the pact", QuestKind.Boss, 3, QuestReward.Legendary,
        "Beat {boss} and the Archdemon. I'll handle the paperwork.",
        "The Archdemon falls to its knees.",
        "I rewrote the pact. It serves you now. I take a small cut, of course."),
    ]),
  ];

  // Per section: the quest the character gives next or that is under way (Steps.Length once the questline is done),
  // whether you took it, how many items or defeated units it counted, and whether it waits to be handed in
  public static readonly int[] Current = new int[Lines.Length];
  public static readonly bool[] Taken = new bool[Lines.Length];
  public static readonly int[] Collected = new int[Lines.Length];
  public static readonly bool[] Ready = new bool[Lines.Length];

  // Whether you beat the Keeper, the final boss
  public static bool KeeperBeaten = false;

  public static Questline Line(int section) => Lines.First(l => l.Section == section);

  public static Quest? CurrentQuest(int section) => Finished(section) ? null : Line(section).Steps[Current[section]];

  public static bool Finished(int section) => Current[section] >= Line(section).Steps.Length;

  // Whether the character knows the legendary unit is behind the trouble
  public static bool Revealed(int section) => Current[section] >= Line(section).Reveal;

  public static int Index(Questline line, QuestKind kind, int tier) => Array.FindIndex(line.Steps, q => q.Kind == kind && q.Tier == tier);

  // A place the quest under way asks you to win
  public static bool IsTarget(LevelInfo level)
  {
    int section = level.LevelSection;
    return level.QuestStep >= 0 && section >= 0 && section < Lines.Length && Taken[section] && !Ready[section] && level.QuestStep == Current[section];
  }

  // Whether a won battle did the quest's feat
  public static bool FeatDone(Quest quest, int slotsUsed, bool lostUnits, int mostFires) => quest.Target switch
  {
    Flawless => !lostUnits,
    FewSlots => slotsUsed <= quest.Count,
    _ => mostFires >= quest.Count,
  };

  public static int RewardCoins(Quest quest) => quest.Kind == QuestKind.Pay ? 2 * quest.Count + 20 : 50 + 25 * quest.Tier;

  public static string DescribeReward(Questline line, Quest quest) => quest.Reward switch
  {
    QuestReward.Coins => $"{RewardCoins(quest)} coins",
    QuestReward.Unit => "a unit of the section",
    QuestReward.Relic => "a relic",
    _ => $"the legendary {GlobalConstants.UnitsData[line.Legendary].Name}",
  };

  public static string Say(string text, string boss) => text.Replace("{boss}", boss);

  public static string A(string item) => ("aeiouAEIOU".Contains(item[0]) ? "an " : "a ") + item;

  public static void Clear()
  {
    Array.Clear(Current);
    Array.Clear(Taken);
    Array.Clear(Collected);
    Array.Clear(Ready);
    KeeperBeaten = false;
  }

  public static Godot.Collections.Dictionary Save()
  {
    Godot.Collections.Array lines = new();
    for (int s = 0; s < Lines.Length; s++)
      lines.Add(new Godot.Collections.Dictionary { { "current", Current[s] }, { "taken", Taken[s] }, { "collected", Collected[s] }, { "ready", Ready[s] } });
    return new Godot.Collections.Dictionary { { "lines", lines }, { "keeperBeaten", KeeperBeaten } };
  }

  public static void Load(Godot.Collections.Dictionary data)
  {
    Clear();
    Godot.Collections.Array lines = data["lines"].AsGodotArray();
    for (int s = 0; s < Math.Min(lines.Count, Lines.Length); s++)
    {
      Godot.Collections.Dictionary line = lines[s].AsGodotDictionary();
      Current[s] = Math.Min(line["current"].AsInt32(), Lines[s].Steps.Length);
      Taken[s] = line["taken"].AsBool();
      Collected[s] = line["collected"].AsInt32();
      Ready[s] = line["ready"].AsBool();
    }
    KeeperBeaten = data.ContainsKey("keeperBeaten") && data["keeperBeaten"].AsBool();
  }

  // Makes the marks on places match the questlines, for saves made with other questlines: each fight quest keeps
  // one fight of its section and tier (one that was marked before if there is one), and each boss points to its
  // boss quest
  public static void MarkPlaces(IEnumerable<LevelInfo> levels)
  {
    List<LevelInfo> places = levels.Where(l => l.LevelSection >= 0 && l.LevelSection < Lines.Length).ToList();
    foreach (Questline line in Lines)
    {
      List<LevelInfo> own = places.Where(l => l.LevelSection == line.Section).ToList();
      Dictionary<LevelInfo, int> marks = new();
      for (int i = 0; i < line.Steps.Length; i++)
      {
        Quest quest = line.Steps[i];
        if (quest.Kind == QuestKind.Boss)
        {
          foreach (LevelInfo boss in own.Where(l => l.Boss))
            marks[boss] = i;
        }
        else if (quest.Kind == QuestKind.Fight)
        {
          List<LevelInfo> fights = own.Where(l => l.Kind == LevelKind.Fight && l.Tier == quest.Tier && !marks.ContainsKey(l)).ToList();
          LevelInfo? fight = fights.FirstOrDefault(l => l.QuestStep == i) ?? fights.FirstOrDefault(l => l.QuestStep >= 0) ?? fights.FirstOrDefault();
          if (fight != null)
            marks[fight] = i;
        }
      }
      foreach (LevelInfo place in own)
        place.QuestStep = marks.TryGetValue(place, out int step) ? step : -1;
    }
  }

  // ---- Challenges: side quests on fights that pay coins when you win under a condition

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
