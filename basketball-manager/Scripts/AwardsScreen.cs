using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// First step of the offseason: the season's awards, presented one at a time (MVP first, Coach of the Year
/// last). Each one shows the winner, their team, a note about their season, their stat line, how many times
/// they've won it, and the runners-up. After the last award, the offseason moves on to retirements.
/// Opened again later (from the hub), it's a read-only look back.
/// </summary>
public partial class AwardsScreen : BaseScreen
{
	private static readonly Color YoursColor = new(0.45f, 0.85f, 0.45f);

	private League _league = null!;
	private Team _team = null!;
	private Offseason _offseason = null!;
	private VBoxContainer _content = null!;
	private int _index;

	/// <summary>True while this is the current offseason step (finishing it moves on to retirements).</summary>
	private bool IsCurrentStep => _offseason.Stage == OffseasonStage.Awards;

	public override void _Ready()
	{
		// Normally reached from the hub once the offseason starts. The fallbacks let this scene be run on its own with F6.
		_league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= _league.Teams[0];
		var season = _league.Season;
		if (season.Offseason is null)
		{
			if (!season.IsRegularSeasonComplete)
				GameSession.SimulateThrough(season.Games[^1].Date);
			GameSession.EnsurePlayoffsStarted();
			GameSession.SimulateRestOfPlayoffs();
			GameSession.StartOffseason();
		}
		_offseason = season.Offseason!;
		_content = GetNode<VBoxContainer>("%Content");
		ShowAward(0);
	}

	private void ShowAward(int index)
	{
		_index = index;
		foreach (var child in _content.GetChildren())
		{
			_content.RemoveChild(child);
			child.QueueFree();
		}

		var awards = _offseason.Awards;
		_content.AddChild(BuildHeader(awards.Count == 0 ? "" : $"{index + 1} of {awards.Count}"));

		var center = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		_content.AddChild(center);
		if (awards.Count == 0)
			center.AddChild(UiTheme.CreateLabel("No awards were handed out this season.", 22, UiTheme.MutedText));
		else
		{
			var award = awards[index];
			var card = award.Members.Count > 0 ? BuildTeamCard(award) : BuildAwardCard(award);
			center.AddChild(card);
			// A quick fade-in for each reveal.
			card.Modulate = new Color(1, 1, 1, 0);
			CreateTween().TweenProperty(card, "modulate:a", 1.0f, 0.35);
		}

		_content.AddChild(BuildFooter(awards.Count));
	}

	private Control BuildHeader(string progress)
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 16, paddingVertical: 8));
		var row = new HBoxContainer();
		header.AddChild(row);
		var title = UiTheme.CreateLabel($"{_league.Season.DisplayName} NBA Awards", 28, _team.Colors.TextOnPrimary);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(title);
		row.AddChild(UiTheme.CreateLabel(progress, 18, _team.Colors.TextOnPrimary with { A = 0.85f }));
		return header;
	}

	/// <summary>The award, the winner and their team, a note, their stats, career count, XP and runners-up.</summary>
	private Control BuildAwardCard(AwardResult award)
	{
		var team = _league.Teams.FirstOrDefault(t => t.Abbreviation == award.TeamAbbreviation);
		var teamColor = team?.Colors.Primary ?? UiTheme.Accent;

		var style = UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 12, paddingHorizontal: 40, paddingVertical: 26, border: UiTheme.Border);
		style.BorderColor = teamColor;
		style.BorderWidthTop = 6;
		var card = new PanelContainer { CustomMinimumSize = new Vector2(900, 0) };
		card.AddThemeStyleboxOverride("panel", style);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 10);
		card.AddChild(box);

		box.AddChild(UiTheme.CreateLabel(award.Type.DisplayName().ToUpperInvariant(), 24, UiTheme.Accent, HorizontalAlignment.Center));
		box.AddChild(UiTheme.CreateLabel(award.WinnerName, 46, UiTheme.Text, HorizontalAlignment.Center));

		// "Point Guard  ·  Boston Celtics" on a bar in the team's colors.
		var teamRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		teamRow.AddThemeConstantOverride("separation", 12);
		box.AddChild(teamRow);
		var teamTag = new PanelContainer();
		teamTag.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(teamColor, cornerRadius: 6, paddingHorizontal: 16, paddingVertical: 5, border: UiTheme.Border));
		teamTag.AddChild(UiTheme.CreateLabel($"{award.Role}  ·  {team?.FullName ?? award.TeamAbbreviation}", 18,
			team?.Colors.TextOnPrimary ?? Colors.Black));
		teamRow.AddChild(teamTag);
		if (award.IsUsers)
		{
			teamRow.AddChild(UiTheme.CreateLabel(award.Type.IsCoachAward() ? "That's you, Coach!" : "Your player!",
				18, YoursColor));
		}

		box.AddChild(UiTheme.CreateWrappedLabel(award.Note, 820, 18, UiTheme.MutedText, HorizontalAlignment.Center));

		box.AddChild(new HSeparator());
		box.AddChild(BuildStats(award));
		box.AddChild(new HSeparator());

		string career = award.CareerCount == 1
			? $"First career {award.Type.ShortName()}"
			: $"{AwardCalculator.Ordinal(award.CareerCount)} career {award.Type.ShortName()}";
		box.AddChild(UiTheme.CreateLabel(career, 18, UiTheme.Accent, HorizontalAlignment.Center));

		if (award.XpEarned > 0)
		{
			box.AddChild(UiTheme.CreateLabel($"+{award.XpEarned.ToString("N0", CultureInfo.InvariantCulture)} Coach XP",
				17, YoursColor, HorizontalAlignment.Center));
		}

		if (award.Finalists.Count > 0)
		{
			box.AddChild(UiTheme.CreateLabel($"Also in the running:  {string.Join("  ·  ", award.Finalists)}",
				15, UiTheme.MutedText, HorizontalAlignment.Center));
		}
		return card;
	}

	/// <summary>An All-NBA team: the title, then all five players side by side.</summary>
	private Control BuildTeamCard(AwardResult award)
	{
		var style = UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 12, paddingHorizontal: 28, paddingVertical: 24, border: UiTheme.Border);
		style.BorderColor = UiTheme.Accent;
		style.BorderWidthTop = 6;
		var card = new PanelContainer { CustomMinimumSize = new Vector2(1100, 0) };
		card.AddThemeStyleboxOverride("panel", style);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 16);
		card.AddChild(box);
		box.AddChild(UiTheme.CreateLabel(award.Type.DisplayName().ToUpperInvariant(), 30, UiTheme.Accent, HorizontalAlignment.Center));

		var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		row.AddThemeConstantOverride("separation", 12);
		box.AddChild(row);
		foreach (var member in award.Members)
			row.AddChild(BuildMemberCard(member));

		if (award.Note.Length > 0)
			box.AddChild(UiTheme.CreateLabel(award.Note, 18, YoursColor, HorizontalAlignment.Center));
		if (award.XpEarned > 0)
		{
			box.AddChild(UiTheme.CreateLabel($"+{award.XpEarned.ToString("N0", CultureInfo.InvariantCulture)} Coach XP",
				17, YoursColor, HorizontalAlignment.Center));
		}
		return card;
	}

	/// <summary>
	/// One All-NBA player: his slot (G / F / C), name, team bar, points / rebounds / assists, and how many
	/// times he's made this team. The user's players get a green border.
	/// </summary>
	private Control BuildMemberCard(AwardTeamMember member)
	{
		const int width = 196;
		var team = _league.Teams.FirstOrDefault(t => t.Abbreviation == member.TeamAbbreviation);
		var teamColor = team?.Colors.Primary ?? UiTheme.Accent;

		var style = UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 8, paddingHorizontal: 12, paddingVertical: 12,
			border: member.IsUsers ? YoursColor : UiTheme.Border);
		if (member.IsUsers)
			style.SetBorderWidthAll(2);
		var card = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
		card.AddThemeStyleboxOverride("panel", style);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		card.AddChild(box);

		box.AddChild(UiTheme.CreateLabel(member.Slot == "G" ? "GUARD" : member.Slot == "F" ? "FORWARD" : "CENTER",
			13, UiTheme.MutedText, HorizontalAlignment.Center));
		// Long names (e.g. Shai Gilgeous-Alexander) wrap onto a second line instead of widening the card.
		var name = UiTheme.CreateWrappedLabel(member.Name, width - 24, 20, UiTheme.Text, HorizontalAlignment.Center);
		name.CustomMinimumSize = new Vector2(width - 24, 52);
		name.VerticalAlignment = VerticalAlignment.Center;
		box.AddChild(name);

		var teamTag = new PanelContainer();
		teamTag.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(teamColor, cornerRadius: 4, paddingHorizontal: 8, paddingVertical: 3));
		teamTag.AddChild(UiTheme.CreateLabel($"{member.Position}  ·  {team?.Name ?? member.TeamAbbreviation}", 14,
			team?.Colors.TextOnPrimary ?? Colors.Black, HorizontalAlignment.Center));
		box.AddChild(teamTag);

		var stats = new HBoxContainer();
		foreach (var stat in member.Stats)
		{
			var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			cell.AddThemeConstantOverride("separation", -2);
			cell.AddChild(UiTheme.CreateLabel(stat.Value, 20, UiTheme.Text, HorizontalAlignment.Center));
			cell.AddChild(UiTheme.CreateLabel(stat.Label, 12, UiTheme.MutedText, HorizontalAlignment.Center));
			stats.AddChild(cell);
		}
		box.AddChild(stats);

		string count = member.CareerCount == 1 ? "First selection" : $"{AwardCalculator.Ordinal(member.CareerCount)} selection";
		box.AddChild(UiTheme.CreateLabel(count, 14, UiTheme.Accent, HorizontalAlignment.Center));
		if (member.IsUsers)
			box.AddChild(UiTheme.CreateLabel("Your player!", 14, YoursColor, HorizontalAlignment.Center));
		return card;
	}

	/// <summary>Evenly spaced stat tiles: the value large, its label small underneath.</summary>
	private static Control BuildStats(AwardResult award)
	{
		var row = new HBoxContainer();
		foreach (var stat in award.Stats)
		{
			var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			cell.AddThemeConstantOverride("separation", -2);
			cell.AddChild(UiTheme.CreateLabel(stat.Value, 26, UiTheme.Text, HorizontalAlignment.Center));
			cell.AddChild(UiTheme.CreateLabel(stat.Label, 13, UiTheme.MutedText, HorizontalAlignment.Center));
			row.AddChild(cell);
		}
		return row;
	}

	private Control BuildFooter(int count)
	{
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		footer.AddThemeConstantOverride("separation", 16);

		if (_index > 0)
			footer.AddChild(FooterButton("Previous", () => ShowAward(_index - 1)));

		bool last = _index >= count - 1;
		if (!last)
		{
			var next = FooterButton("Next Award", () => ShowAward(_index + 1));
			footer.AddChild(next);
		}
		else
		{
			footer.AddChild(FooterButton(IsCurrentStep ? "Continue" : "Back to Hub", OnFinished));
		}
		return footer;
	}

	private static Button FooterButton(string text, System.Action onPressed)
	{
		var button = new Button { Text = text, CustomMinimumSize = new Vector2(220, 48) };
		button.AddThemeFontSizeOverride("font_size", 19);
		button.Pressed += onPressed;
		return button;
	}

	/// <summary>
	/// Finishes the step and moves on to retirements (or just returns to the hub when looking back).
	/// If an award leveled the coach up, the level-up popup comes first.
	/// </summary>
	private void OnFinished()
	{
		if (!IsCurrentStep)
		{
			ChangeScreen("MainHub");
			return;
		}

		GameSession.FinishOffseasonStage();
		GameSession.AutoSave();

		if (GameSession.RecentLevelsGained > 0 && GameSession.Coach is { } coach
			&& _offseason.Awards.Any(a => a.XpEarned > 0))
		{
			bool viewingPerks = false;
			var popup = LevelUpPopup.Show(this, coach, () =>
			{
				viewingPerks = true;
				CoachScreen.ReturnTo = "RetirementScreen";
				ChangeScreen("CoachScreen");
			});
			popup.PopupHide += () => Callable.From(() => { if (!viewingPerks) ChangeScreen("RetirementScreen"); }).CallDeferred();
			return;
		}
		ChangeScreen("RetirementScreen");
	}
}
