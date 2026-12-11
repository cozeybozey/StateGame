using Godot;
using System;
using System.Collections.Generic;

// A window over the board with lists of units to buy, sell or pick, and of plain entries like relics.
// The hub, the shops on the map and the relic list use it.
// Whoever opens it builds its sections, and builds them again after every change.
public partial class TradePanel : PanelContainer
{
  public record Row(UnitInfo Unit, string Note, string Action, bool Enabled, Action OnPressed);
  public record Section(string Title, string Hint, List<Row> Rows, List<(string Name, string Text)>? Entries = null, List<Color>? EntryColors = null, List<Texture2D?>? EntryIcons = null);

  private Label _title = null!;
  private Label _subtitle = null!;
  private VBoxContainer _sections = null!;
  private Button _close = null!;
  private Action _onClose = () => { };

  public override void _Ready()
  {
    ThemeTypeVariation = "ModalPanel";
    CustomMinimumSize = new Vector2(520, 0);
    SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
    Visible = false;

    VBoxContainer content = new();
    content.AddThemeConstantOverride("separation", 10);
    AddChild(content);

    _title = new Label { ThemeTypeVariation = "HeaderLabel", HorizontalAlignment = HorizontalAlignment.Center };
    _subtitle = new Label { ThemeTypeVariation = "MutedLabel", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.Word };
    content.AddChild(_title);
    content.AddChild(_subtitle);

    ScrollContainer scroll = new() { CustomMinimumSize = new Vector2(0, 360), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    _sections = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    _sections.AddThemeConstantOverride("separation", 14);
    scroll.AddChild(_sections);
    content.AddChild(scroll);

    _close = UiHelpers.MakeButton("Close", primary: true);
    _close.Pressed += () => _onClose();
    content.AddChild(_close);
  }

  public void Open(string title, string subtitle, List<Section> sections, string closeText, Action onClose)
  {
    _title.Text = title;
    _subtitle.Text = subtitle;
    _subtitle.Visible = subtitle != "";
    _close.Text = closeText;
    _onClose = onClose;

    foreach (Node child in _sections.GetChildren())
      child.QueueFree();
    foreach (Section section in sections)
      _sections.AddChild(MakeSection(section));
    Show();
  }

  private static Control MakeSection(Section section)
  {
    VBoxContainer box = new();
    box.AddThemeConstantOverride("separation", 4);
    if (section.Title != "")
      box.AddChild(new Label { Text = section.Title, ThemeTypeVariation = "ValueLabel" });
    if (section.Hint != "")
      box.AddChild(new Label { Text = section.Hint, ThemeTypeVariation = "MutedLabel", AutowrapMode = TextServer.AutowrapMode.Word });
    foreach (Row row in section.Rows)
      box.AddChild(MakeRow(row));
    List<(string Name, string Text)> entries = section.Entries ?? [];
    for (int i = 0; i < entries.Count; i++)
    {
      (string name, string text) = entries[i];
      Label title = new() { Text = name, ThemeTypeVariation = "ValueLabel" };
      if (section.EntryColors != null)
        title.AddThemeColorOverride("font_color", section.EntryColors[i]);
      Texture2D? icon = section.EntryIcons?[i];
      if (icon == null)
        box.AddChild(title);
      else
      {
        HBoxContainer heading = new();
        heading.AddThemeConstantOverride("separation", 6);
        heading.AddChild(new TextureRect { Texture = icon, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, StretchMode = TextureRect.StretchModeEnum.KeepCentered });
        title.VerticalAlignment = VerticalAlignment.Center;
        heading.AddChild(title);
        box.AddChild(heading);
      }
      box.AddChild(new Label { Text = text, ThemeTypeVariation = "MutedLabel", AutowrapMode = TextServer.AutowrapMode.Word });
    }
    return box;
  }

  private static Control MakeRow(Row row)
  {
    HBoxContainer line = new() { TooltipText = row.Unit.Description };
    line.AddThemeConstantOverride("separation", 10);

    // Pressing the unit shows what it does in the info panel
    Button name = new() { Text = row.Unit.Name, Icon = row.Unit.Texture, Flat = true, ExpandIcon = true, Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 36) };
    name.AddThemeConstantOverride("icon_max_width", 32);
    name.AddThemeConstantOverride("h_separation", 10);
    Color color = GamePalette.Rarity(row.Unit.Rarity);
    foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
      name.AddThemeColorOverride(state, color);
    UnitInfo unit = row.Unit;
    name.Pressed += () => ((SceneTree)Engine.GetMainLoop()).Root.GetNode<GlobalSignals>("GlobalSignals").EmitSignal(GlobalSignals.SignalName.UnitInfoSelected, unit);
    line.AddChild(name);
    line.AddChild(new Label { Text = row.Note, ThemeTypeVariation = "MutedLabel", VerticalAlignment = VerticalAlignment.Center });

    Button button = UiHelpers.MakeButton(row.Action);
    button.CustomMinimumSize = new Vector2(96, 0);
    button.Disabled = !row.Enabled;
    button.Pressed += row.OnPressed;
    line.AddChild(button);
    return line;
  }
}
