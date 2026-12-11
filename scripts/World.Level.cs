using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Entering a level, and tournaments
public partial class World
{
  private void EnterLevel(LevelInfo level)
  {
    Map.Close();
    _decksHandler.Show();
    _levelInfo.Hide();
    _activeLevel = level;
    Music.Play(level.Id == WorldGenerator.KeeperId ? "keeper" : level.Boss ? "boss" : Music.SectionTracks[Math.Clamp(level.LevelSection, 0, Music.SectionTracks.Length - 1)]);
    _gauntletIndex = 0;
    if (level.Tournament)
      ChooseRoundDeck();
    else
      SetUpLevel();
    if (level.Kind == LevelKind.Elite)
      Hints.Show("elite", "Elite fights", "Elites are tougher than normal fights and have a rule that helps the enemy, shown in the level info. Beating one wins you a relic.");
    if (level.HasBattle)
      Hints.Show("fight_place", "Place your army", "Drag units from the Units list on the right onto the lower half of the board. Each unit takes up unit slots; how many you have left is in the bottom left.");
  }

  // The first fight teaches turn order and starting the battle as units are placed
  private void OnGridEntitySpawned(GridEntity entity, bool playing)
  {
    if (playing || !_inLevel || _battle.Running || entity is not Unit unit || !unit.Side || !Hints.WasSeen("fight_place"))
      return;
    Hints.Show("fight_order", "Turn order", "The numbers on the units and the row of icons above the board show who acts next. Faster units act more often. Click any unit to see its stats and what it does.");
    if (Hints.WasSeen("fight_order"))
      Hints.Show("fight_start", "Start the battle", "Press Start battle when you are ready. Once the fight starts you only watch: where you put each unit decides who wins. You can change the speed in the bottom bar.");
  }

  // ---- Tournament

  // Asks for one deck per round, one at a time. Only decks that share no units with the decks submitted so far can be picked.
  private void SubmitTournamentDecks(LevelInfo level, List<string> submitted)
  {
    int rounds = level.Units.Count;
    if (submitted.Count == rounds)
    {
      _tournamentDecks = submitted;
      _tournamentWinners.Clear();
      _deckBeforeTournament = _decksHandler.SelectedDeck;
      _popup.Close();
      EnterLevel(level);
      return;
    }

    List<string> options = _decksHandler.Decks.Keys
      .Where(deck => !submitted.Contains(deck) && !_decksHandler.IsEmpty(deck) && _decksHandler.AreSeparate(submitted.Append(deck)))
      .ToList();
    if (options.Count == 0)
    {
      string text = submitted.Count == 0 ? "You have no decks with units yet." : "None of your other decks can be added without using a unit twice.";
      _popup.ShowMessage($"{text}\nThis tournament needs {rounds} decks that do not share units. Make them on the deck screen first.", ("Okay", CancelTournament));
      return;
    }

    string chosen = submitted.Count == 0 ? "" : $"\nSubmitted: {string.Join(", ", submitted)}";
    (string, Action)[] buttons = options
      .Select(deck => (deck, (Action)(() => SubmitTournamentDecks(level, submitted.Append(deck).ToList()))))
      .Append(("Cancel", CancelTournament))
      .ToArray();
    _popup.ShowMessage($"Submit deck {submitted.Count + 1} of {rounds} for this tournament.\nSubmitted decks cannot share units.{chosen}", buttons);
  }

  private void CancelTournament()
  {
    _popup.Close();
    OpenMap();
  }

  // Every round, one of the submitted decks that has not won yet is picked
  private void ChooseRoundDeck()
  {
    int rounds = _activeLevel.Units.Count;
    (string, Action)[] buttons = _tournamentDecks
      .Where(deck => !_tournamentWinners.Contains(deck))
      .Select(deck => (deck, (Action)(() => PlayRound(deck))))
      .ToArray();
    _popup.ShowMessage($"Round {_gauntletIndex + 1} of {rounds}. Which deck fights this round?\nEvery deck can win one round.", buttons);
  }

  private void PlayRound(string deck)
  {
    _popup.Close();
    _roundDeck = deck;
    _decksHandler.SwitchDeck(deck);
    SetUpLevel();
  }

  // Goes back to the deck that was selected before the tournament
  private void EndTournament()
  {
    if (_deckBeforeTournament != null && _decksHandler.Decks.ContainsKey(_deckBeforeTournament))
      _decksHandler.SelectDeck(_deckBeforeTournament);
    _deckBeforeTournament = null;
  }

  // With keepPlacement, the player's units from before the last battle are already on the board
  private void SetUpLevel(bool keepPlacement = false)
  {
    _inLevel = true;
    if (!keepPlacement)
      _decksHandler.LoadBeforeLevel();
    _board.SpawnLevel(_activeLevel.Terrains[_gauntletIndex], _activeLevel.Props[_gauntletIndex], _activeLevel.Units[_gauntletIndex]);
    if (!_testing)
      Effects.ApplySetup(_board);
    Relics.ApplySetup(_board, $"{_activeLevel.Id} {_gauntletIndex}");
    ShowButtons(_startButton, _quitButton);
  }

  // Clear the board and go back to the deck, or to the player's placement from before the last battle
  private void LeaveLevel(bool keepPlacement = false)
  {
    _inLevel = false;
    Music.Play("hub");
    _battle.Stop();
    _board.Clear();
    _combatFx.ClearAll();
    _popup.Close();
    _stats.Reset();
    _activeUnitLayer.Clear();
    _targetedCellsLayer.Clear();

    if (keepPlacement)
      _decksHandler.ReloadAfterLevel(_playerUnitsBeforeBattle);
    else
      _decksHandler.LoadAfterLevel();

    _gridOverlay.SetInteractionLocked(false);
    ShowButtons(_worldMapButton);
    if (!_testing)
      Autosave?.Invoke();
  }

  private void ShowButtons(params Button[] visible)
  {
    foreach (Button button in new[] { _worldMapButton, _startButton, _quitButton, _pauseButton, _surrenderButton })
      button.Visible = visible.Contains(button);
  }

  private void OnQuitLevelPressed()
  {
    if (_testing)
      EndTest();
    else
    {
      EndTournament();
      LeaveLevel();
    }
  }
}
