using Godot;
using System;

// A small panel with a tip and a button to close it. It does not block the board around it.
public partial class HintBox : PanelContainer
{
  public event Action? Dismissed;

  private Label _title = null!;
  private Label _text = null!;

  public override void _Ready()
  {
    Visible = false;
    MouseFilter = MouseFilterEnum.Stop;
    CustomMinimumSize = new Vector2(440, 0);
    ZIndex = 10;

    VBoxContainer column = new();
    column.AddThemeConstantOverride("separation", 8);
    AddChild(column);
    _title = new Label { ThemeTypeVariation = "HeaderLabel" };
    column.AddChild(_title);
    _text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(416, 0) };
    column.AddChild(_text);
    Button close = UiHelpers.MakeButton("Got it", primary: true);
    close.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
    close.CustomMinimumSize = new Vector2(120, 34);
    close.Pressed += Close;
    column.AddChild(close);
  }

  public void Open(string title, string text)
  {
    _title.Text = title;
    _text.Text = text;
    Size = Vector2.Zero;
    Show();
    Sfx.Play(Sound.Click);
  }

  private void Close()
  {
    Hide();
    Dismissed?.Invoke();
  }
}
