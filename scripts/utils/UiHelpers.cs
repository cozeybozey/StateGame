using Godot;
using System.Collections.Generic;
using System.Linq;

public static class UiHelpers
{
  public static string Capitalize(string text)
  {
    return string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0]) + text.Substring(1);
  }

  // Info panels refresh every frame, so the tags are only rebuilt when they actually differ.
  public static void ShowTags(Container container, IEnumerable<string> tags)
  {
    List<string> list = tags.Select(Capitalize).ToList();
    string key = string.Join("|", list);
    if (container.HasMeta("tags") && container.GetMeta("tags").AsString() == key)
      return;
    container.SetMeta("tags", key);

    foreach (Node child in container.GetChildren())
      child.QueueFree();
    foreach (string tag in list)
      container.AddChild(MakeTag(tag));
    container.Visible = list.Count > 0;

    FitLongTags(container);
    if (!container.HasMeta("fits_long_tags"))
    {
      container.SetMeta("fits_long_tags", true);
      container.Resized += () => FitLongTags(container);
    }
  }

  private const int LongTag = 28;

  // A long tag is as wide as the container, so it sits on a line of its own and wraps there
  // instead of making the panel wider
  private static void FitLongTags(Container container)
  {
    foreach (Node child in container.GetChildren())
    {
      if (child is PanelContainer tag && tag.HasMeta("long"))
        tag.CustomMinimumSize = new Vector2(container.Size.X, 0);
    }
  }

  private static PanelContainer MakeTag(string text)
  {
    // Tags on one line keep their own height, even next to a wrapped long tag
    PanelContainer tag = new PanelContainer { ThemeTypeVariation = "ChipPanel", SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
    Label label = new Label { Text = text };
    label.AddThemeFontSizeOverride("font_size", Settings.FontSize(12));
    if (text.Length > LongTag)
    {
      label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
      tag.SetMeta("long", true);
    }
    tag.AddChild(label);
    return tag;
  }

  public static Button MakeButton(string text, bool primary = false)
  {
    return new Button
    {
      Text = text,
      ThemeTypeVariation = primary ? "PrimaryButton" : "",
      CustomMinimumSize = new Vector2(120, 38),
      SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };
  }
}
