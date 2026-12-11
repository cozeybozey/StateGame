using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Testing levels from the level editor
public partial class World
{
  // The editor uses the board, so it can only be opened from the deck screen or the map
  public bool CanOpenEditor => _worldMapButton.Visible && !_hubArea.Active;
  public bool IsEditing => _levelEditor.Visible || _testing;

  public void OpenEditor()
  {
    CloseMap();
    _decksHandler.Suspend();
    ShowButtons();
    _levelEditor.Open();
  }

  private void CloseEditor()
  {
    LeaveEditor();
    ShowButtons(_worldMapButton);
  }

  private void LeaveEditor()
  {
    _levelEditor.Close();
    UpdateProgress();
    _decksHandler.Resume();
  }

  private void TestLevel(LevelInfo level)
  {
    _testing = true;
    LeaveEditor();
    EnterLevel(level);
  }

  private void EndTest()
  {
    _testing = false;
    LeaveLevel();
    _decksHandler.Suspend();
    ShowButtons();
    _levelEditor.Resume();
  }
}
