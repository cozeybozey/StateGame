using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;

// Looping chiptune tracks composed from a few rules when they are first needed, so the game ships no music files.
// Each track is a chord progression in a key and scale, with a bass line, an arpeggio, a lead melody and drums.
public static class Music
{
  private const int MixRate = 22050;
  private const int Bars = 16;
  private const int StepsPerBar = 16;
  private const float FadeSeconds = 1.2f;

  private enum Wave { Sine, Triangle, Square, Pulse, Saw }

  private static readonly int[] Major = [0, 2, 4, 5, 7, 9, 11];
  private static readonly int[] Minor = [0, 2, 3, 5, 7, 8, 10];
  private static readonly int[] Dorian = [0, 2, 3, 5, 7, 9, 10];
  private static readonly int[] Phrygian = [0, 1, 3, 5, 7, 8, 10];
  private static readonly int[] HarmonicMinor = [0, 2, 3, 5, 7, 8, 11];

  // Energy 0 is calm (no snare, slow arpeggio), 1 is a steady fight, 2 is driving
  private record Track(int Root, int[] Scale, int Bpm, int[] Chords, Wave Lead, Wave Arp, int Energy, int Seed);

  private static readonly Dictionary<string, Track> Tracks = new()
  {
    ["hub"] = new(60, Major, 92, [0, 5, 3, 4], Wave.Triangle, Wave.Sine, 0, 11),
    ["map"] = new(65, Major, 84, [0, 3, 5, 4], Wave.Sine, Wave.Triangle, 0, 23),
    ["earth"] = new(57, Dorian, 112, [0, 3, 6, 0], Wave.Pulse, Wave.Triangle, 1, 37),
    ["heaven"] = new(62, Major, 104, [0, 4, 5, 3], Wave.Sine, Wave.Triangle, 1, 41),
    ["future"] = new(64, Minor, 132, [0, 0, 5, 6], Wave.Square, Wave.Pulse, 2, 53),
    ["graveyard"] = new(62, HarmonicMinor, 96, [0, 3, 4, 0], Wave.Triangle, Wave.Pulse, 1, 67),
    ["hell"] = new(60, Phrygian, 140, [0, 1, 0, 6], Wave.Saw, Wave.Square, 2, 71),
    ["boss"] = new(59, Minor, 150, [0, 5, 6, 4], Wave.Square, Wave.Saw, 2, 83),
    ["keeper"] = new(61, HarmonicMinor, 128, [0, 5, 3, 4], Wave.Saw, Wave.Pulse, 2, 97),
  };

  // The fight track of each section, in section order
  public static readonly string[] SectionTracks = ["earth", "heaven", "future", "graveyard", "hell"];

  private static readonly Dictionary<string, AudioStreamWav> _streams = new();
  // Samples composed in the background at start, so starting a fight does not stall on it
  private static readonly ConcurrentDictionary<string, byte[]> _composed = new();
  private static AudioStreamPlayer? _current;
  private static string _playing = "";
  private static Node? _host;

  public static void Init(SceneTree tree)
  {
    if (_host != null && GodotObject.IsInstanceValid(_host))
      return;
    _host = new Node { Name = "Music" };
    tree.Root.CallDeferred(Node.MethodName.AddChild, _host);
    Task.Run(() =>
    {
      foreach ((string id, Track track) in Tracks)
        _composed.TryAdd(id, Compose(track));
    });
  }

  // Fades from the track that plays to this one; asking for the track already playing changes nothing
  public static void Play(string track)
  {
    if (_host == null || track == _playing || !Tracks.ContainsKey(track))
      return;
    _playing = track;

    if (!_streams.TryGetValue(track, out AudioStreamWav? stream))
    {
      if (!_composed.TryGetValue(track, out byte[]? data))
        data = Compose(Tracks[track]);
      stream = ToStream(data);
      _streams[track] = stream;
    }

    AudioStreamPlayer? old = _current;
    if (old != null)
      old.CreateTween().TweenProperty(old, "volume_db", -60f, FadeSeconds).Finished += old.QueueFree;

    _current = new AudioStreamPlayer { Stream = stream, Bus = Settings.MusicBus, VolumeDb = -60f, Autoplay = true };
    _host.AddChild(_current);
    _current.CreateTween().TweenProperty(_current, "volume_db", 0f, FadeSeconds);
  }

  private static byte[] Compose(Track track)
  {
    Random rng = new(track.Seed);
    Random noise = new(track.Seed + 1);
    int step = MixRate * 60 / track.Bpm / 4;
    float[] mix = new float[step * StepsPerBar * Bars];

    // The second half of the song moves the progression on by one chord and varies the melody
    int[] motifA = Melody(rng, track);
    int[] motifB = Melody(rng, track);

    for (int bar = 0; bar < Bars; bar++)
    {
      bool partB = bar >= 8 && bar < 12;
      int degree = track.Chords[(bar + (partB ? 1 : 0)) % track.Chords.Length];
      int[] chord = [Pitch(track, degree), Pitch(track, degree + 2), Pitch(track, degree + 4)];
      int barStart = bar * StepsPerBar * step;

      // Bass on the root, two octaves down
      int[] bassSteps = track.Energy == 0 ? [0, 8] : track.Energy == 1 ? [0, 6, 8, 14] : [0, 2, 4, 6, 8, 10, 12, 14];
      foreach (int s in bassSteps)
        Note(mix, barStart + s * step, step * (track.Energy == 0 ? 7 : 2), Hz(chord[0] - 24), Wave.Triangle, 0.32f, 3f);

      // Arpeggio up and down the chord
      int arpEvery = track.Energy == 0 ? 2 : 1;
      int[] arpOrder = [0, 1, 2, 1];
      for (int s = 0; s < StepsPerBar; s += arpEvery)
        Note(mix, barStart + s * step, step * arpEvery, Hz(chord[arpOrder[(s / arpEvery) % 4]]), track.Arp, 0.07f, 9f);

      // Lead: the motif covers two bars
      int[] motif = partB ? motifB : motifA;
      int offset = (bar % 2) * StepsPerBar;
      for (int s = 0; s < StepsPerBar; s++)
      {
        int pitch = motif[offset + s];
        if (pitch <= 0)
          continue;
        int length = 1;
        while (s + length < StepsPerBar && motif[offset + s + length] == -1)
          length++;
        Note(mix, barStart + s * step, step * length, Hz(pitch), track.Lead, 0.16f, 2.5f);
      }

      Drums(mix, barStart, step, track.Energy, noise);
    }

    return ToSamples(mix);
  }

  // Two bars of melody as one entry per step: a pitch, -1 to hold the note before, or 0 for rest
  private static int[] Melody(Random rng, Track track)
  {
    int[][] rhythms =
    [
      [1, 0, -1, 1, 1, -1, 1, 0, 1, -1, -1, -1, 1, 0, 1, 0],
      [1, -1, 1, -1, 1, 0, 1, 1, 1, -1, -1, 0, 1, -1, 1, 0],
      [1, -1, -1, 1, 0, 1, 1, -1, 1, -1, -1, 1, 0, 1, -1, -1],
      [1, 1, 1, 0, 1, 1, 1, 0, 1, -1, 1, -1, 1, -1, -1, -1],
    ];
    int[] melody = new int[StepsPerBar * 2];
    int index = 7 + rng.Next(3);
    for (int half = 0; half < 2; half++)
    {
      int[] rhythm = rhythms[rng.Next(track.Energy == 0 ? 2 : rhythms.Length)];
      for (int s = 0; s < StepsPerBar; s++)
      {
        int i = half * StepsPerBar + s;
        if (rhythm[s] != 1)
        {
          melody[i] = rhythm[s];
          continue;
        }
        // Small steps through the scale, kept within an octave and a half above the root
        index = Math.Clamp(index + rng.Next(-2, 3), 5, 15);
        melody[i] = Pitch(track, index) + 12;
      }
    }
    return melody;
  }

  private static void Drums(float[] mix, int barStart, int step, int energy, Random noise)
  {
    int[] kicks = energy == 2 ? [0, 4, 8, 12] : [0, 8];
    foreach (int s in kicks)
      Kick(mix, barStart + s * step);
    if (energy > 0)
    {
      Noise(mix, barStart + 4 * step, step * 2, 0.14f, 22f, noise);
      Noise(mix, barStart + 12 * step, step * 2, 0.14f, 22f, noise);
    }
    for (int s = energy == 0 ? 2 : 0; s < StepsPerBar; s += energy == 0 ? 4 : 2)
      Noise(mix, barStart + s * step, step / 2, energy == 0 ? 0.025f : 0.04f, 60f, noise);
  }

  private static int Pitch(Track track, int degree)
  {
    int octave = (int)Math.Floor(degree / 7.0);
    int inScale = ((degree % 7) + 7) % 7;
    return track.Root + track.Scale[inScale] + 12 * octave;
  }

  private static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

  // Adds one note, wrapping past the end so the loop has no seam
  private static void Note(float[] mix, int start, int length, float hz, Wave wave, float volume, float decay)
  {
    int attack = MixRate / 300;
    double phase = 0;
    for (int i = 0; i < length; i++)
    {
      phase += hz / MixRate;
      float cycle = (float)(phase - Math.Floor(phase));
      float value = wave switch
      {
        Wave.Sine => Mathf.Sin(cycle * Mathf.Tau),
        Wave.Triangle => 1f - 4f * Mathf.Abs(cycle - 0.5f),
        Wave.Square => cycle < 0.5f ? 0.7f : -0.7f,
        Wave.Pulse => cycle < 0.25f ? 0.6f : -0.6f,
        _ => (cycle * 2f - 1f) * 0.6f,
      };
      float t = (float)i / MixRate;
      float release = Mathf.Min(1f, (length - i) / (float)attack);
      float envelope = Mathf.Min(1f, (float)i / attack) * Mathf.Exp(-decay * t) * release;
      mix[(start + i) % mix.Length] += value * volume * envelope;
    }
  }

  private static void Kick(float[] mix, int start)
  {
    int length = MixRate / 8;
    double phase = 0;
    for (int i = 0; i < length; i++)
    {
      float t = (float)i / length;
      phase += (140f - 100f * t) / MixRate;
      mix[(start + i) % mix.Length] += Mathf.Sin((float)(phase * Math.Tau)) * 0.45f * (1f - t) * (1f - t);
    }
  }

  private static void Noise(float[] mix, int start, int length, float volume, float decay, Random noise)
  {
    for (int i = 0; i < length; i++)
    {
      float t = (float)i / MixRate;
      mix[(start + i) % mix.Length] += ((float)noise.NextDouble() * 2f - 1f) * volume * Mathf.Exp(-decay * t);
    }
  }

  private static byte[] ToSamples(float[] mix)
  {
    // A gentle low pass takes the edge off the square waves, then the mix is brought to a common level
    float smooth = 0, peak = 0.001f;
    for (int i = 0; i < mix.Length; i++)
    {
      smooth += (mix[i] - smooth) * 0.45f;
      mix[i] = smooth;
      peak = Mathf.Max(peak, Mathf.Abs(smooth));
    }
    byte[] data = new byte[mix.Length * 2];
    for (int i = 0; i < mix.Length; i++)
    {
      short value = (short)(Mathf.Clamp(mix[i] * 0.7f / peak, -1f, 1f) * short.MaxValue);
      data[i * 2] = (byte)(value & 0xff);
      data[i * 2 + 1] = (byte)((value >> 8) & 0xff);
    }
    return data;
  }

  private static AudioStreamWav ToStream(byte[] data)
  {
    return new AudioStreamWav
    {
      Format = AudioStreamWav.FormatEnum.Format16Bits,
      MixRate = MixRate,
      Stereo = false,
      Data = data,
      LoopMode = AudioStreamWav.LoopModeEnum.Forward,
      LoopBegin = 0,
      LoopEnd = data.Length / 2,
    };
  }
}
