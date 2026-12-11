using Godot;
using System;
using System.Collections.Generic;

public enum Sound { Click, Place, Attack, Cast, Move, Hit, Heal, Buff, Debuff, Death, Coin, Victory, Defeat, Arrow, Laser, Explosion, Fire, Summon, Stun, Totem, Rise, Map, Spend, Reward, Quest }

// Short sound effects made from simple waves when the game starts, so the project needs no audio files
public static class Sfx
{
  private const int MixRate = 22050;
  private const int Voices = 16;
  // The same sound plays at most once per this many milliseconds, so a busy fight doesn't stack dozens of hits
  private const ulong MinGapMs = 60;

  private static readonly Dictionary<Sound, AudioStreamWav> _streams = new();
  private static readonly Dictionary<Sound, ulong> _lastPlayed = new();
  private static readonly List<AudioStreamPlayer> _players = new();
  private static readonly Random _rng = new();
  private static Node? _host;
  // Faster fights play more sounds at once, so each one is a little quieter: 2 dB softer per doubling above 1x
  private static float _speedDb = 0;

  public static void SetGameSpeed(float speed) => _speedDb = speed > 1 ? -2f * Mathf.Log(speed) / Mathf.Log(2) : 0;

  // Builds the sounds and makes every button click, including buttons added later
  public static void Init(SceneTree tree)
  {
    if (_host != null && GodotObject.IsInstanceValid(_host))
      return;

    foreach (Sound sound in Enum.GetValues<Sound>())
      _streams[sound] = Build(sound);

    _host = new Node { Name = "Sfx" };
    tree.Root.CallDeferred(Node.MethodName.AddChild, _host);
    int bus = Settings.EffectsBusIndex();
    for (int i = 0; i < Voices; i++)
    {
      AudioStreamPlayer player = new() { Bus = AudioServer.GetBusName(bus) };
      _host.AddChild(player);
      _players.Add(player);
    }

    tree.NodeAdded += HookButton;
    HookButtons(tree.Root);
  }

  public static void Play(Sound sound, float volumeDb = 0)
  {
    if (_host == null || !_host.IsInsideTree())
      return;

    ulong now = Time.GetTicksMsec();
    if (_lastPlayed.TryGetValue(sound, out ulong last) && now - last < MinGapMs)
      return;
    _lastPlayed[sound] = now;

    AudioStreamPlayer? free = _players.Find(p => !p.Playing) ?? _players[0];
    free.Stream = _streams[sound];
    free.VolumeDb = volumeDb + _speedDb;
    // A little pitch variety keeps repeated hits from sounding mechanical
    free.PitchScale = sound is Sound.Hit or Sound.Attack or Sound.Arrow or Sound.Laser or Sound.Fire or Sound.Cast or Sound.Move or Sound.Click or Sound.Place ? 0.92f + (float)_rng.NextDouble() * 0.16f : 1f;
    free.Play();
  }

  private static void HookButtons(Node node)
  {
    HookButton(node);
    foreach (Node child in node.GetChildren())
      HookButtons(child);
  }

  private static void HookButton(Node node)
  {
    if (node is BaseButton button && !button.HasMeta("sfx"))
    {
      button.SetMeta("sfx", true);
      button.Pressed += () => Play(Sound.Click, -6);
    }
  }

  private static AudioStreamWav Build(Sound sound)
  {
    List<float> samples = new();
    switch (sound)
    {
      case Sound.Click:
        Tone(samples, 0.035f, 1400, 1400, Wave.Sine, 0.5f, 60);
        break;
      case Sound.Place:
        Tone(samples, 0.09f, 240, 150, Wave.Triangle, 0.7f, 30);
        break;
      case Sound.Attack:
        Tone(samples, 0.08f, 760, 260, Wave.Triangle, 0.5f, 22);
        break;
      case Sound.Cast:
        Tone(samples, 0.14f, 420, 560, Wave.Sine, 0.5f, 12);
        break;
      case Sound.Move:
        // Two soft steps
        Tone(samples, 0.05f, 210, 130, Wave.Triangle, 0.6f, 30);
        Tone(samples, 0.05f, 0, 0, Wave.Sine, 0, 0);
        Tone(samples, 0.06f, 250, 150, Wave.Triangle, 0.6f, 30);
        break;
      case Sound.Buff:
        Tone(samples, 0.07f, 659, 659, Wave.Triangle, 0.45f, 8);
        Tone(samples, 0.15f, 988, 988, Wave.Triangle, 0.45f, 12);
        break;
      case Sound.Debuff:
        Tone(samples, 0.08f, 349, 330, Wave.Square, 0.22f, 8);
        Tone(samples, 0.18f, 247, 208, Wave.Square, 0.22f, 10);
        break;
      case Sound.Hit:
        Tone(samples, 0.09f, 180, 90, Wave.Noise, 0.55f, 35);
        break;
      case Sound.Heal:
        Tone(samples, 0.16f, 620, 940, Wave.Sine, 0.35f, 12);
        break;
      case Sound.Death:
        Tone(samples, 0.28f, 320, 70, Wave.Square, 0.3f, 9);
        break;
      case Sound.Coin:
        Tone(samples, 0.07f, 988, 988, Wave.Square, 0.25f, 8);
        Tone(samples, 0.16f, 1319, 1319, Wave.Square, 0.25f, 14);
        break;
      case Sound.Victory:
        foreach (float note in new[] { 523f, 659f, 784f })
          Tone(samples, 0.12f, note, note, Wave.Triangle, 0.5f, 6);
        Tone(samples, 0.45f, 1047, 1047, Wave.Triangle, 0.5f, 4);
        break;
      case Sound.Defeat:
        foreach (float note in new[] { 392f, 330f, 262f })
          Tone(samples, 0.17f, note, note, Wave.Triangle, 0.5f, 5);
        Tone(samples, 0.5f, 196, 185, Wave.Triangle, 0.5f, 3);
        break;
      case Sound.Arrow:
        // A quick whistle, then the thud
        Tone(samples, 0.07f, 1800, 900, Wave.Sine, 0.3f, 10);
        Tone(samples, 0.04f, 160, 110, Wave.Noise, 0.4f, 40);
        break;
      case Sound.Laser:
        Tone(samples, 0.13f, 1500, 380, Wave.Square, 0.2f, 14);
        break;
      case Sound.Explosion:
        Tone(samples, 0.42f, 110, 35, Wave.Noise, 0.75f, 7);
        break;
      case Sound.Fire:
        // A breathy whoosh that rises and settles
        Tone(samples, 0.08f, 200, 420, Wave.Noise, 0.35f, 4);
        Tone(samples, 0.16f, 420, 160, Wave.Noise, 0.35f, 12);
        break;
      case Sound.Summon:
        foreach (float note in new[] { 392f, 523f, 784f })
          Tone(samples, 0.06f, note, note * 1.02f, Wave.Sine, 0.4f, 10);
        break;
      case Sound.Totem:
        // Two hollow knocks on wood
        Tone(samples, 0.05f, 520, 380, Wave.Triangle, 0.5f, 45);
        Tone(samples, 0.03f, 0, 0, Wave.Sine, 0, 0);
        Tone(samples, 0.07f, 440, 320, Wave.Triangle, 0.5f, 40);
        break;
      case Sound.Rise:
        // A low groan that swells and sinks
        Tone(samples, 0.18f, 95, 120, Wave.Square, 0.18f, 2);
        Tone(samples, 0.24f, 120, 80, Wave.Square, 0.18f, 8);
        break;
      case Sound.Map:
        // Paper unrolling
        Tone(samples, 0.16f, 900, 1600, Wave.Noise, 0.2f, 6);
        break;
      case Sound.Spend:
        Tone(samples, 0.06f, 1319, 1319, Wave.Square, 0.2f, 10);
        Tone(samples, 0.12f, 880, 880, Wave.Square, 0.2f, 14);
        break;
      case Sound.Reward:
        // A sparkle climbing up
        foreach (float note in new[] { 784f, 988f, 1175f, 1568f })
          Tone(samples, 0.05f, note, note, Wave.Sine, 0.35f, 12);
        Tone(samples, 0.2f, 2093, 2093, Wave.Sine, 0.25f, 10);
        break;
      case Sound.Quest:
        // A short fanfare
        Tone(samples, 0.1f, 523, 523, Wave.Square, 0.2f, 6);
        Tone(samples, 0.1f, 523, 523, Wave.Square, 0.2f, 6);
        Tone(samples, 0.12f, 784, 784, Wave.Square, 0.2f, 6);
        Tone(samples, 0.4f, 1047, 1047, Wave.Triangle, 0.45f, 4);
        break;
      case Sound.Stun:
        // A ringing bonk
        Tone(samples, 0.05f, 300, 200, Wave.Noise, 0.45f, 30);
        Tone(samples, 0.3f, 1320, 1240, Wave.Sine, 0.3f, 10);
        break;
    }

    byte[] data = new byte[samples.Count * 2];
    for (int i = 0; i < samples.Count; i++)
    {
      short value = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
      data[i * 2] = (byte)(value & 0xff);
      data[i * 2 + 1] = (byte)((value >> 8) & 0xff);
    }
    return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = MixRate, Stereo = false, Data = data };
  }

  private enum Wave { Sine, Square, Triangle, Noise }

  // Appends one tone that slides from one frequency to another and fades out at the given rate
  private static void Tone(List<float> samples, float seconds, float fromHz, float toHz, Wave wave, float volume, float decay)
  {
    int count = (int)(seconds * MixRate);
    int attack = Math.Min(count, MixRate / 400);
    double phase = 0;
    for (int i = 0; i < count; i++)
    {
      float t = (float)i / count;
      phase += (fromHz + (toHz - fromHz) * t) / MixRate;
      float cycle = (float)(phase - Math.Floor(phase));
      float value = wave switch
      {
        Wave.Sine => Mathf.Sin(cycle * Mathf.Tau),
        Wave.Square => cycle < 0.5f ? 1f : -1f,
        Wave.Triangle => 1f - 4f * Mathf.Abs(cycle - 0.5f),
        // Noise mixed with the tone gives a hit its body
        _ => 0.6f * ((float)_rng.NextDouble() * 2f - 1f) + 0.4f * Mathf.Sin(cycle * Mathf.Tau),
      };
      float envelope = Mathf.Exp(-decay * t * seconds) * Mathf.Min(1f, (float)i / Math.Max(1, attack)) * (1f - Mathf.Pow(t, 8));
      samples.Add(value * volume * envelope);
    }
  }
}
