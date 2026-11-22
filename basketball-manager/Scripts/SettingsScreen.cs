using System;
using Godot;

/// <summary>
/// Options: music and sound effects volume, each a 0-100 slider. Changes apply instantly and are saved right
/// away (they're game-wide, not part of any save slot). Releasing the sound effects slider plays a click so
/// the user can hear the new level.
/// </summary>
public partial class SettingsScreen : BaseScreen
{
	private const int CardWidth = 620;

	public override void _Ready()
	{
		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8, border: UiTheme.Border));
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("WelcomeScreen");

		var audio = AudioManager.Instance;
		var content = GetNode<VBoxContainer>("%Content");

		var card = new PanelContainer { CustomMinimumSize = new Vector2(CardWidth, 0) };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 10, paddingHorizontal: 32, paddingVertical: 24, border: UiTheme.Border));
		content.AddChild(card);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 22);
		card.AddChild(box);
		box.AddChild(UiTheme.CreateLabel("Audio", 24, UiTheme.Accent));

		box.AddChild(VolumeRow("Music Volume", audio?.MusicVolume ?? 100,
			value => { if (audio is not null) audio.MusicVolume = value; },
			onReleased: null));
		box.AddChild(VolumeRow("Sound Effects Volume", audio?.SfxVolume ?? 100,
			value => { if (audio is not null) audio.SfxVolume = value; },
			// Sliders aren't buttons, so they don't click on their own: play one to preview the new level.
			onReleased: () => audio?.PlayClick()));

		if (audio is null)
		{
			box.AddChild(UiTheme.CreateLabel("Audio isn't running (this screen was opened on its own).", 14, UiTheme.MutedText));
		}
	}

	/// <summary>A labeled 0-100 slider with its current value shown on the right.</summary>
	private static Control VolumeRow(string label, int value, Action<int> onChanged, Action? onReleased)
	{
		var row = new VBoxContainer();
		row.AddThemeConstantOverride("separation", 6);

		var top = new HBoxContainer();
		row.AddChild(top);
		var name = UiTheme.CreateLabel(label, 19);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		top.AddChild(name);
		var valueLabel = UiTheme.CreateLabel(Display(value), 19, UiTheme.Accent, HorizontalAlignment.Right);
		valueLabel.CustomMinimumSize = new Vector2(60, 0);
		top.AddChild(valueLabel);

		var slider = new HSlider
		{
			MinValue = 0,
			MaxValue = 100,
			Step = 1,
			Value = value,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(0, 28),
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		slider.AddThemeStyleboxOverride("slider", UiTheme.CreateBox(UiTheme.RowOdd, cornerRadius: 4, paddingVertical: 4, border: UiTheme.Border));
		slider.AddThemeStyleboxOverride("grabber_area", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 4, paddingVertical: 4));
		slider.AddThemeStyleboxOverride("grabber_area_highlight", UiTheme.CreateBox(UiTheme.Accent.Lightened(0.1f), cornerRadius: 4, paddingVertical: 4));
		slider.ValueChanged += v =>
		{
			valueLabel.Text = Display((int)v);
			onChanged((int)v);
		};
		if (onReleased is not null)
			slider.DragEnded += _ => onReleased();
		row.AddChild(slider);
		return row;
	}

	/// <summary>e.g. "75", or "Off" at 0.</summary>
	private static string Display(int value) => value == 0 ? "Off" : value.ToString();
}
