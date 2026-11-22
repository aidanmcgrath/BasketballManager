using System.Linq;
using Godot;

/// <summary>
/// Awards Race: the current top 5 for MVP, Defensive Player of the Year, Rookie of the Year, Sixth Man of the Year
/// and Coach of the Year, using the same formulas that decide the real awards at season's end (All-NBA teams aren't
/// shown). Each contender has a one-line case (their key stats or team record). Reached from the League page.
/// </summary>
public partial class AwardsRaceScreen : BaseScreen
{
	private const int CardWidth = 388;
	private static readonly Color YoursColor = new(0.45f, 0.85f, 0.45f);

	private League _league = null!;
	private Team _team = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		_league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= _league.Teams[0];
		var season = _league.Season;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"{season.DisplayName} Awards Race";
		title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("LeagueScreen");

		var content = GetNode<VBoxContainer>("%Content");
		if (!season.Games.Any(g => g.IsPlayed))
		{
			content.AddChild(UiTheme.CreateLabel("The race begins on opening night. Check back once the season is underway.",
				20, UiTheme.MutedText, HorizontalAlignment.Center));
			return;
		}

		string when = season.IsRegularSeasonComplete ? "Final regular-season standings" : "Updated after every game";
		content.AddChild(UiTheme.CreateLabel(
			$"{when}  ·  Players need to have played most of their team's games to qualify",
			16, UiTheme.MutedText, HorizontalAlignment.Center));

		var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		grid.AddThemeConstantOverride("h_separation", 14);
		grid.AddThemeConstantOverride("v_separation", 14);
		content.AddChild(grid);
		foreach (var race in AwardCalculator.Race(_league, _team))
			grid.AddChild(BuildRaceCard(race));
	}

	/// <summary>One award: its name, then the top contenders (rank, name, team, and their case).</summary>
	private Control BuildRaceCard(AwardRace race)
	{
		var card = new PanelContainer { CustomMinimumSize = new Vector2(CardWidth, 0) };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 12, border: UiTheme.Border));

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		card.AddChild(box);
		box.AddChild(UiTheme.CreateLabel(race.Type.DisplayName(), 20, UiTheme.Accent));
		box.AddChild(new HSeparator());

		if (race.Leaders.Count == 0)
			box.AddChild(UiTheme.CreateLabel("No contenders yet", 15, UiTheme.MutedText));
		for (int i = 0; i < race.Leaders.Count; i++)
			box.AddChild(BuildEntry(i + 1, race.Leaders[i]));
		return card;
	}

	/// <summary>
	/// A contender: rank, name (green if it's the user or one of their players), a tag in their team's colors,
	/// and their case on the line below.
	/// </summary>
	private Control BuildEntry(int rank, AwardRaceEntry entry)
	{
		var team = _league.Teams.FirstOrDefault(t => t.Abbreviation == entry.TeamAbbreviation);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 10);

		var rankLabel = UiTheme.CreateLabel(rank.ToString(), rank == 1 ? 22 : 18, rank == 1 ? UiTheme.Accent : UiTheme.MutedText,
			HorizontalAlignment.Center);
		rankLabel.CustomMinimumSize = new Vector2(24, 0);
		rankLabel.VerticalAlignment = VerticalAlignment.Top;
		row.AddChild(rankLabel);

		var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		text.AddThemeConstantOverride("separation", 0);
		row.AddChild(text);

		var nameRow = new HBoxContainer();
		nameRow.AddThemeConstantOverride("separation", 8);
		text.AddChild(nameRow);
		var name = UiTheme.CreateLabel(entry.Name, 17, entry.IsUsers ? YoursColor : UiTheme.Text);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.ClipText = true;
		nameRow.AddChild(name);

		var tag = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		tag.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team?.Colors.Primary ?? UiTheme.RowEven, cornerRadius: 3, paddingHorizontal: 6, paddingVertical: 1));
		tag.AddChild(UiTheme.CreateLabel(entry.TeamAbbreviation, 12, team?.Colors.TextOnPrimary ?? UiTheme.Text));
		nameRow.AddChild(tag);

		text.AddChild(UiTheme.CreateWrappedLabel(entry.Detail, CardWidth - 32 - 34, 13, UiTheme.MutedText));
		return row;
	}
}
