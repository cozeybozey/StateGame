using Godot;

// Player options, kept in user://settings.cfg apart from the save games
public static class Settings
{
  private const string FilePath = "user://settings.cfg";
  public const string EffectsBus = "Effects";

  public static float MasterVolume { get; set; } = 0.8f;
  public static float EffectsVolume { get; set; } = 0.8f;
  public static bool Fullscreen { get; set; }

  public static void Load()
  {
    ConfigFile file = new();
    if (file.Load(FilePath) == Error.Ok)
    {
      MasterVolume = (float)file.GetValue("audio", "master", MasterVolume);
      EffectsVolume = (float)file.GetValue("audio", "effects", EffectsVolume);
      Fullscreen = (bool)file.GetValue("display", "fullscreen", Fullscreen);
    }
    Apply();
  }

  public static void Save()
  {
    ConfigFile file = new();
    file.SetValue("audio", "master", MasterVolume);
    file.SetValue("audio", "effects", EffectsVolume);
    file.SetValue("display", "fullscreen", Fullscreen);
    file.Save(FilePath);
  }

  public static void Apply()
  {
    SetBusVolume(0, MasterVolume);
    SetBusVolume(EffectsBusIndex(), EffectsVolume);

    if (DisplayServer.GetName() != "headless")
      DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
  }

  // The sound effects get their own bus under Master, so they have a volume of their own
  public static int EffectsBusIndex()
  {
    int index = AudioServer.GetBusIndex(EffectsBus);
    if (index >= 0)
      return index;
    AudioServer.AddBus();
    index = AudioServer.BusCount - 1;
    AudioServer.SetBusName(index, EffectsBus);
    AudioServer.SetBusSend(index, "Master");
    return index;
  }

  private static void SetBusVolume(int bus, float volume)
  {
    AudioServer.SetBusMute(bus, volume <= 0.001f);
    AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Mathf.Max(volume, 0.001f)));
  }
}
