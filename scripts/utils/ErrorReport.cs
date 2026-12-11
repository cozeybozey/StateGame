using Godot;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

// Collects errors and crashes into user://errors.txt, so players can copy a report from the settings and send it in.
// Godot calls the logger from any thread, so the list is locked and the file is written with plain .NET file access.
public partial class ErrorReport : Logger
{
  private const int MaxErrors = 50;
  private const int MaxFileBytes = 256 * 1024;
  private const string FilePath = "user://errors.txt";

  private static readonly object Lock = new();
  private static readonly List<string> _errors = new();
  private static string _path = "";
  private static bool _installed;

  // Errors from this session, newest last
  public static int Count { get { lock (Lock) return _errors.Count; } }

  // Raised on the main thread after the first error of the session
  public static event Action? FirstError;

  public static void Install()
  {
    if (_installed)
      return;
    _installed = true;
    _path = ProjectSettings.GlobalizePath(FilePath);
    OS.AddLogger(new ErrorReport());
    AppDomain.CurrentDomain.UnhandledException += (_, e) => Record("Crash", e.ExceptionObject?.ToString() ?? "Unknown crash");
    TaskScheduler.UnobservedTaskException += (_, e) =>
    {
      Record("Background task", e.Exception.ToString());
      e.SetObserved();
    };
  }

  public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
  {
    // Warnings are left to Godot's own log
    if (errorType == (int)ErrorType.Warning)
      return;
    string message = string.IsNullOrEmpty(rationale) ? code : rationale + "\n" + code;
    Record(((ErrorType)errorType).ToString(), $"{message}\nat {function} ({file}:{line})");
  }

  public override void _LogMessage(string message, bool error)
  {
  }

  private static void Record(string kind, string details)
  {
    bool first;
    lock (Lock)
    {
      if (_errors.Count >= MaxErrors)
        return;
      first = _errors.Count == 0;
      string entry = $"[{DateTime.Now:HH:mm:ss}] {kind}: {details.Trim()}";
      _errors.Add(entry);
      try
      {
        if (first)
        {
          // A file from earlier sessions is kept, unless it has grown large
          if (System.IO.File.Exists(_path) && new System.IO.FileInfo(_path).Length > MaxFileBytes)
            System.IO.File.Delete(_path);
          System.IO.File.AppendAllText(_path, "\n" + Header() + "\n");
        }
        System.IO.File.AppendAllText(_path, entry + "\n");
      }
      catch (Exception)
      {
        // The report is a help, never a reason for more errors
      }
    }
    if (first)
      Callable.From(() => FirstError?.Invoke()).CallDeferred();
  }

  private static string Header() =>
    $"==== {MainMenu.GameTitle} {ProjectSettings.GetSetting("application/config/version")} on {OS.GetName()} {OS.GetVersion()}, {DateTime.Now:yyyy-MM-dd HH:mm} ====";

  // The text players send: the game's version and system, and this session's errors
  public static string Text()
  {
    StringBuilder text = new(Header() + "\n");
    lock (Lock)
    {
      if (_errors.Count == 0)
        text.Append("No errors this session.\n");
      foreach (string error in _errors)
        text.Append(error).Append('\n');
    }
    return text.ToString();
  }

  // Shows the folder with the error report and Godot's own logs
  public static void OpenFolder() => OS.ShellOpen(ProjectSettings.GlobalizePath("user://"));
}
