using System;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Popup shown after simulating: the user team's new injuries and the players who are healthy again.
/// When simulation stopped because an injured player still has minutes, it says so and points
/// the user to Game Strategy.
/// </summary>
public static class InjuryReportPopup
{
	private const int PopupWidth = 520;
	private const int RowFontSize = 16;

	private static readonly Color RecoveredColor = new(0.45f, 0.85f, 0.45f);

	/// <summary>Opens the popup centered on screen. It removes itself when closed.</summary>
	/// <param name="team">The user's team.</param>
	/// <param name="stoppedForInjury">True if a skip forward was cut short by an injured player with minutes.</param>
	/// <param name="gamesPlayed">Games played during the skip (only shown when it stopped early).</param>
	/// <param name="onOpenGameStrategy">Called if the user chooses to go fix the rotation.</param>
	public static PopupPanel Show(Node parent, InjuryReport report, Team team, bool stoppedForInjury,
		int gamesPlayed, Action onOpenGameStrategy)
	{
		var popup = new PopupPanel();
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 18, border: UiTheme.Border));

		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 8);
		popup.AddChild(content);

		content.AddChild(UiTheme.CreateLabel(stoppedForInjury ? "Simulation Paused" : "Injury Report",
			24, UiTheme.Accent, HorizontalAlignment.Center));

		if (stoppedForInjury)
		{
			string played = gamesPlayed == 1 ? "1 game" : $"{gamesPlayed} games";
			content.AddChild(Wrapped(
				$"Stopped after {played}: an injured player still has minutes. " +
				"Take injured players out of the rotation before the next game.",
				15, UiTheme.MutedText));
		}

		var nextGame = report.NextGameDate;

		if (report.NewInjuries.Count > 0)
		{
			content.AddChild(new HSeparator());
			content.AddChild(UiTheme.CreateLabel("New Injuries", 18, UiTheme.Injury));
			foreach (var injury in report.NewInjuries)
			{
				var player = injury.Player;
				string when = injury.StartDate.ToString("MMM d", CultureInfo.InvariantCulture);
				string status = player.Injury == injury && player.IsInjuredOn(nextGame)
					? $"out {injury.TimeRemainingText(nextGame)}"
					: "already recovered";
				content.AddChild(Row(
					$"{player.ShortName} ({player.Position.Abbreviation()})",
					$"{injury.Type.Name} on {when}  ·  {status}",
					UiTheme.Injury));
			}
		}

		if (report.Recovered.Count > 0)
		{
			content.AddChild(new HSeparator());
			content.AddChild(UiTheme.CreateLabel("Back From Injury", 18, RecoveredColor));
			foreach (var player in report.Recovered)
			{
				string from = player.Injury is { } old ? $"Recovered from {old.Type.Name}" : "Recovered";
				string minutes = player.AssignedMinutes > 0 ? $"{player.AssignedMinutes} min" : "0 min assigned";
				content.AddChild(Row($"{player.ShortName} ({player.Position.Abbreviation()})",
					$"{from}  ·  {minutes}", RecoveredColor));
			}
		}

		// A reminder of what to do next, if anything.
		bool mustFix = Lineup.InjuredWithMinutes(team, nextGame).Count > 0;
		bool idleRecovered = report.Recovered.Any(p => p.AssignedMinutes == 0);
		if (mustFix || idleRecovered)
		{
			content.AddChild(new HSeparator());
			string hint = mustFix
				? "Injured players can't play. Set their minutes to 0 in Game Strategy (or use Auto-assign) to play the next game."
				: "Recovered players have no minutes yet. Add them back to the rotation in Game Strategy.";
			content.AddChild(Wrapped(hint, 15, mustFix ? UiTheme.Accent : UiTheme.MutedText));
		}

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride("separation", 14);
		content.AddChild(buttons);

		if (mustFix || idleRecovered)
		{
			var strategy = new Button { Text = "Game Strategy", CustomMinimumSize = new Vector2(180, 44) };
			strategy.AddThemeFontSizeOverride("font_size", 18);
			strategy.Pressed += () =>
			{
				popup.Hide();
				onOpenGameStrategy();
			};
			buttons.AddChild(strategy);
		}

		var close = new Button { Text = "Continue", CustomMinimumSize = new Vector2(160, 44) };
		close.AddThemeFontSizeOverride("font_size", 18);
		close.Pressed += popup.Hide;
		buttons.AddChild(close);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		popup.PopupCentered();
		return popup;
	}

	/// <summary>Player name on the left, details on the right.</summary>
	private static Control Row(string name, string details, Color detailColor)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 12);
		var nameLabel = UiTheme.CreateLabel(name, RowFontSize);
		nameLabel.CustomMinimumSize = new Vector2(170, 0);
		row.AddChild(nameLabel);
		var detailLabel = UiTheme.CreateLabel(details, RowFontSize - 1, detailColor);
		detailLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		detailLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		row.AddChild(detailLabel);
		return row;
	}

	private static Label Wrapped(string text, int fontSize, Color color)
	{
		var label = UiTheme.CreateLabel(text, fontSize, color, HorizontalAlignment.Center);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		return label;
	}
}
