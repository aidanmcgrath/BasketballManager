using System;
using System.Linq;
using Godot;

/// <summary>
/// Offseason step: how each of the user's players developed. Players are listed by their new overall,
/// each value shown as "new (change)", for overall and every individual rating, plus their new age.
/// </summary>
public partial class ProgressionScreen : BaseScreen
{
	private const int FontSize = 15;
	private const int NameWidth = 170;
	private const int PosWidth = 36;
	private const int AgeWidth = 36;
	private const int OverallWidth = 80;
	private const int RatingWidth = 58;

	private static readonly Color UpColor = new(0.45f, 0.85f, 0.45f);
	private static readonly Color DownColor = new(0.95f, 0.4f, 0.4f);

	/// <summary>Short column headings for each rating (the full name shows on hover).</summary>
	private static string ShortName(RatingType type) => type switch
	{
		RatingType.Speed => "SPD",
		RatingType.ThreePointShooting => "3PT",
		RatingType.MidrangeShooting => "MID",
		RatingType.CloseShooting => "CLS",
		RatingType.Passing => "PAS",
		RatingType.Dunking => "DNK",
		RatingType.OffensiveAwareness => "OIQ",
		RatingType.DefensiveAwareness => "DIQ",
		RatingType.Strength => "STR",
		RatingType.PerimeterDefense => "PDF",
		RatingType.InteriorDefense => "IDF",
		RatingType.FreeThrow => "FT",
		RatingType.DrawFoul => "DRF",
		_ => type.ToString(),
	};

	private Team _team = null!;
	private Offseason _offseason = null!;

	private bool IsCurrentStep => _offseason.Stage == OffseasonStage.Progression;

	public override void _Ready()
	{
		// Normally reached from the hub. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		var season = league.Season;
		if (season.Offseason is null)
		{
			if (!season.IsRegularSeasonComplete)
				GameSession.SimulateThrough(season.Games[^1].Date);
			GameSession.EnsurePlayoffsStarted();
			GameSession.SimulateRestOfPlayoffs();
			GameSession.StartOffseason();
		}
		while (season.Offseason!.Stage < OffseasonStage.Progression)
			GameSession.FinishOffseasonStage();
		GameSession.EnsureOffseasonStepStarted();
		_offseason = season.Offseason;

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(BuildHeader());

		var card = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 12, paddingVertical: 10, border: UiTheme.Border));
		content.AddChild(card);
		var table = new VBoxContainer();
		table.AddThemeConstantOverride("separation", 2);
		card.AddChild(table);

		table.AddChild(HeaderRow());
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		table.AddChild(scroll);
		var rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		rows.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(rows);

		// Only players still on the team, best (new) overall first.
		var progressions = _offseason.Progressions
			.Where(p => _team.Roster.Contains(p.Player))
			.OrderByDescending(p => p.Player.Overall)
			.ToList();
		if (progressions.Count == 0)
			rows.AddChild(UiTheme.CreateLabel("No players to show.", 16, UiTheme.MutedText));
		for (int i = 0; i < progressions.Count; i++)
			rows.AddChild(PlayerRow(progressions[i], i));

		content.AddChild(BuildFooter(progressions));
	}

	private Control BuildHeader()
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 16, paddingVertical: 8));
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 20);
		header.AddChild(row);
		var title = UiTheme.CreateLabel("Player Progression", 28, _team.Colors.TextOnPrimary);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(title);
		row.AddChild(UiTheme.CreateLabel("Ratings shown as new value (change)", 16, _team.Colors.TextOnPrimary with { A = 0.85f }));
		return header;
	}

	/// <summary>Team-wide summary (average overall change) and Continue.</summary>
	private Control BuildFooter(System.Collections.Generic.List<PlayerProgression> progressions)
	{
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		footer.AddThemeConstantOverride("separation", 24);

		if (progressions.Count > 0)
		{
			int improved = progressions.Count(p => p.Player.Overall > p.OldOverall);
			int declined = progressions.Count(p => p.Player.Overall < p.OldOverall);
			footer.AddChild(UiTheme.CreateLabel($"{improved} improved  ·  {declined} declined  ·  {progressions.Count - improved - declined} unchanged",
				16, UiTheme.MutedText));
		}

		var button = new Button { Text = IsCurrentStep ? "Continue" : "Back to Hub", CustomMinimumSize = new Vector2(200, 46) };
		button.AddThemeFontSizeOverride("font_size", 19);
		button.Pressed += () =>
		{
			if (IsCurrentStep)
			{
				GameSession.FinishOffseasonStage();
				GameSession.AutoSave();
			}
			ChangeScreen("MainHub");
		};
		footer.AddChild(button);
		return footer;
	}

	private static Control HeaderRow()
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 4);
		row.AddChild(Fixed(UiTheme.CreateLabel("Player", 14, UiTheme.MutedText), NameWidth, HorizontalAlignment.Left));
		row.AddChild(Fixed(UiTheme.CreateLabel("Pos", 14, UiTheme.MutedText), PosWidth));
		row.AddChild(Fixed(UiTheme.CreateLabel("Age", 14, UiTheme.MutedText), AgeWidth));
		row.AddChild(Fixed(UiTheme.CreateLabel("OVR", 14, UiTheme.Accent), OverallWidth));
		foreach (var type in Enum.GetValues<RatingType>())
		{
			var label = Fixed(UiTheme.CreateLabel(ShortName(type), 14, UiTheme.MutedText), RatingWidth);
			label.TooltipText = type.DisplayName();
			label.MouseFilter = MouseFilterEnum.Stop;
			row.AddChild(label);
		}

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 8);
		margin.AddChild(row);
		return margin;
	}

	private Control PlayerRow(PlayerProgression progression, int index)
	{
		var player = progression.Player;

		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(index % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd, cornerRadius: 4, paddingHorizontal: 8, paddingVertical: 4));
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 4);
		panel.AddChild(row);

		var name = new HBoxContainer { CustomMinimumSize = new Vector2(NameWidth, 0) };
		var link = NegotiationUi.PlayerLink(this, player, _team, FontSize);
		link.Text = player.ShortName; // keeps long names inside the column
		name.AddChild(link);
		row.AddChild(name);

		row.AddChild(Fixed(UiTheme.CreateLabel(player.Position.Abbreviation(), FontSize), PosWidth));
		row.AddChild(Fixed(UiTheme.CreateLabel(player.Age.ToString(), FontSize), AgeWidth));
		row.AddChild(ValueWithChange(player.Overall, player.Overall - progression.OldOverall, OverallWidth, FontSize + 1, bold: true));
		foreach (var type in Enum.GetValues<RatingType>())
		{
			int value = player.Ratings.Get(type);
			row.AddChild(ValueWithChange(value, value - progression.OldRating(type), RatingWidth, FontSize - 1));
		}
		return panel;
	}

	/// <summary>"84 (+2)": the new value, then the change in green (up), red (down) or gray (no change).</summary>
	private static Control ValueWithChange(int value, int change, int width, int fontSize, bool bold = false)
	{
		var cell = new HBoxContainer { CustomMinimumSize = new Vector2(width, 0), Alignment = BoxContainer.AlignmentMode.Center };
		cell.AddThemeConstantOverride("separation", 3);
		cell.AddChild(UiTheme.CreateLabel(value.ToString(), fontSize, bold ? UiTheme.RatingColor(value) : UiTheme.Text));
		var (text, color) = change switch
		{
			> 0 => ($"(+{change})", UpColor),
			< 0 => ($"({change})", DownColor),
			_ => ("(+0)", UiTheme.MutedText),
		};
		cell.AddChild(UiTheme.CreateLabel(text, fontSize - 2, color));
		return cell;
	}

	private static Label Fixed(Label label, int width, HorizontalAlignment alignment = HorizontalAlignment.Center)
	{
		label.CustomMinimumSize = new Vector2(width, 0);
		label.HorizontalAlignment = alignment;
		return label;
	}
}
