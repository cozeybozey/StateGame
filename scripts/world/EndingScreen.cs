using Godot;
using System;

// What follows beating the Keeper: a few scenes, one at a time, then the credits rolling up the screen
public partial class EndingScreen : ColorRect
{
  private record Scene(string[] Portraits, string Text);

  private static readonly Scene[] Scenes =
  [
    new(["npc_keeper"], "The Keeper falls. With no hand left on the board, the ground stops shaking, and the armies of the five realms lower their weapons."),
    new(["npc_earth", "npc_heaven", "npc_future", "npc_graveyard", "npc_hell"], "Fern, Aurel, Volt, Mort and Ash meet in the hub, for once without an argument. Each sends their tired soldiers home."),
    new([], "The hub needs someone to watch over it, someone all five realms trust. They all turn to you. From now on, the realms call you the Pentarch."),
  ];

  // Each line is a heading and the names or notes under it
  private static readonly (string Heading, string Text)[] Credits =
  [
    ("Made by", "The Pentarch developer"),
    ("Art", "Pixel art drawn for the game"),
    ("Sound and music", "Composed in code when the game runs"),
    ("Font", "Rubik, by the Rubik Project Authors\nSIL Open Font License 1.1"),
    ("Engine", "Godot Engine, by Juan Linietsky, Ariel Manzur and contributors\ngodotengine.org/license"),
    ("Thank you", "for playing"),
  ];

  private const float CreditsSpeed = 40f;

  private Action _onDone = null!;
  private VBoxContainer _scene = null!;
  private VBoxContainer? _credits;
  private int _index = -1;

  public static void Open(Node parent, Action onDone)
  {
    EndingScreen screen = new() { _onDone = onDone };
    parent.AddChild(screen);
  }

  public override void _Ready()
  {
    Color = GamePalette.Background;
    MouseFilter = MouseFilterEnum.Stop;
    SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    _scene = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
    _scene.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    _scene.AddThemeConstantOverride("separation", 24);
    AddChild(_scene);
    Sfx.Play(Sound.Victory);
    Music.Play("hub");
    NextScene();
  }

  private void NextScene()
  {
    _index++;
    foreach (Node child in _scene.GetChildren())
      child.QueueFree();
    if (_index >= Scenes.Length)
    {
      RollCredits();
      return;
    }

    Scene scene = Scenes[_index];
    HBoxContainer portraits = new() { Alignment = BoxContainer.AlignmentMode.Center };
    portraits.AddThemeConstantOverride("separation", 16);
    foreach (string id in scene.Portraits)
      portraits.AddChild(Picture($"res://sprites/hub/portrait_{id}.png", 2));
    // The last scene shows the emblem the player now carries
    if (scene.Portraits.Length == 0)
      portraits.AddChild(Picture("res://sprites/icon/icon_pixel.png", 2));
    _scene.AddChild(portraits);

    Label text = new()
    {
      Text = scene.Text,
      HorizontalAlignment = HorizontalAlignment.Center,
      AutowrapMode = TextServer.AutowrapMode.WordSmart,
      CustomMinimumSize = new Vector2(560, 0),
      SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
      ThemeTypeVariation = "HeaderLabel",
    };
    _scene.AddChild(text);

    Button next = UiHelpers.MakeButton("Next", primary: true);
    next.CustomMinimumSize = new Vector2(200, 42);
    next.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
    next.Pressed += NextScene;
    _scene.AddChild(next);

    _scene.Modulate = new Color(1, 1, 1, 0);
    CreateTween().TweenProperty(_scene, "modulate:a", 1f, 0.6f);
  }

  private static TextureRect Picture(string path, float scale)
  {
    Texture2D texture = GD.Load<Texture2D>(path);
    return new TextureRect
    {
      Texture = texture,
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      TextureFilter = TextureFilterEnum.Nearest,
      CustomMinimumSize = texture.GetSize() * scale,
    };
  }

  private void RollCredits()
  {
    _credits = new VBoxContainer { Position = new Vector2(0, Size.Y), Size = new Vector2(Size.X, 0) };
    _credits.AddThemeConstantOverride("separation", 10);
    AddChild(_credits);

    _credits.AddChild(Picture("res://sprites/icon/logo.png", 2));
    _credits.AddChild(new Control { CustomMinimumSize = new Vector2(0, 30) });
    foreach ((string heading, string text) in Credits)
    {
      _credits.AddChild(new Label { Text = heading, ThemeTypeVariation = "ValueLabel", HorizontalAlignment = HorizontalAlignment.Center });
      _credits.AddChild(new Label { Text = text, ThemeTypeVariation = "MutedLabel", HorizontalAlignment = HorizontalAlignment.Center });
      _credits.AddChild(new Control { CustomMinimumSize = new Vector2(0, 18) });
    }

    Button done = UiHelpers.MakeButton("Back to the world", primary: true);
    done.SetAnchorsPreset(LayoutPreset.CenterBottom);
    done.OffsetLeft = -110;
    done.OffsetRight = 110;
    done.OffsetTop = -62;
    done.OffsetBottom = -20;
    done.Pressed += Finish;
    AddChild(done);
  }

  public override void _Process(double delta)
  {
    if (_credits == null)
      return;
    // The credits roll up until their end reaches the middle of the screen
    float end = _credits.Position.Y + _credits.Size.Y;
    if (end > Size.Y / 2)
      _credits.Position += new Vector2(0, -CreditsSpeed * (float)delta);
  }

  private void Finish()
  {
    QueueFree();
    _onDone();
  }
}
