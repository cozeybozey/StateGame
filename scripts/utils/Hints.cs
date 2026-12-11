using Godot;
using System.Collections.Generic;

// Short tips that each show once, in a box over the enemy half of the board. Which ones were seen is kept in the settings,
// so a new game does not repeat them.
public static class Hints
{
  public static readonly HashSet<string> Seen = new();

  private static readonly Queue<(string Id, string Title, string Text)> _waiting = new();
  private static HintBox? _box;

  // The box hints appear in; set by the world when it is ready
  public static void SetBox(HintBox box)
  {
    _box = box;
    _box.Dismissed += ShowNext;
  }

  public static bool WasSeen(string id) => Seen.Contains(id);

  // Shows the hint unless it was seen before; while another hint is open it waits its turn
  public static void Show(string id, string title, string text)
  {
    if (_box == null || Seen.Contains(id) || IsWaiting(id))
      return;
    _waiting.Enqueue((id, title, text));
    if (!_box.Visible)
      ShowNext();
  }

  // Seen hints show again, for players who want the tips back
  public static void Reset()
  {
    Seen.Clear();
    Settings.Save();
  }

  private static bool IsWaiting(string id)
  {
    foreach (var hint in _waiting)
      if (hint.Id == id)
        return true;
    return false;
  }

  private static void ShowNext()
  {
    if (_box == null || _waiting.Count == 0)
      return;
    (string id, string title, string text) = _waiting.Dequeue();
    Seen.Add(id);
    Settings.Save();
    _box.Open(title, text);
  }
}
