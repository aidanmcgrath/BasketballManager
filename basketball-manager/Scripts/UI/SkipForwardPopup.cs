using System;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>Popup offering to simulate ahead: one week, one month, or the rest of the regular season.</summary>
public static class SkipForwardPopup
{
	private const int PopupWidth = 420;

	/// <summary>Opens the popup centered on screen. It removes itself when closed.</summary>
	/// <param name="onChoose">Called with the last date to simulate through once the user picks an option.</param>
	public static PopupPanel Show(Node parent, Season season, Team team, Action<DateOnly> onChoose)
	{
		var popup = new PopupPanel();
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 20, border: UiTheme.Border));

		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 10);
		popup.AddChild(content);

		content.AddChild(UiTheme.CreateLabel("Skip Forward", 24, UiTheme.Accent, HorizontalAlignment.Center));
		content.AddChild(UiTheme.CreateLabel("Games are simulated and stats are recorded in the background.",
			14, UiTheme.MutedText, HorizontalAlignment.Center));

		var today = season.CurrentDate;
		var lastGameDay = season.Games.Count > 0 ? season.Games[^1].Date : today;

		var options = new (string Title, DateOnly EndDate)[]
		{
			("Simulate One Week", today.AddDays(6)),
			("Simulate One Month", today.AddMonths(1).AddDays(-1)),
			("Simulate Regular Season", lastGameDay),
		};

		foreach (var (title, endDate) in options)
		{
			int games = season.GamesFor(team).Count(g => !g.IsPlayed && g.Date <= endDate);
			string through = endDate >= lastGameDay
				? "through the end of the regular season"
				: $"through {endDate.ToString("MMM d", CultureInfo.InvariantCulture)}";
			string gameCount = games == 1 ? "1 game" : $"{games} games";

			var button = new Button
			{
				Text = $"{title}\n{gameCount}, {through}",
				CustomMinimumSize = new Vector2(0, 64),
			};
			button.AddThemeFontSizeOverride("font_size", 17);
			button.Pressed += () =>
			{
				popup.Hide();
				onChoose(endDate);
			};
			content.AddChild(button);
		}

		var cancel = new Button
		{
			Text = "Cancel",
			CustomMinimumSize = new Vector2(140, 40),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
		};
		cancel.Pressed += popup.Hide;
		content.AddChild(cancel);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		UiTheme.ShowFitted(popup);
		return popup;
	}
}
