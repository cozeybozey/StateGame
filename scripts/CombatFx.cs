using Godot;
using System.Collections.Generic;
using System.Linq;

// Draws short-lived combat visuals: telegraph lines (unit is about to act),
// strike lines (unit acts) and fading highlights on the targeted cells.
// Everything is drawn procedurally with Line2D / Polygon2D and tweens.
public partial class CombatFx : Node2D
{
  public static CombatFx? Instance { get; private set; }

  // Real-time multiplier for fx durations. World sets it from the game speed (1 / sqrt(speed), clamped to 0.2..1.4).
  public float TimeScale = 1.0f;
  public float GameSpeed = 1.0f;

  // Above this many targets, draw a single line to the centroid instead of one per cell.
  private const int MaxIndividualLines = 3;

  private static readonly Color PlayerColor = GamePalette.Player.Lightened(0.25f);
  private static readonly Color EnemyColor = GamePalette.Enemy;
  private static readonly Color SupportColor = GamePalette.Support;
  private static readonly Color NeutralColor = GamePalette.Neutral;

  public override void _EnterTree()
  {
    Instance = this;
    ZIndex = 50;
  }

  public override void _ExitTree()
  {
    if (Instance == this)
      Instance = null;
  }

  // Color of an action depends on who it hits: own side = support (green),
  // other side = attacker's side color, empty cells only = neutral.
  public static Color GetActionColor(Unit source, List<Vector2I> targets, Unit[,] unitsGrid)
  {
    bool hitsEnemy = false;
    bool hitsFriend = false;
    foreach (Vector2I cell in targets)
    {
      if (!GlobalFunctions.IsCellInsideGrid(cell))
        continue;
      Unit target = unitsGrid[cell.X, cell.Y];
      if (target == null || target == source)
        continue;
      if (target.Side == source.Side)
        hitsFriend = true;
      else
        hitsEnemy = true;
    }

    if (hitsEnemy)
      return source.Side ? PlayerColor : EnemyColor;
    if (hitsFriend)
      return SupportColor;
    return NeutralColor;
  }

  public static Vector2 CellCenter(Vector2I cell)
  {
    return GlobalFunctions.CellToGlobalPosition(cell, 1, 1, Vector2I.Zero);
  }

  // Thin, dim preview while the unit winds up. It stays until the caller removes it with ClearTelegraph
  // (on strike or death), because a wind-up pauses while the same-tick queue is running.
  public Node2D ShowTelegraph(Unit source, List<Vector2I> targets, Color color, Unit[,]? unitsGrid)
  {
    return SpawnEffect(source, targets, color, unitsGrid, lineWidth: 1.5f, lineAlpha: 0.45f, cellAlpha: 0.12f, holdTime: null, fadeTime: 0f);
  }

  // The strikes of a burst are gone before the next one, so they show as separate shots
  public void ShowStrike(Unit source, List<Vector2I> targets, Color color, Unit[,]? unitsGrid, bool burst = false)
  {
    SpawnEffect(source, targets, color, unitsGrid, lineWidth: 3.0f, lineAlpha: 0.95f, cellAlpha: 0.35f, holdTime: burst ? 0.05f : 0.12f, fadeTime: burst ? 0.07f : 0.3f);
  }

  // Copy of a dying entity's sprite that shrinks and fades while moving by `drift`
  public void ShowDeath(Sprite2D sprite, Vector2 visualOffset, Vector2 drift)
  {
    Sprite2D ghost = new Sprite2D { Texture = sprite.Texture, Scale = sprite.Scale };
    AddChild(ghost);
    ghost.GlobalPosition = sprite.GlobalPosition + visualOffset;
    Tween tween = ghost.CreateTween().SetParallel();
    tween.TweenProperty(ghost, "scale", sprite.Scale * 0.3f, 0.35f * TimeScale).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Back);
    tween.TweenProperty(ghost, "modulate", new Color(1.6f, 0.5f, 0.4f, 0.0f), 0.35f * TimeScale);
    if (drift != Vector2.Zero)
      tween.TweenProperty(ghost, "global_position", ghost.GlobalPosition + drift, 0.2f * TimeScale).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
    tween.Chain().TweenCallback(Callable.From(ghost.QueueFree));
  }

  public void ClearTelegraph(Node2D? telegraph)
  {
    if (telegraph != null && IsInstanceValid(telegraph))
      telegraph.QueueFree();
  }

  // holdTime null = the effect stays until it is freed by the caller
  private Node2D SpawnEffect(Unit source, List<Vector2I> targets, Color color, Unit[,]? unitsGrid, float lineWidth, float lineAlpha, float cellAlpha, float? holdTime, float fadeTime)
  {
    Node2D root = new Node2D();
    AddChild(root);

    List<Vector2I> ownCells = source.GetOccupiedCells();
    List<Vector2I> otherCells = targets.Where(c => !ownCells.Contains(c) && GlobalFunctions.IsCellInsideGrid(c)).Distinct().ToList();

    // Highlight every targeted cell, grown to the whole unit standing on it (also for self-targets, so
    // self-buffs are visible): a fill per cell plus one outline around the outer edges of each group.
    HashSet<Vector2I> highlightCells = new();
    foreach (Vector2I cell in targets)
    {
      if (!GlobalFunctions.IsCellInsideGrid(cell))
        continue;
      highlightCells.Add(cell);
      Unit? unit = unitsGrid?[cell.X, cell.Y];
      if (unit != null && IsInstanceValid(unit))
        highlightCells.UnionWith(unit.GetOccupiedCells().Where(GlobalFunctions.IsCellInsideGrid));
    }

    float half = GlobalConstants.TileSize * 0.5f;
    foreach (Vector2I cell in highlightCells)
    {
      Vector2 c = CellCenter(cell);
      Polygon2D rect = new Polygon2D
      {
        Polygon = [c + new Vector2(-half, -half), c + new Vector2(half, -half), c + new Vector2(half, half), c + new Vector2(-half, half)],
        Color = new Color(color, cellAlpha)
      };
      root.AddChild(rect);
    }

    Vector2 tileSize = new Vector2(GlobalConstants.TileSize, GlobalConstants.TileSize);
    foreach (var edge in OverlayLayer.GetOutlineEdges(highlightCells, CellCenter, tileSize))
    {
      Line2D outline = new Line2D { Width = lineWidth * 0.75f, DefaultColor = new Color(color, lineAlpha) };
      outline.AddPoint(edge.Item1);
      outline.AddPoint(edge.Item2);
      root.AddChild(outline);
    }

    // Lines from the source to its targets
    Vector2 from = source.GlobalPosition;
    List<Vector2> ends = new();
    if (otherCells.Count > MaxIndividualLines)
    {
      Vector2 centroid = Vector2.Zero;
      foreach (Vector2I cell in otherCells)
        centroid += CellCenter(cell);
      ends.Add(centroid / otherCells.Count);
    }
    else
    {
      foreach (Vector2I cell in otherCells)
        ends.Add(CellCenter(cell));
    }

    foreach (Vector2 to in ends)
    {
      Line2D line = new Line2D
      {
        Width = lineWidth,
        DefaultColor = new Color(color, lineAlpha),
        BeginCapMode = Line2D.LineCapMode.Round,
        EndCapMode = Line2D.LineCapMode.Round,
      };
      line.AddPoint(from);
      line.AddPoint(to);
      root.AddChild(line);

      // Small dot at the impact end so direction is readable
      Polygon2D dot = new Polygon2D { Polygon = Circle(to, lineWidth * 1.4f), Color = new Color(color, lineAlpha) };
      root.AddChild(dot);
    }

    if (holdTime == null)
      return root;
    ShowProjectiles(from, ends, color);

    Tween tween = root.CreateTween();
    tween.TweenInterval(Mathf.Max(0.02f, holdTime.Value * TimeScale));
    tween.TweenProperty(root, "modulate:a", 0.0f, Mathf.Max(0.03f, fadeTime * TimeScale));
    tween.TweenCallback(Callable.From(root.QueueFree));

    return root;
  }

  private static Vector2[] Circle(Vector2 center, float radius, int segments = 10)
  {
    Vector2[] points = new Vector2[segments];
    for (int i = 0; i < segments; i++)
    {
      float a = Mathf.Tau * i / segments;
      points[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
    }
    return points;
  }

  public enum Burst { Hit, Heal, Buff, Debuff, Stun, Summon }

  // Small pixel particles on an entity, one look per kind of event:
  // sparks for a hit, rising plus signs for a heal, rising or sinking chevrons for a buff or debuff,
  // stars circling over the head for a stun and a ring of dust for a summon
  public void ShowBurst(Vector2 center, Burst kind)
  {
    float t = TimeScale;
    Node2D root = new Node2D();
    AddChild(root);
    float half = GlobalConstants.TileSize * 0.5f;
    switch (kind)
    {
      case Burst.Hit:
        for (int i = 0; i < 6; i++)
        {
          float a = Mathf.Tau * i / 6 + GD.Randf() * 0.6f;
          Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
          Polygon2D spark = Pixel(center, i % 2 == 0 ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.35f, 0.2f), 2);
          root.AddChild(spark);
          spark.CreateTween().TweenProperty(spark, "position", dir * (8 + GD.Randf() * 6), 0.22f * t).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        }
        break;
      case Burst.Heal:
      case Burst.Buff:
      case Burst.Debuff:
        for (int i = 0; i < 3; i++)
        {
          Vector2 start = center + new Vector2((i - 1) * 9, half * 0.3f - (i % 2) * 5);
          Color color = kind == Burst.Heal ? new Color(0.45f, 1f, 0.45f) : kind == Burst.Buff ? new Color(1f, 0.85f, 0.3f) : new Color(0.75f, 0.45f, 1f);
          Polygon2D sign = kind == Burst.Heal ? Plus(start, color) : Chevron(start, color, kind == Burst.Buff);
          root.AddChild(sign);
          Tween move = sign.CreateTween();
          move.TweenInterval(i * 0.05f * t);
          move.TweenProperty(sign, "position", new Vector2(0, kind == Burst.Debuff ? 10 : -14), 0.4f * t).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        }
        break;
      case Burst.Stun:
        for (int i = 0; i < 3; i++)
        {
          Polygon2D star = Plus(Vector2.Zero, new Color(1f, 0.95f, 0.4f), 1);
          root.AddChild(star);
          float offset = Mathf.Tau * i / 3;
          Vector2 orbit = center + new Vector2(0, -half + 2);
          star.CreateTween().TweenMethod(Callable.From<float>(a => star.Position = orbit + new Vector2(Mathf.Cos(a + offset) * 9, Mathf.Sin(a + offset) * 3)), 0f, Mathf.Tau, 0.7f * t);
        }
        break;
      case Burst.Summon:
        for (int i = 0; i < 10; i++)
        {
          float a = Mathf.Tau * i / 10;
          Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.5f);
          Polygon2D dust = Pixel(center + new Vector2(0, half * 0.6f), new Color(0.92f, 0.9f, 0.85f), 2);
          root.AddChild(dust);
          dust.CreateTween().TweenProperty(dust, "position", dir * half, 0.3f * t).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        }
        break;
    }
    Tween fade = root.CreateTween();
    fade.TweenInterval((kind == Burst.Stun ? 0.45f : 0.2f) * t);
    fade.TweenProperty(root, "modulate:a", 0.0f, 0.25f * t);
    fade.TweenCallback(Callable.From(root.QueueFree));
  }

  // A bright pip that flies from the source to each end of a strike, so shots read as travelling
  private void ShowProjectiles(Vector2 from, List<Vector2> ends, Color color)
  {
    foreach (Vector2 to in ends)
    {
      Polygon2D pip = Pixel(Vector2.Zero, color.Lightened(0.5f), 3);
      AddChild(pip);
      pip.Position = from;
      Tween tween = pip.CreateTween();
      tween.TweenProperty(pip, "position", to, 0.1f * TimeScale).SetTrans(Tween.TransitionType.Linear);
      tween.TweenCallback(Callable.From(pip.QueueFree));
    }
  }

  private static Polygon2D Pixel(Vector2 at, Color color, float size)
  {
    float h = size / 2;
    return new Polygon2D { Polygon = new[] { at + new Vector2(-h, -h), at + new Vector2(h, -h), at + new Vector2(h, h), at + new Vector2(-h, h) }, Color = color };
  }

  // A plus sign made of 2-pixel squares; unit scales its arm length
  private static Polygon2D Plus(Vector2 at, Color color, int unit = 2)
  {
    float a = unit, b = unit * 3;
    return new Polygon2D
    {
      Color = color,
      Polygon = new[] { at + new Vector2(-a, -b), at + new Vector2(a, -b), at + new Vector2(a, -a), at + new Vector2(b, -a), at + new Vector2(b, a), at + new Vector2(a, a),
        at + new Vector2(a, b), at + new Vector2(-a, b), at + new Vector2(-a, a), at + new Vector2(-b, a), at + new Vector2(-b, -a), at + new Vector2(-a, -a) },
    };
  }

  private static Polygon2D Chevron(Vector2 at, Color color, bool up)
  {
    float s = up ? 1 : -1;
    return new Polygon2D
    {
      Color = color,
      Polygon = new[] { at + new Vector2(-5, 3 * s), at + new Vector2(0, -2 * s), at + new Vector2(5, 3 * s), at + new Vector2(5, 6 * s), at + new Vector2(0, 1 * s), at + new Vector2(-5, 6 * s) },
    };
  }

  public void ClearAll()

  {
    foreach (Node child in GetChildren())
      child.QueueFree();
  }
}
