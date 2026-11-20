using System;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// The coach's profile: level and XP toward the next level, unspent perk points, and every perk with its
/// three levels. The user spends a point (earned with every level) to upgrade a perk.
/// </summary>
public partial class CoachScreen : BaseScreen
{
	/// <summary>Screen the Back button returns to. Set before opening; resets to the Coach's Office afterwards.</summary>
	public static string ReturnTo { get; set; } = "CoachOfficeScreen";

	private static readonly Color UnlockedColor = new(0.45f, 0.85f, 0.45f);
	private static readonly Color PipEmpty = new(1f, 1f, 1f, 0.12f);

	private const int PerkCardWidth = 380;

	private Coach _coach = null!;
	private Team _team = null!;
	private VBoxContainer _content = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_coach = GameSession.Coach ??= new Coach("Alex", "Smith");

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"{_coach.AddressedAs}  ·  Coaching Perks";
		title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		GetNode<Button>("%BackButton").Pressed += () =>
		{
			string screen = ReturnTo;
			ReturnTo = "CoachOfficeScreen";
			ChangeScreen(screen);
		};

		var xpHelp = new Button { Text = "How to earn XP?", CustomMinimumSize = new Vector2(170, 40) };
		xpHelp.AddThemeFontSizeOverride("font_size", 17);
		xpHelp.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		xpHelp.Pressed += ShowXpGuide;
		title.AddSibling(xpHelp);

		_content = GetNode<VBoxContainer>("%Content");
		Build();
	}

	private void Build()
	{
		foreach (var child in _content.GetChildren())
		{
			_content.RemoveChild(child);
			child.QueueFree();
		}

		_content.AddChild(BuildLevelCard());

		var grid = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = FlowContainer.AlignmentMode.Center };
		grid.AddThemeConstantOverride("h_separation", 14);
		grid.AddThemeConstantOverride("v_separation", 14);
		var cards = Enum.GetValues<CoachPerk>().Select(BuildPerkCard).ToList();
		foreach (var card in cards)
			grid.AddChild(card);
		_content.AddChild(grid);

		MatchCardHeights(cards);
	}

	/// <summary>
	/// Perk descriptions wrap to different numbers of lines, so once the cards have been laid out,
	/// every card is given the height of the tallest (the Upgrade buttons line up at the bottom).
	/// </summary>
	private async void MatchCardHeights(System.Collections.Generic.List<PanelContainer> cards)
	{
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (cards.Any(c => !IsInstanceValid(c)))
			return;
		float height = cards.Max(c => c.Size.Y);
		foreach (var card in cards)
			card.CustomMinimumSize = new Vector2(PerkCardWidth, height);
	}

	/// <summary>Level, XP bar toward the next level, and perk points left to spend.</summary>
	private Control BuildLevelCard()
	{
		var card = Card();
		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		card.AddChild(box);

		var top = new HBoxContainer();
		top.AddThemeConstantOverride("separation", 20);
		box.AddChild(top);
		top.AddChild(UiTheme.CreateLabel($"Level {_coach.Level}", 34, UiTheme.Accent));

		var (progress, needed) = _coach.LevelProgress;
		var xpText = UiTheme.CreateLabel(
			$"{Number(progress)} / {Number(needed)} XP to level {_coach.Level + 1}   ·   {Number(_coach.Experience)} career XP",
			16, UiTheme.MutedText);
		xpText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		top.AddChild(xpText);

		int points = _coach.UnspentPoints;
		top.AddChild(UiTheme.CreateLabel(
			points == 0 ? "No perk points to spend" : $"{points} perk point{(points == 1 ? "" : "s")} to spend",
			20, points > 0 ? UiTheme.Accent : UiTheme.MutedText));

		box.AddChild(CreateXpBar(progress, needed));
		return card;
	}

	/// <summary>A thin bar showing progress through the current level.</summary>
	public static ProgressBar CreateXpBar(int progress, int needed)
	{
		var bar = new ProgressBar
		{
			MinValue = 0,
			MaxValue = Math.Max(1, needed),
			Value = progress,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(0, 14),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		bar.AddThemeStyleboxOverride("background", UiTheme.CreateBox(UiTheme.RowOdd, cornerRadius: 7, border: UiTheme.Border));
		bar.AddThemeStyleboxOverride("fill", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 7));
		return bar;
	}

	/// <summary>A perk: name, level pips, what it does, each level's effect (unlocked ones in green), and an Upgrade button.</summary>
	private PanelContainer BuildPerkCard(CoachPerk perk)
	{
		int level = _coach.PerkLevel(perk);
		var card = Card();
		card.CustomMinimumSize = new Vector2(PerkCardWidth, 0);
		// Every line wraps at the same width, so a long effect can't make one card wider than the rest.
		const int textWidth = PerkCardWidth - 40;

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		card.AddChild(box);

		var heading = new HBoxContainer();
		heading.AddThemeConstantOverride("separation", 10);
		box.AddChild(heading);
		var name = UiTheme.CreateLabel(perk.DisplayName(), 22);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		heading.AddChild(name);
		heading.AddChild(LevelPips(level));

		box.AddChild(UiTheme.CreateWrappedLabel(perk.Description(), textWidth, 14, UiTheme.MutedText));
		box.AddChild(new HSeparator());

		for (int l = 1; l <= CoachPerks.MaxLevel; l++)
		{
			bool unlocked = l <= level;
			bool next = l == level + 1;
			string marker = unlocked ? "✓" : next ? "›" : " ";
			var row = UiTheme.CreateWrappedLabel($"{marker}  Level {l}:  {perk.LevelEffect(l)}", textWidth, 15,
				unlocked ? UnlockedColor : next ? UiTheme.Text : UiTheme.MutedText);
			box.AddChild(row);
		}

		// Pushes the button to the bottom when the card is stretched to match the tallest one.
		box.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

		var button = new Button
		{
			Text = level >= CoachPerks.MaxLevel ? "Maxed Out" : $"Upgrade to Level {level + 1}",
			Disabled = !_coach.CanUpgrade(perk),
			CustomMinimumSize = new Vector2(0, 40),
		};
		button.AddThemeFontSizeOverride("font_size", 17);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		if (!button.Disabled)
		{
			button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 4));
			button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.Accent.Lightened(0.1f), cornerRadius: 4));
			button.AddThemeColorOverride("font_color", Colors.Black);
			button.AddThemeColorOverride("font_hover_color", Colors.Black);
		}
		button.Pressed += () => ConfirmUpgrade(perk);
		box.AddChild(button);
		return card;
	}

	/// <summary>Perk points are permanent, so the upgrade is confirmed first.</summary>
	private void ConfirmUpgrade(CoachPerk perk)
	{
		int next = _coach.PerkLevel(perk) + 1;
		ConfirmPopup.Show(this,
			$"Upgrade {perk.DisplayName()}?",
			$"Level {next}: {perk.LevelEffect(next)}.\n\nPerk points can't be moved once they're spent.",
			confirmText: "Upgrade",
			onConfirm: () =>
			{
				if (GameSession.UpgradePerk(perk))
				{
					GameSession.AutoSave();
					Build();
				}
			});
	}

	/// <summary>Three small squares, filled for each level unlocked.</summary>
	private static Control LevelPips(int level)
	{
		var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		row.AddThemeConstantOverride("separation", 4);
		for (int l = 1; l <= CoachPerks.MaxLevel; l++)
		{
			var pip = new Panel { CustomMinimumSize = new Vector2(18, 10) };
			pip.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(l <= level ? UiTheme.Accent : PipEmpty, cornerRadius: 2));
			row.AddChild(pip);
		}
		return row;
	}

	/// <summary>"How to earn XP?" popup: what each game and milestone is worth, so the user knows what to chase.</summary>
	private void ShowXpGuide()
	{
		var popup = new PopupPanel();
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 18, border: UiTheme.Border));

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 6);
		popup.AddChild(box);
		box.AddChild(UiTheme.CreateLabel("How to Earn XP", 22, UiTheme.Accent));

		var lines = new (string What, string Xp)[]
		{
			("Regular-season win / loss", $"{CoachXp.RegularSeasonWin} / {CoachXp.RegularSeasonLoss}"),
			("Postseason win / loss", $"{CoachXp.PostseasonWin} / {CoachXp.PostseasonLoss}"),
			("Clinching a playoff seed", Number(CoachXp.PlayoffBerth)),
			("Winning the First Round", Number(CoachXp.SeriesWin(PlayoffRound.FirstRound))),
			("Winning the Conference Semifinals", Number(CoachXp.SeriesWin(PlayoffRound.ConferenceSemifinals))),
			("Winning the Conference Finals", Number(CoachXp.SeriesWin(PlayoffRound.ConferenceFinals))),
			("Winning the NBA Championship", Number(CoachXp.SeriesWin(PlayoffRound.Finals))),
			("Winning Coach of the Year", Number(AwardCalculator.CoachOfTheYearXp)),
			("Your player winning a season award", Number(AwardCalculator.PlayerAwardXp)),
			("Each of your players on All-NBA 1st / 2nd Team",
				$"{Number(AwardCalculator.AllNbaFirstTeamXp)} / {Number(AwardCalculator.AllNbaSecondTeamXp)}"),
		};
		var grid = new GridContainer { Columns = 2 };
		grid.AddThemeConstantOverride("h_separation", 40);
		grid.AddThemeConstantOverride("v_separation", 2);
		foreach (var (what, xp) in lines)
		{
			grid.AddChild(UiTheme.CreateLabel(what, 15, UiTheme.MutedText));
			grid.AddChild(UiTheme.CreateLabel($"{xp} XP", 15));
		}
		box.AddChild(grid);
		var close = new Button { Text = "Close", CustomMinimumSize = new Vector2(140, 40), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		close.Pressed += popup.Hide;
		box.AddChild(close);

		AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		UiTheme.ShowFitted(popup);
	}

	private static PanelContainer Card()
	{
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 20, paddingVertical: 14, border: UiTheme.Border));
		return card;
	}

	private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
