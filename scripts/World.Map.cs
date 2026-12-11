using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The world map: opening it and choosing a place
public partial class World
{
  private void BuildMap()
  {
    Map.Build();
    UpdateProgress();
  }

  // Progress follows from which levels are completed, so it is also right after loading a save
  private void UpdateProgress()
  {
    int gatekeepersBeaten = Map.CountGatekeepersBeaten();
    _gatekeepersBeaten.Text = $"{gatekeepersBeaten}/{WorldGenerator.NumTiers * WorldGenerator.NumSections}";
    _gridOverlay.SetExtraUnitSlots(gatekeepersBeaten);
  }

  // Called after the map's levels were replaced by those of a save file
  public void LoadLevels()
  {
    UpdateRelicsButton();
    if (_hubArea.Active)
      LeaveHub();
    _levelInfo.ClearInfo();
    BuildMap();
  }

  private void ShowLevelInfo(LevelInfo level)
  {
    int tier = level.Tier;
    string lockedText = !Map.IsOpen(level)
      ? $"Beat the tier {tier} gatekeepers of {WorldMap.GatekeepersPerTier} sections first ({Map.CountGatekeepersBeaten(tier - 1)}/{WorldMap.GatekeepersPerTier})."
      : Map.IsClosed(level)
        ? "You took the other branch here. This place opens again once you beat this tier's gatekeeper."
        : "";
    _levelInfo.DisplayInfo(level, lockedText);
  }

  private void OnWorldMapPressed()
  {
    if (_hubArea.Active)
      LeaveHub();
    if (Map.IsShown)
      CloseMap();
    else
    {
      OpenMap();
      if (Map.SelectedLevel != null)
        ShowLevelInfo(Map.SelectedLevel);
    }
  }

  private void OpenMap()
  {
    Sfx.Play(Sound.Map, -6);
    Music.Play("map");
    Map.Open();
    _decksHandler.Hide();
    _levelInfo.Show();
    Hints.Show("map", "The world map", "Five sections lie around the hub, each with its own units. Besides fights there are recruit camps, shops, treasure and events. Beat a tier's gatekeeper to open the next tier. Click a place to see what it holds.");
  }

  private void CloseMap()
  {
    Map.Close();
    if (!_inLevel)
      Music.Play("hub");
    _decksHandler.Show();
    _levelInfo.Hide();
  }

  private void OnStartLevelPressed(LevelInfo level)
  {
    if (level.Kind == LevelKind.Hub)
      EnterHub();
    else if (level.Kind == LevelKind.Recruit)
      VisitRecruitCamp(level);
    else if (level.Kind == LevelKind.Shop)
      VisitShop(level);
    else if (level.Kind == LevelKind.Treasure)
      OpenTreasure(level);
    else if (level.Kind == LevelKind.Event)
      VisitEvent(level);
    else if (!_decksHandler.HasSelectedDeck)
      _popup.ShowMessage("Create or select a deck first, so you have units to fight with.", ("Okay", _popup.Close));
    else
      StartLevel(level);
  }

  private void StartLevel(LevelInfo level)
  {
    if (level.Tournament)
    {
      Hints.Show("tournament", "Tournaments", "A tournament is several fights in a row, one deck per round. The decks you submit cannot share units, so build them on the deck screen first.");
      SubmitTournamentDecks(level, new List<string>());
    }
    else
      EnterLevel(level);
  }
}
