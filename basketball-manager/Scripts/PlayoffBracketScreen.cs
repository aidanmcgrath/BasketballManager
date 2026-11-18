using System.Linq;
using Godot;

/// <summary>
/// The playoff bracket: the West's rounds on the left working inward, the East's on the right,
/// and the NBA Finals in the middle. The play-in results for each conference are shown underneath.
/// </summary>
public partial class PlayoffBracketScreen : BaseScreen
{
	private const int ColumnSeparation = 10;
	private const int FontSize = 16;

	private static readonly Color WinColor = new(0.45f, 0.85f, 0.45f);

	private Team _team = null!;
	private Playoffs? _playoffs;

	public override void _Ready()
	{
		// Normally the playoffs are underway. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		var season = league.Season;
		_playoffs = season.Playoffs;

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(BuildHeader($"{season.DisplayName} Playoff Bracket"));

		if (_playoffs is null)
		{
			content.AddChild(UiTheme.CreateLabel("The playoffs begin once the regular season is over.", 22,
				UiTheme.MutedText, HorizontalAlignment.Center));
			return;
		}

		var bracket = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		bracket.AddThemeConstantOverride("separation", ColumnSeparation);
		content.AddChild(bracket);

		// West: First Round -> Conference Finals (left to right), then the Finals,
		// then East: Conference Finals -> First Round.
		bracket.AddChild(BuildColumn("West · Round 1", PlayoffRound.FirstRound, Conference.Western, 4));
		bracket.AddChild(BuildColumn("West Semifinals", PlayoffRound.ConferenceSemifinals, Conference.Western, 2));
		bracket.AddChild(BuildColumn("West Finals", PlayoffRound.ConferenceFinals, Conference.Western, 1));
		bracket.AddChild(BuildColumn("NBA Finals", PlayoffRound.Finals, null, 1));
		bracket.AddChild(BuildColumn("East Finals", PlayoffRound.ConferenceFinals, Conference.Eastern, 1));
		bracket.AddChild(BuildColumn("East Semifinals", PlayoffRound.ConferenceSemifinals, Conference.Eastern, 2));
		bracket.AddChild(BuildColumn("East · Round 1", PlayoffRound.FirstRound, Conference.Eastern, 4));

		var playIn = new HBoxContainer();
		playIn.AddThemeConstantOverride("separation", 24);
		playIn.AddChild(BuildPlayIn(Conference.Western));
		playIn.AddChild(BuildPlayIn(Conference.Eastern));
		content.AddChild(playIn);
	}

	private Control BuildHeader(string titleText)
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 16);
		header.AddChild(row);

		var back = new Button { Text = "< Back", CustomMinimumSize = new Vector2(100, 40) };
		back.Pressed += () => ChangeScreen("MainHub");
		row.AddChild(back);

		var title = UiTheme.CreateLabel(titleText, 28, _team.Colors.TextOnPrimary);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(title);
		return header;
	}

	/// <summary>
	/// One round's column. Each series sits centered in an equal share of the height, so a series
	/// lines up halfway between the two series that feed into it.
	/// </summary>
	private Control BuildColumn(string title, PlayoffRound round, Conference? conference, int seriesCount)
	{
		var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		column.AddThemeConstantOverride("separation", 4);
		bool isFinals = round == PlayoffRound.Finals;
		column.AddChild(UiTheme.CreateLabel(title, 14, isFinals ? UiTheme.Accent : UiTheme.MutedText, HorizontalAlignment.Center));

		var slots = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		slots.AddThemeConstantOverride("separation", 0);
		column.AddChild(slots);

		for (int slot = 0; slot < seriesCount; slot++)
		{
			var holder = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
			holder.AddThemeConstantOverride("separation", 6);
			holder.AddChild(BuildSeriesBox(round, conference, slot));

			if (isFinals && _playoffs!.Champion is { } champion)
				holder.AddChild(UiTheme.CreateLabel($"{champion.Name} are champions!", 15, UiTheme.Accent, HorizontalAlignment.Center));
			slots.AddChild(holder);
		}
		return column;
	}

	/// <summary>A box with the two teams (seed, team color, abbreviation, series wins). Unknown teams show "TBD".</summary>
	private Control BuildSeriesBox(PlayoffRound round, Conference? conference, int slot)
	{
		var series = _playoffs!.SeriesAt(round, conference, slot);
		bool involvesUser = series?.Involves(_team) == true;

		var style = UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 6, paddingHorizontal: 8, paddingVertical: 6,
			border: involvesUser ? UiTheme.Accent : UiTheme.Border);
		if (round == PlayoffRound.Finals)
			style.SetBorderWidthAll(2);
		var box = new PanelContainer();
		box.AddThemeStyleboxOverride("panel", style);

		var lines = new VBoxContainer();
		lines.AddThemeConstantOverride("separation", 2);
		box.AddChild(lines);

		if (series is not null)
		{
			lines.AddChild(TeamLine(series.HigherSeed, series.WinsFor(series.HigherSeed), series.Winner));
			lines.AddChild(TeamLine(series.LowerSeed, series.WinsFor(series.LowerSeed), series.Winner));
		}
		else if (round == PlayoffRound.FirstRound && conference is { } conf && _playoffs.Qualifiers(conf).Count >= Playoffs.PlayInSeeds)
		{
			// The top seed in 1v8 and 2v7 is known; their opponent comes out of the play-in.
			var qualifiers = _playoffs.Qualifiers(conf);
			int topSeed = slot == 0 ? 1 : 2;
			lines.AddChild(TeamLine(qualifiers[topSeed - 1], null, null));
			lines.AddChild(PlaceholderLine(slot == 0 ? "8" : "7", "Play-In"));
		}
		else
		{
			lines.AddChild(PlaceholderLine("", "TBD"));
			lines.AddChild(PlaceholderLine("", "TBD"));
		}
		return box;
	}

	/// <summary>Seed, team-color swatch, abbreviation, and wins. Winners are bright, losers dimmed; the user's team is orange.</summary>
	private Control TeamLine(Team team, int? wins, Team? winner)
	{
		bool lost = winner is not null && winner != team;
		var color = team == _team ? UiTheme.Accent : lost ? UiTheme.MutedText : UiTheme.Text;

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 6);

		var seed = UiTheme.CreateLabel(_playoffs!.SeedOf(team)?.ToString() ?? "", 13, UiTheme.MutedText, HorizontalAlignment.Right);
		seed.CustomMinimumSize = new Vector2(16, 0);
		row.AddChild(seed);

		var swatch = new PanelContainer { CustomMinimumSize = new Vector2(5, 16), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		swatch.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 2));
		row.AddChild(swatch);

		var name = UiTheme.CreateLabel(team.Abbreviation, FontSize, color);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.TooltipText = team.FullName;
		name.MouseFilter = MouseFilterEnum.Stop;
		row.AddChild(name);

		var winsLabel = UiTheme.CreateLabel(wins?.ToString() ?? "", FontSize, winner == team ? WinColor : color, HorizontalAlignment.Right);
		winsLabel.CustomMinimumSize = new Vector2(18, 0);
		row.AddChild(winsLabel);
		return row;
	}

	private static Control PlaceholderLine(string seed, string text)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 6);
		var seedLabel = UiTheme.CreateLabel(seed, 13, UiTheme.MutedText, HorizontalAlignment.Right);
		seedLabel.CustomMinimumSize = new Vector2(16, 0);
		row.AddChild(seedLabel);
		row.AddChild(new Control { CustomMinimumSize = new Vector2(5, 0) });
		row.AddChild(UiTheme.CreateLabel(text, FontSize, UiTheme.MutedText));
		return row;
	}

	/// <summary>The conference's three play-in games: matchup and result (or "TBD" until known).</summary>
	private Control BuildPlayIn(Conference conference)
	{
		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 10, border: UiTheme.Border));
		var body = new VBoxContainer();
		body.AddThemeConstantOverride("separation", 2);
		card.AddChild(body);

		body.AddChild(UiTheme.CreateLabel($"{conference} Play-In", 16, UiTheme.Accent));
		foreach (var type in System.Enum.GetValues<PlayInGameType>())
		{
			var playIn = _playoffs!.PlayInGameOf(conference, type);
			string title = type switch
			{
				PlayInGameType.SevenVsEight => "7 vs 8",
				PlayInGameType.NineVsTen => "9 vs 10",
				_ => "8th Seed",
			};

			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 10);
			var titleLabel = UiTheme.CreateLabel(title, 15, UiTheme.MutedText);
			titleLabel.CustomMinimumSize = new Vector2(80, 0);
			row.AddChild(titleLabel);

			string text;
			var color = UiTheme.Text;
			if (playIn is null)
			{
				text = "TBD";
				color = UiTheme.MutedText;
			}
			else
			{
				var game = playIn.Game;
				bool involvesUser = game.Involves(_team);
				if (game.Winner is { } winner)
				{
					var loser = game.OpponentOf(winner);
					text = $"{winner.Name} def. {loser.Name}, {game.ScoreFor(winner)}-{game.ScoreFor(loser)}";
				}
				else
				{
					text = $"{game.HomeTeam.Name} vs {game.AwayTeam.Name}";
				}
				if (involvesUser)
					color = UiTheme.Accent;
			}
			row.AddChild(UiTheme.CreateLabel(text, 15, color));
			body.AddChild(row);
		}
		return card;
	}
}
