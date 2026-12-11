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
  // The window's size when not fullscreen
  public static Vector2I WindowSize { get; set; } = new(1152, 648);
  public static readonly Vector2I[] WindowSizes = [new(1152, 648), new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440)];
  // The game speed each session starts with, as an index into the speed menu (1 is 1x)
  public static int DefaultSpeed { get; set; } = 1;
  // How much bigger than normal the text is: 1, 1.1 or 1.2
  public static float TextScale { get; set; } = 1f;
  public static readonly (string Name, float Scale)[] TextScales = [("Normal", 1f), ("Large", 1.1f), ("Larger", 1.2f)];

  // The theme's font sizes at normal text size, read once so scaling never compounds
  private static readonly System.Collections.Generic.Dictionary<(string Type, string Name), int> _baseFontSizes = new();
  private static int _baseDefaultFontSize;

  public static void Load()
  {
    ConfigFile file = new();
    if (file.Load(FilePath) == Error.Ok)
    {
      MasterVolume = (float)file.GetValue("audio", "master", MasterVolume);
      EffectsVolume = (float)file.GetValue("audio", "effects", EffectsVolume);
      MusicVolume = (float)file.GetValue("audio", "music", MusicVolume);
      Fullscreen = (bool)file.GetValue("display", "fullscreen", Fullscreen);
      TextScale = (float)file.GetValue("display", "text_scale", TextScale);
      WindowSize = (Vector2I)file.GetValue("display", "window_size", WindowSize);
      DefaultSpeed = (int)file.GetValue("game", "speed", DefaultSpeed);
      Hints.Seen.UnionWith((string[])file.GetValue("hints", "seen", System.Array.Empty<string>()));
    }
    Apply();
    ApplyWindowSize();
  }

  public static void Save()
  {
    ConfigFile file = new();
    file.SetValue("audio", "master", MasterVolume);
    file.SetValue("audio", "effects", EffectsVolume);
    file.SetValue("audio", "music", MusicVolume);
    file.SetValue("display", "fullscreen", Fullscreen);
    file.SetValue("display", "text_scale", TextScale);
    file.SetValue("display", "window_size", WindowSize);
    file.SetValue("game", "speed", DefaultSpeed);
    file.SetValue("hints", "seen", System.Linq.Enumerable.ToArray(Hints.Seen));
    file.Save(FilePath);
  }

  public static void Apply()
  {
    AddLimiter();
    SetBusVolume(0, MasterVolume);
    SetBusVolume(EffectsBusIndex(), EffectsVolume);
    SetBusVolume(BusIndex(MusicBus), MusicVolume);

    ApplyTextScale();

    if (DisplayServer.GetName() != "headless")
      DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
  }

  // Sizes the window, no bigger than the screen, and centres it. Fullscreen keeps the size for when it is turned off.
  public static void ApplyWindowSize()
  {
    if (DisplayServer.GetName() == "headless" || Fullscreen)
      return;
    Rect2I screen = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
    Vector2I size = new(Mathf.Min(WindowSize.X, screen.Size.X), Mathf.Min(WindowSize.Y, screen.Size.Y));
    DisplayServer.WindowSetSize(size);
    DisplayServer.WindowSetPosition(screen.Position + (screen.Size - size) / 2);
  }

  public static int EffectsBusIndex() => BusIndex(EffectsBus);

  // A font size from code, grown with the text size setting
  public static int FontSize(int size) => Mathf.RoundToInt(size * TextScale);

  // Grows every font size of the game's theme by the text size setting
  private static void ApplyTextScale()
  {
    Theme theme = ThemeDB.GetProjectTheme();
    if (theme == null)
      return;
    if (_baseDefaultFontSize == 0)
    {
      _baseDefaultFontSize = theme.DefaultFontSize;
      foreach (string type in theme.GetFontSizeTypeList())
        foreach (string name in theme.GetFontSizeList(type))
          _baseFontSizes[(type, name)] = theme.GetFontSize(name, type);
    }
    theme.DefaultFontSize = FontSize(_baseDefaultFontSize);
    foreach (((string type, string name), int size) in _baseFontSizes)
      theme.SetFontSize(name, type, FontSize(size));
  }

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
