using System;
using System.Linq;
using Godot;

/// <summary>A popup card showing a player's full bio, contract and ratings.</summary>
public static class PlayerStatsPopup
{
	private const int PopupWidth = 580;

	/// <summary>Opens the popup centered on screen. It removes itself when closed.</summary>
	/// <param name="parent">Any node in the current scene; the popup is attached to it.</param>
	/// <param name="team">Used to color the header; falls back to the accent color if null.</param>
	public static PopupPanel Show(Node parent, Player player, Team? team = null)
	{
		var popup = new PopupPanel();
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, border: UiTheme.Border));

		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 0);
		popup.AddChild(content);

		content.AddChild(BuildHeader(player, team));

		var body = new MarginContainer();
		foreach (var side in new[] { "left", "right", "top", "bottom" })
			body.AddThemeConstantOverride($"margin_{side}", 20);
		content.AddChild(body);

		var bodyBox = new VBoxContainer();
		bodyBox.AddThemeConstantOverride("separation", 12);
		body.AddChild(bodyBox);

		bodyBox.AddChild(BuildBio(player));

		// Career trophy case, e.g. "Awards: 2x MVP  ·  1x DPOY".
		if (player.CareerHistory.AwardsText is { Length: > 0 } awards)
			bodyBox.AddChild(UiTheme.CreateLabel($"Awards:  {awards}", 16, UiTheme.Accent));

		var today = UiTheme.GameDate;
		if (player.IsInjuredOn(today))
		{
			var injury = player.Injury!;
			string returnDate = injury.ReturnDate.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);
			bodyBox.AddChild(UiTheme.CreateLabel(
				$"Injured: {injury.Type.Name}  ·  out {injury.TimeRemainingText(today)} (back {returnDate})",
				16, UiTheme.Injury));
		}

		bodyBox.AddChild(new HSeparator());
		bodyBox.AddChild(UiTheme.CreateLabel("Ratings", 20, UiTheme.Accent));
		bodyBox.AddChild(BuildRatings(player));

		var closeButton = new Button
		{
			Text = "Close",
			CustomMinimumSize = new Vector2(140, 40),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
		};
		closeButton.Pressed += popup.Hide;
		bodyBox.AddChild(closeButton);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		UiTheme.ShowFitted(popup);
		return popup;
	}

	// ---------------------------------------------------------------------
	// Draft prospects
	// ---------------------------------------------------------------------

	/// <summary>
	/// A draft prospect's scouting report: age, height and weight exactly, but his overall and every
	/// rating as a scouted range (wider for lesser-known prospects). The ranges are the same every time
	/// the card is opened.
	/// </summary>
	public static PopupPanel ShowProspect(Node parent, DraftProspect prospect, int draftYear)
	{
		var player = prospect.Player;
		var popup = new PopupPanel();
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, border: UiTheme.Border));

		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 0);
		popup.AddChild(content);

		content.AddChild(BuildHeader(player, null,
			overallText: prospect.ScoutedRangeText(GameSession.ScoutLevel),
			subtitle: $"{player.Position.DisplayName()}  ·  Draft prospect  ·  Projected #{prospect.ProjectedPick}"));

		var body = new MarginContainer();
		foreach (var side in new[] { "left", "right", "top", "bottom" })
			body.AddThemeConstantOverride($"margin_{side}", 20);
		content.AddChild(body);

		var bodyBox = new VBoxContainer();
		bodyBox.AddThemeConstantOverride("separation", 12);
		body.AddChild(bodyBox);

		bodyBox.AddChild(BuildGrid(new[]
		{
			("Age", player.Age.ToString()),
			("Height", player.HeightDisplay),
			("Weight", $"{player.WeightPounds} lbs"),
		}));

		bodyBox.AddChild(new HSeparator());
		bodyBox.AddChild(UiTheme.CreateLabel("Scouted Ratings", 20, UiTheme.Accent));
		bodyBox.AddChild(UiTheme.CreateWrappedLabel(
			"Scouting estimates. The better known the prospect, the narrower the ranges, but scouts can still be wrong.",
			PopupWidth - 40, 14, UiTheme.MutedText));
		var ranges = ScoutedRatingRanges(prospect, draftYear);
		bodyBox.AddChild(BuildRatingsGrid(type =>
		{
			var (low, high) = ranges[type];
			return ($"{low}–{high}", UiTheme.RatingColor((low + high) / 2));
		}));

		var closeButton = new Button
		{
			Text = "Close",
			CustomMinimumSize = new Vector2(140, 40),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
		};
		closeButton.Pressed += popup.Hide;
		bodyBox.AddChild(closeButton);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		UiTheme.ShowFitted(popup);
		return popup;
	}

	/// <summary>
	/// A scouted range for each rating: the real rating plus some scouting error, with a band around it.
	/// Both the error and the band grow with the prospect's overall uncertainty. Uses a seed made from the
	/// prospect, so it's the same every time (and after loading a save).
	/// </summary>
	private static System.Collections.Generic.Dictionary<RatingType, (int Low, int High)> ScoutedRatingRanges(DraftProspect prospect, int draftYear)
	{
		var player = prospect.Player;
		var random = new Random(StableHash($"{draftYear}|{player.FullName}|{player.HeightInches}|{player.WeightPounds}|{player.Position}"));
		// Scout Master narrows the overall range, and with it how far off each rating can be.
		var (rangeLow, rangeHigh) = prospect.ScoutedRange(GameSession.ScoutLevel);
		double uncertainty = (rangeHigh - rangeLow) / 2.0;
		int halfWidth = (int)Math.Round(uncertainty + 2);

		var ranges = new System.Collections.Generic.Dictionary<RatingType, (int, int)>();
		foreach (var type in Enum.GetValues<RatingType>())
		{
			int center = (int)Math.Round(player.Ratings.Get(type) + random.NextGaussian(0, 1 + uncertainty));
			ranges[type] = (Math.Clamp(center - halfWidth, 0, 99), Math.Clamp(center + halfWidth, 0, 99));
		}
		return ranges;
	}

	/// <summary>A hash that's the same on every run (string.GetHashCode isn't).</summary>
	private static int StableHash(string text)
	{
		unchecked
		{
			int hash = (int)2166136261;
			foreach (char ch in text)
				hash = (hash ^ ch) * 16777619;
			return hash;
		}
	}

	// ---------------------------------------------------------------------
	// Shared pieces
	// ---------------------------------------------------------------------

	/// <summary>Name, position and overall on a bar in the team's color.</summary>
	private static Control BuildHeader(Player player, Team? team, string? overallText = null, string? subtitle = null)
	{
		var background = team?.Colors.Primary ?? UiTheme.Accent;
		var textColor = TeamColors.GetReadableTextColor(background);

		var header = new PanelContainer();
		var style = UiTheme.CreateBox(background, paddingHorizontal: 20, paddingVertical: 14);
		style.CornerRadiusTopLeft = style.CornerRadiusTopRight = 8;
		header.AddThemeStyleboxOverride("panel", style);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 16);
		header.AddChild(row);

		var nameBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		nameBox.AddThemeConstantOverride("separation", 0);
		nameBox.AddChild(UiTheme.CreateLabel(player.FullName, 28, textColor));
		subtitle ??= team is null
			? player.Position.DisplayName()
			: $"{player.Position.DisplayName()}  ·  {team.FullName}";
		nameBox.AddChild(UiTheme.CreateLabel(subtitle, 16, textColor with { A = 0.85f }));
		row.AddChild(nameBox);

		var overallBox = new VBoxContainer();
		overallBox.AddThemeConstantOverride("separation", -4);
		overallBox.AddChild(UiTheme.CreateLabel(overallText ?? player.Overall.ToString(), 40, textColor, HorizontalAlignment.Center));
		overallBox.AddChild(UiTheme.CreateLabel("OVR", 14, textColor with { A = 0.85f }, HorizontalAlignment.Center));
		row.AddChild(overallBox);

		return header;
	}

	/// <summary>Age, experience, size and contract details in a two-column grid.</summary>
	private static Control BuildBio(Player player)
	{
		string experience = player.IsRookie
			? "Rookie"
			: player.YearsOfExperience == 1 ? "1 year" : $"{player.YearsOfExperience} years";

		return BuildGrid(new (string Label, string Value)[]
		{
			("Age", player.Age.ToString()),
			("Height", player.HeightDisplay),
			("Experience", experience),
			("Weight", $"{player.WeightPounds} lbs"),
			("Salary", $"{player.SalaryDisplay} / yr"),
			("Contract", player.ContractYearsRemaining <= 0 ? "Expiring" : $"{player.ContractDisplay} left"),
		});
	}

	/// <summary>Label/value pairs in a two-pair-per-row grid.</summary>
	private static Control BuildGrid((string Label, string Value)[] items)
	{
		var grid = new GridContainer { Columns = 4 };
		grid.AddThemeConstantOverride("h_separation", 16);
		grid.AddThemeConstantOverride("v_separation", 6);
		foreach (var (label, value) in items)
		{
			var key = UiTheme.CreateLabel(label, 16, UiTheme.MutedText);
			key.CustomMinimumSize = new Vector2(100, 0);
			grid.AddChild(key);

			var valueLabel = UiTheme.CreateLabel(value, 16);
			valueLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
			grid.AddChild(valueLabel);
		}
		return grid;
	}

	/// <summary>All 13 ratings in two columns, color-coded by value.</summary>
	private static Control BuildRatings(Player player) => BuildRatingsGrid(type =>
	{
		int value = player.Ratings.Get(type);
		return (value.ToString(), UiTheme.RatingColor(value));
	});

	/// <summary>All 13 ratings in two columns; <paramref name="valueOf"/> gives each one's text and color.</summary>
	private static Control BuildRatingsGrid(Func<RatingType, (string Text, Color Color)> valueOf)
	{
		var types = Enum.GetValues<RatingType>();
		int leftCount = (types.Length + 1) / 2;
		var left = types.Take(leftCount).ToArray();
		var right = types.Skip(leftCount).ToArray();

		var grid = new GridContainer { Columns = 4 };
		grid.AddThemeConstantOverride("h_separation", 16);
		grid.AddThemeConstantOverride("v_separation", 4);

		for (int i = 0; i < leftCount; i++)
		{
			AddRatingCells(grid, left[i], valueOf);
			if (i < right.Length)
				AddRatingCells(grid, right[i], valueOf);
			else
			{
				grid.AddChild(new Control());
				grid.AddChild(new Control());
			}
		}
		return grid;
	}

	private static void AddRatingCells(GridContainer grid, RatingType type, Func<RatingType, (string Text, Color Color)> valueOf)
	{
		var name = UiTheme.CreateLabel(type.DisplayName(), 16, UiTheme.MutedText);
		name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		grid.AddChild(name);

		var (text, color) = valueOf(type);
		var valueLabel = UiTheme.CreateLabel(text, 16, color, HorizontalAlignment.Right);
		valueLabel.CustomMinimumSize = new Vector2(64, 0);
		grid.AddChild(valueLabel);
	}
}
