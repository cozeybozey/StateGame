using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The battle and its result
public partial class World
{
  private void OnStartBattlePressed()
  {
    if (_board.GetBlockedUnitCells().Any())
    {
      _popup.ShowMessage("You have units placed on blocking terrain or blocking props. Please move those units before starting the level.", ("Okay", _popup.Close));
      return;
    }

    _playerUnitsBeforeBattle = _board.GetUnits(playerSide: true);
    _slotsAtStart = _board.Units.Where(u => u.Side).Sum(u => u.GetOccupiedCells().Count);
    _unitsAtStart = _board.Units.Where(u => u.Side).Select(u => u.Id).ToHashSet();
    _gridOverlay.SetInteractionLocked(true);
    ShowButtons(_pauseButton, _surrenderButton);
    _battle.Rules = _activeLevel.Rules;
    FightLog.Begin(_board.Units);
    _battle.Start();

    // Immediately win or lose when you or the enemy has no units
    if (_board.PlayerUnitsCount == 0)
      Lose();
    else if (_board.EnemyUnitsCount == 0)
      Win();
  }

  private void OnUnitRemoved(Unit unit)
  {
    if (!_battle.Playing)
      _stats.Forget(unit);
  }

  private void OnUnitDied()
  {
    if (_board.EnemyUnitsCount == 0)
      Win();
    else if (_board.PlayerUnitsCount == 0)
      Lose();
  }

  private void OnSurrenderPressed()
  {
    Lose();
  }

  // Keys for the bottom bar's buttons. Each works only while its button is shown and no window covers the game.
  public override void _UnhandledKeyInput(InputEvent @event)
  {
    if (@event is not InputEventKey { Pressed: true, Echo: false } key || key.CtrlPressed || key.AltPressed)
      return;
    if (_dimmer.Visible || GetNode<MainMenu>("CanvasLayer/Menus").IsOpen || _levelEditor.Visible)
      return;

    Button? button = key.Keycode switch
    {
      Key.Space => _startButton.Visible ? _startButton : _pauseButton.Visible ? _pauseButton : null,
      Key.M => _worldMapButton,
      Key.Q => _questsButton,
      Key.R => _relicsButton,
      _ => null,
    };
    if (button != null && button.IsVisibleInTree() && !button.Disabled)
    {
      button.EmitSignal(BaseButton.SignalName.Pressed);
      GetViewport().SetInputAsHandled();
      return;
    }

    // 1 to 7 pick the game speed
    int speed = (int)key.Keycode - (int)Key.Key1;
    if (speed >= 0 && speed < Speeds.Length && _speedButton.IsVisibleInTree())
    {
      OnSpeedSelected(speed);
      GetViewport().SetInputAsHandled();
    }
  }

  private void OnPausePressed()
  {
    _battle.Paused = !_battle.Paused;
    _pauseButton.Text = _battle.Paused ? "Resume" : "Pause";
  }

  private void OnSpeedSelected(long id)
  {
    float speed = Speeds[id];
    _battle.Speed = speed;
    Sfx.SetGameSpeed(speed);
    _speedButton.Text = "Speed: " + _speedButton.GetPopup().GetItemText((int)id);
    // Visual effects shrink with game speed, but not fully, so they stay visible at high speeds
    _combatFx.GameSpeed = speed;
    _combatFx.TimeScale = (float)Mathf.Clamp(1.0 / Mathf.Sqrt(speed), 0.2, 1.4);
  }

  private void EndBattle()
  {
    _battle.End();
    FightLog.End();
    ShowButtons();
    _stats.ShowStats();
  }

  // Coins a lost fight costs
  private const int LossCoins = 20;

  private void Lose()
  {
    if (!_battle.Running)
      return;

    EndBattle();
    Sfx.Play(Sound.Defeat);
    if (_testing)
    {
      _popup.ShowMessage("Defeat", ("Try again", Retry), ("Back to editor", EndTest));
      return;
    }

    int lost = Mathf.Min(LossCoins, Coins);
    UpdateCoins(-lost);
    string title = lost > 0 ? $"Defeat. You lose {lost} coins." : "Defeat";
    if (_activeLevel.Tournament && _tournamentDecks.Count(deck => !_tournamentWinners.Contains(deck)) > 1)
      _popup.ShowMessage(title, ("Try again", Retry), ("Other deck", () =>
      {
        LeaveLevel();
        ChooseRoundDeck();
      }));
    else
      _popup.ShowMessage(title, ("Try again", Retry));
  }

  private void Retry()
  {
    LeaveLevel(keepPlacement: true);
    SetUpLevel(keepPlacement: true);
  }

  private void Win()
  {
    if (!_battle.Running)
      return;

    EndBattle();
    Sfx.Play(Sound.Victory);

    if (_testing)
    {
      _popup.ShowMessage("Victory", ("Back to editor", EndTest), ("Fight again", Retry));
      return;
    }

    if ((_activeLevel.Gauntlet || _activeLevel.Tournament) && _gauntletIndex + 1 < _activeLevel.Units.Count)
    {
      ShowNextGauntletLevel();
      return;
    }

    if (_eventFight is var (eventPlace, eventOption) && _activeLevel.Id == eventPlace.Id + WorldGenerator.EventFightSuffix)
    {
      WinEventFight(eventPlace, eventOption);
      return;
    }

    if (_activeLevel.Id == WorldGenerator.KeeperId)
    {
      Quests.KeeperBeaten = true;
      LeaveLevel();
      EndingScreen.Open(_popup.GetParent().GetParent(), () => { });
      return;
    }

    int otherBossesDefeated = Map.Levels.Values.Count(l => l.Boss && l.Completed && l != _activeLevel);
    bool lastBoss = _activeLevel.Boss && !_activeLevel.Completed && otherBossesDefeated + 1 == BossesToWin;

    bool firstWin = !_activeLevel.Completed;
    int coins = firstWin ? _activeLevel.CoinsReward : _activeLevel.CoinsReward / 2;
    if (_activeLevel.Kind == LevelKind.Elite && firstWin)
    {
      UpdateCoins(coins);
      LevelInfo elite = _activeLevel;
      FinishPlace(elite);
      string eliteNews = QuestNews(elite, firstWin);
      if (eliteNews == "")
        OfferRelics(elite, () => LeaveLevel());
      else
        _popup.ShowMessage($"Victory! You get {coins} coins.{eliteNews}", ("Okay", () => OfferRelics(elite, () => LeaveLevel())));
      return;
    }

    if (_activeLevel.Kind == LevelKind.Fight || !firstWin)
    {
      if (_activeLevel.Tournament)
        EndTournament();
      UpdateCoins(coins);
      FinishPlace(_activeLevel);
      string news = QuestNews(_activeLevel, firstWin);
      _popup.ShowMessage($"Victory! You get {coins} coins.{news}", ("Okay", () => LeaveLevel()));
      return;
    }

    bool gainsSlot = WorldGenerator.IsGatekeeper(_activeLevel);
    string title = gainsSlot ? "Gatekeeper beaten! You gain a unit slot. Choose your reward" : "Victory! Choose your reward";
    if (lastBoss)
      title = $"All five bosses are beaten. The Keeper wants to see you in the hub.\n{title}";
    if (gainsSlot && Map.CountGatekeepersBeaten() == 0)
      title = $"The Scout opens in the hub.\n{title}";
    if (_activeLevel.Tournament)
      EndTournament();
    UpdateCoins(coins);
    FinishPlace(_activeLevel);
    string gateNews = QuestNews(_activeLevel, firstWin);
    Hints.Show("reward", "Rewards", "Choose one unit to keep. Units you lose in a fight are not gone: your collection stays the same, and you can try any fight again.");
    _popup.ShowRewards($"{title}{gateNews}", GetRewards(), reward =>
    {
      _decksHandler.AddUnit(reward);
      LeaveLevel();
    });
  }

  private void ShowNextGauntletLevel()
  {
    if (_activeLevel.Tournament)
    {
      ShowNextTournamentRound();
      return;
    }

    _gauntletIndex++;
    int levelsLeft = _activeLevel.Units.Count - _gauntletIndex;
    string levelText = levelsLeft > 1 ? "levels" : "level";
    _popup.ShowMessage($"You won level {_gauntletIndex} of the gauntlet.\n{levelsLeft} more {levelText} to go.", ("Next level", () =>
    {
      LeaveLevel();
      SetUpLevel();
    }));
  }

  // The deck that won is done for this tournament
  private void ShowNextTournamentRound()
  {
    _tournamentWinners.Add(_roundDeck);
    _gauntletIndex++;
    int rounds = _activeLevel.Units.Count;
    _popup.ShowMessage($"You won round {_gauntletIndex} of {rounds} with {_roundDeck}.", ("Next round", () =>
    {
      LeaveLevel();
      ChooseRoundDeck();
    }));
  }

  // Levels without fixed rewards offer 3 random units of the level
  private List<UnitInfo> GetRewards()
  {
    if (_activeLevel.Rewards.Count > 0)
      return _activeLevel.Rewards;

    List<UnitInfo> levelUnits = _board.LevelUnits;
    List<int> indices = new();
    while (indices.Count < Mathf.Min(3, levelUnits.Count))
    {
      int index = _rng.Next(0, levelUnits.Count);
      if (!indices.Contains(index))
        indices.Add(index);
    }
    return indices.Select(index => levelUnits[index]).ToList();
  }

  private void CompleteLevel()
  {
    _activeLevel.Completed = true;
    UpdateProgress();
    Map.ShowCompleted(_activeLevel);
  }

  public void UpdateCoins(int amount, bool silent = false)
  {
    Coins += amount;
    _coinsCounter.Text = Coins.ToString();
    // The starting coins come in before the world is ready, so they are silent too
    if (amount != 0 && !silent && IsNodeReady())
      Sfx.Play(amount > 0 ? Sound.Coin : Sound.Spend);
  }
}
