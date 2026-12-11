using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Popup above the board with a message, and buttons or rewards to choose from
public partial class MessagePopup : PanelContainer
{
  private Label _message = null!;
  // The speaker's portrait above the message, shown while a character talks
  private TextureRect _portrait = null!;
  private HBoxContainer _responses = null!;
  private GlobalSignals _globalSignals = null!;

  public override void _Ready()
  {
    _message = GetNode<Label>("MessageContainer/Message");
    _responses = GetNode<HBoxContainer>("MessageContainer/Responses");
    _portrait = new TextureRect
    {
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      TextureFilter = TextureFilterEnum.Nearest,
      CustomMinimumSize = new Vector2(96, 96),
      Visible = false,
    };
    _message.GetParent().AddChild(_portrait);
    _message.GetParent().MoveChild(_portrait, 0);
    _globalSignals = GetNode<GlobalSignals>("/root/GlobalSignals");
  }

  // A character's words, under their portrait
  public void ShowSpeech(Texture2D portrait, string message, params (string Text, Action OnPressed)[] buttons)
  {
    ShowMessage(message, buttons);
    _portrait.Texture = portrait;
    _portrait.Show();
  }

  // The first button is the primary one
  public void ShowMessage(string message, params (string Text, Action OnPressed)[] buttons)
  {
    Clear();
    _message.Text = message;
    for (int i = 0; i < buttons.Length; i++)
    {
      Button button = UiHelpers.MakeButton(buttons[i].Text, primary: i == 0);
      button.Pressed += buttons[i].OnPressed;
      _responses.AddChild(button);
    }
    Show();
  }

  public void Close()
  {
    Clear();
    Hide();
  }

  public void ShowRewards(string message, List<UnitInfo> rewards, Action<UnitInfo> onTaken, string confirmText = "Take reward")
  {
    // The collection keeps plain units, so a strengthened enemy unit is offered as the plain unit it becomes, once
    rewards = rewards.Select(unit => GlobalConstants.UnitsData[unit.Id]).DistinctBy(unit => unit.Id).ToList();
    Clear();
    _message.Text = message;

    VBoxContainer vbox = new();
    vbox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    vbox.AddThemeConstantOverride("separation", 12);
    _responses.AddChild(vbox);

    HBoxContainer hbox = new();
    hbox.Alignment = BoxContainer.AlignmentMode.Center;
    hbox.AddThemeConstantOverride("separation", 10);
    vbox.AddChild(hbox);

    // Confirming only makes sense once a reward is picked
    UnitInfo? selected = null;
    Button confirmButton = UiHelpers.MakeButton(confirmText, primary: true);
    confirmButton.Disabled = true;
    confirmButton.Pressed += () =>
    {
      if (selected == null)
        return;
      Sfx.Play(Sound.Reward, -6);
      onTaken(selected);
    };

    List<Button> rewardButtons = new();
    foreach (UnitInfo unitInfo in rewards)
    {
      Button button = MakeRewardButton(unitInfo);
      button.Pressed += () =>
      {
        selected = unitInfo;
        confirmButton.Disabled = false;
        _globalSignals.EmitSignal(GlobalSignals.SignalName.UnitInfoSelected, unitInfo);

        foreach (Button other in rewardButtons)
          other.Modulate = new Color(0.5f, 0.5f, 0.5f);
        button.Modulate = Colors.White;
      };
      rewardButtons.Add(button);
      hbox.AddChild(button);
    }

    vbox.AddChild(confirmButton);
    Show();
  }

  // One card per relic; pressing a card takes it
  public void ShowRelics(string message, List<RelicInfo> relics, Action<RelicInfo> onTaken)
  {
    Clear();
    _message.Text = message;
    foreach (RelicInfo relic in relics)
    {
      Button button = new Button
      {
        Text = $"{relic.Name}\n{UiHelpers.Capitalize(relic.Rarity)}\n\n{relic.Description}",
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(230, 150),
        Icon = relic.Icon,
        IconAlignment = HorizontalAlignment.Center,
        VerticalIconAlignment = VerticalAlignment.Top,
      };
      StyleByRarity(button, relic.Rarity);
      button.Pressed += () =>
      {
        Sfx.Play(Sound.Reward, -6);
        onTaken(relic);
      };
      _responses.AddChild(button);
    }
    Show();
  }

  private static Button MakeRewardButton(UnitInfo unitInfo)
  {
    Button button = new Button
    {
      Text = unitInfo.Name,
      Icon = unitInfo.Texture,
      IconAlignment = HorizontalAlignment.Center,
      VerticalIconAlignment = VerticalAlignment.Top,
      ExpandIcon = true,
      ClipText = true,
      TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
      TooltipText = unitInfo.Description,
      CustomMinimumSize = new Vector2(132, 108),
    };
    button.AddThemeConstantOverride("icon_max_width", 64);

    StyleByRarity(button, unitInfo.Rarity);
    return button;
  }

  private static void StyleByRarity(Button button, string rarity)
  {
    Color rarityColor = GamePalette.Rarity(rarity);
    button.AddThemeColorOverride("font_color", rarityColor);
    button.AddThemeStyleboxOverride("normal", GamePalette.Box(GamePalette.PanelLight, new Color(rarityColor, 0.6f), 2, 8, 10, 10));
    button.AddThemeStyleboxOverride("hover", GamePalette.Box(GamePalette.PanelLight.Lightened(0.1f), rarityColor, 2, 8, 10, 10));
    button.AddThemeStyleboxOverride("pressed", GamePalette.Box(GamePalette.Panel, rarityColor, 2, 8, 10, 10));
  }

  private void Clear()
  {
    _message.Text = "";
    _portrait.Hide();
    foreach (Node child in _responses.GetChildren())
      child.QueueFree();
  }
}
