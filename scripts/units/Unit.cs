using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static Godot.TextServer;

public partial class Unit : GridEntity
{
  public bool SwitchedSides = false;
  public bool Stunned = false;
  public bool ExtraTurn = false;
  public UnitInfo StartUnitInfo = null!;

  // Turn processing variables
  private int _turn = 0;
  private int _telegraphTicksLeft = 0;  // > 0 while winding up an action
  private Node2D? _telegraph = null;
  private Color _actionColor = Colors.White;

  protected List<Unit> _units = null!;
  protected List<Unit> _removedUnits = null!;
  protected Unit[,] _unitsGrid = null!;
  protected Terrain[,] _terrainGrid = null!;
  protected Prop[,] _propsGrid = null!;
  protected List<Vector2I> _selectedTargets = null!;
  protected List<Vector2I> _activeUnitCells = null!;

  protected OverlayLayer _activeUnitsLayer = null!;
  protected OverlayLayer _targetedCellsLayer = null!;

  private TextureProgressBar _actionBar = null!;
  protected override bool Idles => true;
  public int ActionProgress = 0;

  public void Initialize(UnitInfo unitInfo, bool side, Vector2I startCell, bool placed = false)
	{
    Damageable = true;
    Movable = true;
    Blocking = true;

		Id = unitInfo.Id;
		DisplayName = unitInfo.Name;
		ScenePath = unitInfo.ScenePath;
		MaxHealth = unitInfo.Health;
		Health = unitInfo.Health;
		Damage = unitInfo.Damage;
		Armor = unitInfo.Armor;
		Speed = unitInfo.Speed;
		OccupiedCells = unitInfo.OccupiedCells;
		Texture = unitInfo.Texture;
		Cost = unitInfo.Cost;
		Description = unitInfo.Description;
		Rarity = unitInfo.Rarity;
    Types = unitInfo.Types;
    Stage = unitInfo.Stage;
		Side = side;
		StartCell = startCell;
		StartUnitInfo = unitInfo;
    _placed = placed;

    // Action bar (the "Cooldown" node in the scene): fills by Speed every tick, the unit acts when it is full.
    // Every unit, also ones spawned mid-battle, starts with an empty bar.
    _actionBar = GetNode<TextureProgressBar>("Cooldown");
    _actionBar.MaxValue = GlobalConstants.ActionBarSize;
    _actionBar.Visible = Speed > 0;
    ResetActionBar();
    if (unitInfo.Upgraded)
      ShowUpgradeBadge();
  }

  // A small gold star in the unit's top-right corner
  private void ShowUpgradeBadge()
  {
    Vector2 corner = new Vector2(GetPixelSize().X / 2 - 7, -GetPixelSize().Y / 2 + 7);
    Vector2[] points = new Vector2[10];
    for (int i = 0; i < points.Length; i++)
      points[i] = corner + Vector2.FromAngle(-Mathf.Pi / 2 + i * Mathf.Pi / 5) * (i % 2 == 0 ? 6 : 2.6f);
    AddChild(new Polygon2D { Polygon = points, Color = GamePalette.Gold, ZIndex = 20 });
  }

  // The action bar mirrors the health bar along the bottom edge
  public override void LayoutBars()
  {
    base.LayoutBars();
    PlaceBar(_actionBar, bottom: true);
  }

  protected override void UpdateHealthBar()
  {
    _healthBar.Value = Health;
    _healthBar.TintProgress = GamePalette.Support;
  }

  public bool IsTelegraphing => _telegraphTicksLeft > 0;

  // Move only if the destination is still free. Targets are picked when the wind-up starts, so another
  // unit may have moved into the cell in the meantime (two units can never share a cell).
  protected bool TryMoveToCell(Vector2I cell)
  {
    if (!GlobalFunctions.CanMoveToCell(this, cell, _unitsGrid, _terrainGrid, _propsGrid))
      return false;
    MoveToCell(cell, true);
    return true;
  }

  // Adds a unit to the battle. The cell was picked when the wind-up started, so it can be taken by now:
  // the unit then appears on another free cell of its side, or not at all when it has to be on this one.
  public void Summon(UnitInfo info, bool side, Vector2I cell, string text = "Created", bool onlyHere = false)
  {
    bool free = info.OccupiedCells.Select(offset => cell + offset).All(c => GlobalFunctions.IsCellInsideGrid(c)
      && _unitsGrid[c.X, c.Y] == null
      && !(_terrainGrid[c.X, c.Y]?.Blocking ?? false)
      && !(_propsGrid[c.X, c.Y]?.Blocking ?? false));
    if (!free)
    {
      Vector2I? other = onlyHere ? null : GlobalFunctions.GetRandomGridEntitySpawnLocation(_unitsGrid, _terrainGrid, _propsGrid, info.OccupiedCells, side);
      if (other == null)
        return;
      cell = other.Value;
    }

    Unit unit = GD.Load<PackedScene>(info.ScenePath).Instantiate<Unit>();
    unit.Initialize(info, side, cell);
    unit.SetPlayData(_unitsGrid, _terrainGrid, _propsGrid, _units, _removedUnits, _activeUnitsLayer, _targetedCellsLayer);
    GetTree().CurrentScene.GetNode("Units").AddChild(unit);
    unit.SpawnFloatingText(text, Colors.Green);
  }

  public void ResetActionBar()
  {
    _telegraphTicksLeft = 0;
    ActionProgress = 0;
    if (_actionBar != null)
      _actionBar.Value = 0;
  }

  // Number of ticks from now until this unit's k-th next action (k = 1 is the next one), assuming its speed stays the same.
  // Mirrors SimTick: the bar gains Speed per tick and the unit acts on the tick it reaches a multiple of ActionBarSize.
  public int TicksUntilAction(int k)
  {
    if (Speed <= 0)
      return int.MaxValue;
    long needed = (long)k * GlobalConstants.ActionBarSize - ActionProgress;
    if (needed <= 0)
      return 1;
    return (int)((needed + Speed - 1) / Speed);
  }

  // Fill (or drain) the action bar, e.g. "this ally acts sooner". Amount is in action bar points.
  public void ChangeActionProgress(int amount, string text)
  {
    if (_dead)
      return;
    ActionProgress = Mathf.Clamp(ActionProgress + amount, 0, GlobalConstants.ActionBarSize);
    if (_actionBar != null)
      _actionBar.Value = ActionProgress;
    SpawnFloatingText(text, amount >= 0 ? Colors.Yellow : Colors.Red);
    PlayBuffSound(amount >= 0);
    if (amount > 0)
      OnBuffed();
  }

  private bool _speedFromBuff = false;

  protected override void OnBuffed()
  {
    // The speed gained here is a buff as well, but does not give more speed
    int speed = Relics.SpeedFromBuff(this);
    if (_speedFromBuff || speed == 0)
      return;
    _speedFromBuff = true;
    ChangeSpeed(speed);
    _speedFromBuff = false;
  }

  // Badge in the unit's top-left corner showing its place in the turn order (placement phase only)
  private TurnBadge? _turnBadge = null;

  public void ShowTurnOrder(int? order)
  {
    if (order == null)
    {
      if (_turnBadge != null)
        _turnBadge.Visible = false;
      return;
    }

    if (_turnBadge == null)
    {
      _turnBadge = new TurnBadge { ZIndex = 20 };
      AddChild(_turnBadge);
    }

    // Centered near the top-left corner of the unit's cells (the unit's position is the center of its cells)
    _turnBadge.Position = -GetPixelSize() / 2 + new Vector2(4, 4);
    _turnBadge.Show(order.Value, Side);
  }

  public void SetPlayData(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> removedUnits, OverlayLayer activeUnitsLayer, OverlayLayer targetedCellsLayer)
  {
    _unitsGrid = unitsGrid;
    _terrainGrid = terrainGrid;
    _propsGrid = propsGrid;
    _units = units;
    _removedUnits = removedUnits;
    _activeUnitsLayer = activeUnitsLayer;
    _targetedCellsLayer = targetedCellsLayer;
  }

  // World drives a unit each simulation tick with FillActionBar and AdvanceTelegraph, then starts
  // actions of ready units with TryStartAction (see World.SimTick for the same-tick queue).

  // The bar keeps filling while winding up, so a unit's action rate is exactly its speed.
  // Capped at two full bars so a unit can never bank many actions.
  public void FillActionBar()
  {
    if (_dead)
      return;
    ActionProgress = Mathf.Min(ActionProgress + Mathf.Max(0, Speed), 2 * GlobalConstants.ActionBarSize);
    UpdateActionBar();
  }

  // Count down the wind-up and strike when it reaches zero
  public void AdvanceTelegraph()
  {
    if (_dead || _telegraphTicksLeft <= 0)
      return;
    _telegraphTicksLeft--;
    if (_telegraphTicksLeft > 0)
      return;

    if (!_movedThisAction && MoveBeforeStrike())
    {
      // Travel first, with the wind-up shown from the new cell, and strike on arrival
      _movedThisAction = true;
      _telegraphTicksLeft = GlobalConstants.MoveTicks;
      CombatFx.Instance?.ClearTelegraph(_telegraph);
      _telegraph = CombatFx.Instance?.ShowTelegraph(this, _selectedTargets, _actionColor, _unitsGrid);
    }
    else
      Strike();
  }

  // Cell this action moves to before striking, set by GetTargets of units that jump at their target
  protected Vector2I? _moveTarget = null;

  // Whether this action attacks a prop that hides every enemy
  private bool _attacksObstacle = false;
  private bool _movedThisAction = false;

  // If another unit took the destination during the wind-up, pick a new spot and target. Returns whether the unit moved.
  private bool MoveBeforeStrike()
  {
    if (_moveTarget == null || _moveTarget == OccupiedMainCell)
      return false;

    if (!TryMoveToCell(_moveTarget.Value))
    {
      _moveTarget = null;
      _selectedTargets = GetTargets(_unitsGrid, _terrainGrid, _propsGrid, _units, _removedUnits);
      if (_moveTarget == null || _moveTarget == OccupiedMainCell || !TryMoveToCell(_moveTarget.Value))
        return false;
    }
    return true;
  }

  public bool IsReady => !_dead && _telegraphTicksLeft <= 0 && Speed > 0 && ActionProgress >= GlobalConstants.ActionBarSize;

  // Spend a full bar and start the action (a wind-up, or an immediate action when there are no targets).
  // A stunned unit spends the bar without acting.
  public void TryStartAction()
  {
    if (!_dead && CanAct())
      BeginAction();
    UpdateActionBar();
  }

  private void UpdateActionBar()
  {
    if (_actionBar != null && IsInstanceValid(_actionBar))
      _actionBar.Value = ActionProgress;
  }

  // Pick targets and show a telegraph; the actual action happens TelegraphTicks later
  private void BeginAction()
  {
    _moveTarget = null;
    _movedThisAction = false;
    _attacksObstacle = false;
    _hitsLeft = HitsPerAttack;
    _selectedTargets = GetTargets(_unitsGrid, _terrainGrid, _propsGrid, _units, _removedUnits);
    PulseActionBar();

    if (_selectedTargets.Count == 0)
    {
      // Nothing to telegraph, act immediately
      Sfx.Play(Sound.Cast, -8);
      Act(_selectedTargets, _unitsGrid, _terrainGrid, _propsGrid, _units, _removedUnits);
      AfterAct();
      return;
    }

    _actionColor = CombatFx.GetActionColor(this, _selectedTargets, _unitsGrid);
    _telegraph = CombatFx.Instance?.ShowTelegraph(this, _selectedTargets, _actionColor, _unitsGrid);
    _telegraphTicksLeft = GlobalConstants.TelegraphTicks;
  }

  private void Strike()
  {
    CombatFx? fx = CombatFx.Instance;
    fx?.ClearTelegraph(_telegraph);
    _telegraph = null;

    // Collect target units before acting, so reactions also play on units that die from this action
    List<Unit> targetUnits = new();
    foreach (Vector2I cell in _selectedTargets)
    {
      if (!GlobalFunctions.IsCellInsideGrid(cell))
        continue;
      Unit target = _unitsGrid[cell.X, cell.Y];
      if (target != null && target != this && !targetUnits.Contains(target))
        targetUnits.Add(target);
    }

    fx?.ShowStrike(this, _selectedTargets, _actionColor, _unitsGrid, burst: HitsPerAttack > 1);
    PlayLunge(_selectedTargets);
    if (_attacksObstacle || targetUnits.Any(u => u.Side != Side))
      Sfx.Play(AttackSounds.GetValueOrDefault(Id, Sound.Attack), -8);
    else
      Sfx.Play(Sound.Cast, -8);

    // A jump that found its spot taken can leave the strike without targets
    Vector2I firstCell = _selectedTargets.Count > 0 ? _selectedTargets[0] : new Vector2I(-1, -1);
    Unit? burstUnit = GlobalFunctions.IsCellInsideGrid(firstCell) ? _unitsGrid[firstCell.X, firstCell.Y] : null;
    Vector2I burstOffset = burstUnit != null ? firstCell - burstUnit.OccupiedMainCell : Vector2I.Zero;
    _hitsLeft--;

    if (_attacksObstacle)
      AttackObstacle(_selectedTargets[0]);
    else
      Act(_selectedTargets, _unitsGrid, _terrainGrid, _propsGrid, _units, _removedUnits);

    foreach (Unit target in targetUnits)
    {
      if (!IsInstanceValid(target))
        continue;
      if (target.Side == Side)
        target.PlaySupportReaction();
      else
        target.PlayHitReaction(GlobalPosition);
    }

    if (_hitsLeft > 0 && !_dead && AimNextHit(burstUnit, firstCell, burstOffset))
      _telegraphTicksLeft = GlobalConstants.BurstTicks;
    else
      AfterAct();
  }

  // Keeps a burst on the same unit, also when it moved, or on the same prop. Returns false when the target is gone.
  private bool AimNextHit(Unit? unit, Vector2I cell, Vector2I offset)
  {
    if (unit != null)
    {
      if (!IsInstanceValid(unit) || unit._dead || !_units.Contains(unit))
        return false;
      _selectedTargets = [unit.OccupiedMainCell + offset];
      return true;
    }
    if (!GlobalFunctions.IsCellInsideGrid(cell))
      return false;
    Prop prop = _propsGrid[cell.X, cell.Y];
    return prop != null && IsInstanceValid(prop) && prop.Health > 0;
  }

  // Standing on consecrated ground lowers the damage of every hit by 1
  protected override int DamageReduction()
  {
    if (_terrainGrid == null)
      return 0;
    return GetOccupiedCells().Any(c => GlobalFunctions.IsCellInsideGrid(c) && _terrainGrid[c.X, c.Y] is Terrain t && GodotObject.IsInstanceValid(t) && t.Id == "consecrated_ground") ? 1 : 0;
  }

  // Number of times an attack on a single target hits. The hits are separate strikes, BurstTicks apart.
  protected virtual int HitsPerAttack => 1;
  private int _hitsLeft = 0;

  // Always does at least 1 damage per hit, so every unit can break through
  private void AttackObstacle(Vector2I cell)
  {
    Prop obstacle = _propsGrid[cell.X, cell.Y];
    if (obstacle != null && IsInstanceValid(obstacle))
      obstacle.ChangeHealth(-Mathf.Max(Damage, obstacle.Armor + 1), this);
  }

  private void AfterAct()
  {
    // Reset units side to original side after acting
    if (SwitchedSides)
      SwitchSides();
  }

  private void PlayLunge(List<Vector2I> targets)
  {
    List<Vector2I> ownCells = GetOccupiedCells();
    Vector2? targetPos = null;
    foreach (Vector2I cell in targets)
    {
      if (!ownCells.Contains(cell))
      {
        targetPos = CombatFx.CellCenter(cell);
        break;
      }
    }
    if (targetPos == null)
    {
      PlaySupportReaction();  // Self-targeted: small pulse instead of a lunge
      return;
    }

    Vector2 dir = (targetPos.Value - GlobalPosition).Normalized();
    float t = FxTimeScale();
    Tween tween = RestartSpriteTween();
    tween.TweenProperty(_sprite, "position", dir * 7.0f, 0.06f * t).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
    tween.TweenProperty(_sprite, "position", Vector2.Zero, 0.14f * t).SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
  }

  private void PulseActionBar()
  {
    if (_actionBar == null || !IsInstanceValid(_actionBar))
      return;
    float t = FxTimeScale();
    _actionBar.PivotOffset = _actionBar.Size / 2;
    Tween tween = _actionBar.CreateTween();
    tween.TweenProperty(_actionBar, "modulate", new Color(2.5f, 2.5f, 2.5f), 0.04f * t);
    tween.Parallel().TweenProperty(_actionBar, "scale", new Vector2(1.15f, 2.2f), 0.04f * t);
    tween.TweenProperty(_actionBar, "modulate", Colors.White, 0.2f * t);
    tween.Parallel().TweenProperty(_actionBar, "scale", Vector2.One, 0.2f * t);
  }

  // Find closest unit that obeys certain clauses. These clauses are defined by the optional predicate.
  // Think of only finding friendly units, or only finding other units of the same type.
  protected Tuple<Unit, Vector2I>? GetClosestUnit(List<Unit> units, Func<Unit, bool>? predicate = null)
  {
    Vector2I? closestCell = null;
    float closestDist = float.MaxValue;
    Unit? closestUnit = null;

    if (units == null || units.Count == 0)
      return null;

    foreach (Unit unit in units)
    {
      if (unit == null || unit == this)
        continue;

      // Check predicate and continue if it does not hold
      if (predicate != null && !predicate(unit))
        continue;

      // Find the minimum distance between any pair of occupied cells
      foreach (Vector2I myCell in GetOccupiedCells())
      {
        foreach (Vector2I theirCell in unit.GetOccupiedCells())
        {
          float dist = myCell.DistanceTo(theirCell);
          if (dist < closestDist)
          {
            closestDist = dist;
            closestCell = theirCell;
            closestUnit = unit;
          }
        }
      }
    }

    if (closestCell.HasValue && closestUnit != null)
      return new Tuple<Unit, Vector2I>(closestUnit, closestCell.Value);
    else
      return null;
  }

  // Find farthest unit that obeys certain clauses. These clauses are defined by the optional predicate.
  // Think of only finding friendly units, or only finding other units of the same type.
  protected Tuple<Unit, Vector2I>? GetFarthestUnit(List<Unit> units, Func<Unit, bool>? predicate = null)
  {
    Vector2I? farthestCell = null;
    float farthestDist = float.MinValue;
    Unit? farthestUnit = null;

    if (units == null || units.Count == 0)
      return null;

    foreach (Unit unit in units)
    {
      if (unit == null || unit == this)
        continue;

      // Check predicate and continue if it does not hold
      if (predicate != null && !predicate(unit))
        continue;

      // Find the minimum distance between any pair of occupied cells
      foreach (Vector2I myCell in GetOccupiedCells())
      {
        foreach (Vector2I theirCell in unit.GetOccupiedCells())
        {
          float dist = myCell.DistanceTo(theirCell);
          if (dist > farthestDist)
          {
            farthestDist = dist;
            farthestCell = theirCell;
            farthestUnit = unit;
          }
        }
      }
    }

    if (farthestCell.HasValue && farthestUnit != null)
      return new Tuple<Unit, Vector2I>(farthestUnit, farthestCell.Value);
    else
      return null;
  }

  public UnitInfo GetInfo()
	{
    // The current stats, with everything else of the unit it started as
		return new UnitInfo(Id, DisplayName, Texture, ScenePath, OccupiedCells, Cost, MaxHealth, 
			Health, Damage, Armor, Speed, Description, Rarity, Types, Stage)
    {
      Targeting = StartUnitInfo.Targeting,
      ScorePlacement = StartUnitInfo.ScorePlacement,
      Upgraded = StartUnitInfo.Upgraded,
    };
	}

  public UnitInfo GetStartInfo()
  {
		return StartUnitInfo;
  }

  public override bool CanAct()
	{
    // Act when the action bar is full; the overflow carries over so the action rate matches Speed exactly
    if (ActionProgress < GlobalConstants.ActionBarSize)
      return false;
    ActionProgress -= GlobalConstants.ActionBarSize;

    if (Stunned)
    {
      SpawnFloatingText("Stunned", Colors.Red);
      Stunned = false;
      return false;
    }
    
    return true;
  }

  public override void Act(List<Vector2I> targets, Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
	{
		foreach (Vector2I target in targets)
		{
			Unit targetUnit = unitsGrid[target.X, target.Y];
			if (targetUnit != null)
			{
				targetUnit.ChangeHealth(-Damage, this);
      }

      Prop targetProp = propsGrid[target.X, target.Y];
      if (targetProp != null)
      {
        targetProp.ChangeHealth(-Damage, this);
      }
    }
  }

	public override List<Vector2I> GetTargets(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
	{
    return SelectTarget(LineOfSight.FindClosest(GetOccupiedCells(), Side, units, terrainGrid, propsGrid));
  }

  protected List<Vector2I> SelectTarget(LineOfSight.Target? target)
  {
    if (target == null)
      return [];
    _attacksObstacle = target.Obstacle;
    return [target.Cell];
  }

  public override void TurnEnd(Unit[,] unitsGrid, Terrain[,] terrainGrid, Prop[,] propsGrid, List<Unit> units, List<Unit> deadUnits)
  {
    _turn++;    
  }

  // Units with base speed 0 are passive: they never act, so speed changes do not apply to them
  public override void ChangeSpeed(int amount)
  {
    if (StartUnitInfo.Speed > 0)
      base.ChangeSpeed(amount);
  }

  public override void Die()
  {
    base.Die();
    _actionBar.Visible = false;
    _telegraphTicksLeft = 0;
    CombatFx.Instance?.ClearTelegraph(_telegraph);
    _telegraph = null;
  }

  public void SwitchSides()
  {
    SwitchedSides = !SwitchedSides;
    Side = !Side;
    UpdateHealthBar();
    SpawnFloatingText("Switched sides", Colors.Red);
    FightLog.Add($"{DisplayName} switched sides and now fights for {(Side ? "you" : "the enemy")}");
    if (SwitchedSides)
      PlayBuffSound(false);
    _globalSignals.EmitSignal(GlobalSignals.SignalName.SideChanged, this);
  }

  // How a unit's attack sounds when it is not a plain melee strike
  private static readonly Dictionary<string, Sound> AttackSounds = new()
  {
    ["archer"] = Sound.Arrow, ["sniper"] = Sound.Arrow, ["cherub"] = Sound.Arrow,
    ["laser"] = Sound.Laser, ["turret"] = Sound.Laser, ["golden_turret"] = Sound.Laser, ["drone"] = Sound.Laser,
    ["bomber"] = Sound.Explosion, ["cluster"] = Sound.Explosion, ["apocalypse"] = Sound.Explosion, ["nuke"] = Sound.Explosion,
    ["fire_elemental"] = Sound.Fire, ["pyromancer"] = Sound.Fire, ["fire_enthusiast"] = Sound.Fire, ["hellhound"] = Sound.Fire,
    ["imp"] = Sound.Fire, ["archdemon"] = Sound.Fire, ["lucifer"] = Sound.Fire,
  };

  public void Stun()
  {
    Stunned = true;
    SpawnFloatingText("Stunned", Colors.Red);
    FightLog.Add($"{FightLog.Name(this)} was stunned");
    Sfx.Play(Sound.Stun, -8);
    CombatFx.Instance?.ShowBurst(GlobalPosition, CombatFx.Burst.Stun);
  }

  public override void Remove()
  {
    if (!_dead && IsInstanceValid(this))
      _globalSignals.EmitSignal(GlobalSignals.SignalName.UnitRemoved, this);
    QueueFree();
  }

  public float GetHealthPercentage()
  {
    return (float)Health / MaxHealth;
  }

  public static int ScorePlacement(Vector2I pos, UnitInfo unitInfo, UnitInfo[,] unitsGrid, TerrainInfo[,] terrainGrid, PropInfo[,] propsGrid)
  {
    int score = 0;

    // Everything but the first 3 rows return score of 3,
    // This is to ensure tanky units are only placed in front.
    if (pos.Y <= GlobalConstants.GridSize.Y * 0.5f - 3)
      score += 3;

    return score + GlobalFunctions.StandardUnitScorePlacement(pos, unitInfo, unitsGrid, terrainGrid, propsGrid);
  }
}
