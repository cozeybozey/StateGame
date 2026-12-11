using Godot;

// Player options, kept in user://settings.cfg apart from the save games
public static class Settings
{
  private const string FilePath = "user://settings.cfg";
  public const string EffectsBus = "Effects";
  public const string MusicBus = "Music";

  public static float MasterVolume { get; set; } = 0.8f;
  public static float EffectsVolume { get; set; } = 0.8f;
  public static float MusicVolume { get; set; } = 0.5f;
  public static bool Fullscreen { get; set; }

  public static void Load()
  {
    ConfigFile file = new();
    if (file.Load(FilePath) == Error.Ok)
    {
      MasterVolume = (float)file.GetValue("audio", "master", MasterVolume);
      EffectsVolume = (float)file.GetValue("audio", "effects", EffectsVolume);
      MusicVolume = (float)file.GetValue("audio", "music", MusicVolume);
      Fullscreen = (bool)file.GetValue("display", "fullscreen", Fullscreen);
      Hints.Seen.UnionWith((string[])file.GetValue("hints", "seen", System.Array.Empty<string>()));
    }
    Apply();
  }

  public static void Save()
  {
    ConfigFile file = new();
    file.SetValue("audio", "master", MasterVolume);
    file.SetValue("audio", "effects", EffectsVolume);
    file.SetValue("audio", "music", MusicVolume);
    file.SetValue("display", "fullscreen", Fullscreen);
    file.SetValue("hints", "seen", System.Linq.Enumerable.ToArray(Hints.Seen));
    file.Save(FilePath);
  }

  public static void Apply()
  {
    AddLimiter();
    SetBusVolume(0, MasterVolume);
    SetBusVolume(EffectsBusIndex(), EffectsVolume);
    SetBusVolume(BusIndex(MusicBus), MusicVolume);

    if (DisplayServer.GetName() != "headless")
      DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
  }

  public static int EffectsBusIndex() => BusIndex(EffectsBus);

  // Sound effects and music each get a bus under Master, so they have a volume of their own
  private static int BusIndex(string name)
  {
    int index = AudioServer.GetBusIndex(name);
    if (index >= 0)
      return index;
    AudioServer.AddBus();
    index = AudioServer.BusCount - 1;
    AudioServer.SetBusName(index, name);
    AudioServer.SetBusSend(index, "Master");
    return index;
  }

  // A limiter on Master keeps many sounds landing at once, as at high game speeds, from clipping
  private static void AddLimiter()
  {
    for (int i = 0; i < AudioServer.GetBusEffectCount(0); i++)
    {
      if (AudioServer.GetBusEffect(0, i) is AudioEffectHardLimiter)
        return;
    }
    AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1f });
  }

  private static void SetBusVolume(int bus, float volume)
  {
    AudioServer.SetBusMute(bus, volume <= 0.001f);
    AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Mathf.Max(volume, 0.001f)));
  }
}
