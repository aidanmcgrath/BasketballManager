using System.Globalization;
using System.Linq;
using Godot;

public partial class RosterScreen : BaseScreen
{
	private const int FontSize = 17;
	private const int RowPaddingHorizontal = 14;
	private const int RowPaddingVertical = 4;

	/// <summary>Fixed width for player names plus an injury tag; fits the longest generated names.</summary>
	private const int NameWidth = 300;

	/// <summary>
	/// Columns after Name, in order. Each has a minimum width, and they share any extra
	/// space evenly so the table fills the screen.
	/// </summary>
	private static readonly (string Header, int MinWidth)[] Columns =
	{
		("Pos", 60),
		("OVR", 60),
		("Age", 60),
		("PPG", 70),
		("APG", 70),
		("RPG", 70),
		("Salary", 110),
		("Contract", 100),
		("Morale", 80),
		("", 90), // Release button (not sortable)
	};

	private const int MoraleColumn = 8;
	private const int ReleaseColumn = 9;

	/// <summary>Shown in stat columns for players who haven't played yet this season.</summary>
	private const string NoStat = "—";

	/// <summary>Column index used for the Name column when sorting (the others use their index in <see cref="Columns"/>).</summary>
	private const int NameColumn = -1;
	private const int OverallColumn = 1;

	/// <summary>
	/// Columns whose first click sorts ascending (A-Z, PG to C, youngest first).
	/// Everything else starts with the highest value first.
	/// </summary>
	private static readonly int[] AscendingFirstColumns = { NameColumn, 0, 2 };

	// The sort is remembered for the rest of the session, so coming back keeps the same order.
	private static int _sortColumn = OverallColumn;

	/// <summary>Screen the Back button goes to (set by screens that link here); the hub if null.</summary>
	public static string? ReturnTo { get; set; }
	private static bool _sortDescending = true;

	private Team _team = null!;
	private Season _season = null!;
	private Control? _moraleHeader;

	public override void _Ready()
	{
		// Normally a team has been picked already. Falling back to the first team lets
		// this scene be run on its own with F6 for testing.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;

		SetUpHeader();
		BuildColumnHeaders();
		BuildPlayerRows();

		if (Tutorial.Step == TutorialStep.OpenRoster)
			Tutorial.Advance(TutorialStep.ViewPlayer);
		if (Tutorial.Step == TutorialStep.ViewPlayer)
			ShowViewPlayerTip();
		// Reloaded after already opening a card: pick up with the morale tip.
		else if (Tutorial.Step == TutorialStep.LeaveRoster)
			ShowMoraleTip();
	}

	// Tour tip size on this screen. It sits on the right; during the tour the player card opens on the left beside it.
	private const int TipWidth = 560;
	private const int TipFont = 17;
	private static readonly Vector2 TipImage = new(130, 160);

	/// <summary>True once this visit's morale tip has come up (after the first player card is closed).</summary>
	private bool _moraleTipShown;

	// Coach Johnson's tour on this screen, in order:
	//   1. "Here's the whole roster... click any player's name."
	//   2. (card open) "...Close the player details when you're ready."
	//   3. (card closed) the Morale column, its heading lit up, then Next.
	//   4. "Once you're finished, hit Back", with the Back button lit up.

	private void ShowViewPlayerTip() =>
		CoachTip.Show(this, TipCorner.BottomRight, TipWidth, Tutorial.Welcome, Tutorial.ViewPlayerText,
			fontSize: TipFont, imageSize: TipImage);

	private void ShowPlayerCardTip() =>
		CoachTip.Show(this, TipCorner.BottomRight, TipWidth, Tutorial.Shrug, Tutorial.PlayerCardText,
			fontSize: TipFont, imageSize: TipImage);

	private void ShowMoraleTip()
	{
		_moraleTipShown = true;
		CoachTip.Show(this, TipCorner.BottomRight, TipWidth, Tutorial.Confident, Tutorial.MoraleText,
				"Next", ShowLeaveRosterTip, fontSize: TipFont, imageSize: TipImage)
			.Highlight(_moraleHeader);
	}

	private void ShowLeaveRosterTip() =>
		CoachTip.Show(this, TipCorner.BottomRight, TipWidth, Tutorial.HandInPocket, Tutorial.LeaveRosterText,
				fontSize: TipFont, imageSize: TipImage)
			.Highlight(GetNode<Button>("%BackButton"));

	/// <summary>Opens a player's ratings card (and, during the tour, moves it along).</summary>
	private void OpenPlayerCard(Player player)
	{
		bool touring = Tutorial.Step is TutorialStep.ViewPlayer or TutorialStep.LeaveRoster;
		var popup = PlayerStatsPopup.Show(this, player, _team);
		if (!touring)
			return;

		// Keep the card clear of Coach Johnson's tip: move it to the left edge once it has been sized and centered.
		Callable.From(() => Callable.From(() =>
		{
			if (IsInstanceValid(popup) && popup.Visible)
				popup.Position = new Vector2I(20, popup.Position.Y);
		}).CallDeferred()).CallDeferred();

		if (Tutorial.Step == TutorialStep.ViewPlayer)
			Tutorial.Advance(TutorialStep.LeaveRoster);

		// Until the morale tip has come up, each card gets the "close it when you're ready" tip, and closing
		// it brings up the morale tip. After that, cards come and go without changing his tip.
		if (_moraleTipShown)
			return;
		ShowPlayerCardTip();
		popup.PopupHide += () =>
		{
			if (IsInstanceValid(this) && Tutorial.Step == TutorialStep.LeaveRoster && !_moraleTipShown)
				Callable.From(ShowMoraleTip).CallDeferred();
		};
	}

	private void SetUpHeader()
	{
		var primary = _team.Colors.Primary;
		var textColor = _team.Colors.TextOnPrimary;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));

		var teamName = GetNode<Label>("%TeamNameLabel");
		teamName.Text = $"{_team.FullName} Roster";
		teamName.AddThemeColorOverride("font_color", textColor);

		var payrollLabel = GetNode<Label>("%PayrollLabel");
		payrollLabel.AddThemeColorOverride("font_color", textColor);
		payrollLabel.GetParent().AddChild(SalaryCapPopup.CreateButton(this, _team));
		SetUpPayroll();

		var backButton = GetNode<Button>("%BackButton");
		// Back returns to wherever the roster was opened from (the hub, or an offseason screen).
		backButton.Pressed += () =>
		{
			string target = ReturnTo ?? "MainHub";
			ReturnTo = null;
			ChangeScreen(target);
		};
	}

	private void SetUpPayroll() =>
		GetNode<Label>("%PayrollLabel").Text =
			$"{_team.Roster.Count} / {FreeAgencyManager.MaxRosterSize} players   ·   " +
			$"Payroll: ${_team.Payroll.ToString("0.0", CultureInfo.InvariantCulture)}M ({SalaryCap.Status(_team).ToLowerInvariant()})";

	/// <summary>Clickable column headings. The sorted column is highlighted with a ▲/▼ arrow.</summary>
	private void BuildColumnHeaders()
	{
		var container = GetNode<VBoxContainer>("%ColumnHeaders");
		ClearChildren(container);

		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel", CreateRowStyle(new Color(0, 0, 0, 0)));
		var cells = Columns.Select((c, i) => i == ReleaseColumn
			? new Control()
			: (Control)CreateSortButton(c.Header, i, HorizontalAlignment.Center)).ToArray();
		_moraleHeader = cells[MoraleColumn]; // pointed out during Coach Johnson's tour
		header.AddChild(BuildCells(CreateSortButton("Name", NameColumn, HorizontalAlignment.Left), cells));
		container.AddChild(header);
	}

	private Button CreateSortButton(string text, int column, HorizontalAlignment alignment)
	{
		bool sorted = column == _sortColumn;
		var button = new Button
		{
			Text = sorted ? $"{text} {(_sortDescending ? "▼" : "▲")}" : text,
			Flat = true,
			Alignment = alignment,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		button.AddThemeFontSizeOverride("font_size", FontSize);
		var color = sorted ? UiTheme.Accent : UiTheme.MutedText;
		button.AddThemeColorOverride("font_color", color);
		button.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
		button.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
		button.AddThemeColorOverride("font_focus_color", color);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		// No padding, so the heading lines up with the cells below it.
		foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
			button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
		button.Pressed += () => OnHeaderPressed(column);
		return button;
	}

	/// <summary>Clicking the sorted column flips the direction; clicking another column sorts by it.</summary>
	private void OnHeaderPressed(int column)
	{
		if (column == _sortColumn)
		{
			_sortDescending = !_sortDescending;
		}
		else
		{
			_sortColumn = column;
			_sortDescending = !AscendingFirstColumns.Contains(column);
		}

		// Rebuilt after this click finishes, since it removes the button that was pressed.
		Callable.From(() =>
		{
			BuildColumnHeaders();
			BuildPlayerRows();
		}).CallDeferred();
	}

	/// <summary>
	/// The value a player is sorted by in <paramref name="column"/>, or null if they have none
	/// (season stats before their first game). Players without a value always go last.
	/// </summary>
	private System.IComparable? SortKey(Player player, int column)
	{
		var stats = _season.StatsFor(player);
		double? PerGame(System.Func<PlayerSeasonStats, double> value) =>
			stats is null || stats.GamesPlayed == 0 ? null : value(stats);

		return column switch
		{
			NameColumn => $"{player.LastName} {player.FirstName}",
			0 => (int)player.Position,
			1 => player.Overall,
			2 => player.Age,
			3 => PerGame(s => s.PointsPerGame),
			4 => PerGame(s => s.AssistsPerGame),
			5 => PerGame(s => s.ReboundsPerGame),
			6 => player.Salary,
			7 => player.ContractYearsRemaining,
			MoraleColumn => player.Morale,
			_ => player.Overall,
		};
	}

	/// <summary>The roster in the chosen order; ties go to the higher overall.</summary>
	private System.Collections.Generic.List<Player> SortedRoster()
	{
		var withKeys = _team.Roster.Select(p => (Player: p, Key: SortKey(p, _sortColumn))).ToList();
		var ordered = withKeys.OrderBy(x => x.Key is null); // players with no value last
		ordered = _sortDescending
			? ordered.ThenByDescending(x => x.Key)
			: ordered.ThenBy(x => x.Key);
		return ordered
			.ThenByDescending(x => x.Player.Overall)
			.ThenBy(x => x.Player.Position)
			.Select(x => x.Player)
			.ToList();
	}

	private static void ClearChildren(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	private void BuildPlayerRows()
	{
		var rows = GetNode<VBoxContainer>("%RosterRows");
		// Releasing someone or re-sorting rebuilds the rows: stay scrolled where the user was.
		UiTheme.PreserveScroll(rows.GetParent<ScrollContainer>());
		ClearChildren(rows);
		var players = SortedRoster();
		var today = UiTheme.GameDate;

		for (int i = 0; i < players.Count; i++)
		{
			var player = players[i];

			// Wrapping the link keeps its clickable area to the text, not the whole column.
			var nameCell = new HBoxContainer();
			nameCell.AddThemeConstantOverride("separation", 8);
			nameCell.AddChild(CreateNameLink(player));
			if (player.IsRookie)
				nameCell.AddChild(UiTheme.CreateRookieTag(FontSize - 2));
			if (player.IsInjuredOn(today))
				nameCell.AddChild(UiTheme.CreateInjuryTag(player.Injury!, today));

			var stats = _season.StatsFor(player);

			var row = new PanelContainer();
			row.AddThemeStyleboxOverride("panel", CreateRowStyle(i % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd));
			row.AddChild(BuildCells(nameCell,
				CellLabel(player.Position.Abbreviation()),
				CellLabel(player.Overall.ToString(), UiTheme.RatingColor(player.Overall)),
				CellLabel(player.Age.ToString()),
				StatLabel(stats, s => s.PointsPerGame),
				StatLabel(stats, s => s.AssistsPerGame),
				StatLabel(stats, s => s.ReboundsPerGame),
				CellLabel(player.SalaryDisplay),
				CellLabel(player.ContractDisplay),
				MoraleLabel(player),
				CreateReleaseButton(player)));
			rows.AddChild(row);
		}
	}

	/// <summary>
	/// Morale as a percentage: red when low (under 40%), green when high (70%+), plain in between. Hovering
	/// shows the minutes he expects.
	/// </summary>
	private static Label MoraleLabel(Player player)
	{
		int morale = (int)System.Math.Round(player.Morale);
		var color = morale < 40 ? UiTheme.Injury : morale >= 70 ? new Color(0.45f, 0.85f, 0.45f) : UiTheme.Text;
		var label = CellLabel($"{morale}%", color);
		int expected = global::Morale.ExpectedMinutes(player);
		label.TooltipText = expected > 0
			? $"Expects about {expected} minutes a game. Wins, losses and playing time change morale."
			: "Wins, losses and playing time change morale.";
		label.MouseFilter = MouseFilterEnum.Stop;
		return label;
	}

	private Button CreateReleaseButton(Player player)
	{
		var button = new Button
		{
			Text = "Release",
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		button.AddThemeFontSizeOverride("font_size", 14);
		button.AddThemeColorOverride("font_color", UiTheme.Injury);
		button.AddThemeColorOverride("font_hover_color", Colors.White);
		button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(new Color(0, 0, 0, 0), cornerRadius: 4, border: UiTheme.Injury with { A = 0.5f }));
		button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.Injury, cornerRadius: 4));
		button.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.Injury.Darkened(0.15f), cornerRadius: 4));
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		button.Pressed += () => OnReleasePressed(player);
		return button;
	}

	/// <summary>Asks to confirm, then releases the player (or explains why the roster is too small to).</summary>
	private void OnReleasePressed(Player player)
	{
		if (!RosterMoves.CanRelease(_team))
		{
			ConfirmPopup.Show(this, "Roster Too Small",
				$"You need at least {RosterMoves.MinRosterSize} players. Sign someone first (My Team → Free Agency), " +
				$"then release {player.FullName}.",
				confirmText: "OK", cancelText: null);
			return;
		}

		string message = $"{player.FullName} will become a free agent, and any team can sign him. " +
			(player.ContractYearsRemaining > 0
				? $"You still owe him the rest of his contract: {player.SalaryDisplay} per year stays on your cap as dead money " +
				  $"for {(player.ContractYearsRemaining > 1 ? $"{player.ContractYearsRemaining} seasons" : _season.Offseason is null ? "the rest of this season" : "next season")}."
				: "His contract is up, so nothing stays on your cap.");
		if (player.AssignedMinutes > 0)
			message += $" He plays {player.AssignedMinutes} minutes a game, so Coach Johnson will redo your rotation.";
		message += " This can't be undone.";

		ConfirmPopup.Show(this, $"Release {player.FullName}?", message, "Release", "Keep Him", () =>
		{
			GameSession.ReleasePlayer(player);
			Callable.From(() =>
			{
				SetUpPayroll();
				BuildPlayerRows();
			}).CallDeferred();
		}, destructive: true);
	}

	private LinkButton CreateNameLink(Player player)
	{
		var link = new LinkButton
		{
			Text = player.FullName,
			Underline = LinkButton.UnderlineMode.OnHover,
			FocusMode = FocusModeEnum.All,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		link.AddThemeFontSizeOverride("font_size", FontSize);
		link.AddThemeColorOverride("font_color", UiTheme.Text);
		link.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
		link.AddThemeColorOverride("font_focus_color", UiTheme.Accent);
		link.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
		link.Pressed += () => OpenPlayerCard(player);
		return link;
	}

	/// <summary>
	/// Lays out one row: a fixed-width name cell, then one cell per entry in <see cref="Columns"/>.
	/// Headers and player rows both go through here so the columns line up.
	/// </summary>
	private static HBoxContainer BuildCells(Control name, params Control[] cells)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);

		name.CustomMinimumSize = new Vector2(NameWidth, 0);
		row.AddChild(name);

		for (int i = 0; i < cells.Length; i++)
		{
			var cell = cells[i];
			cell.CustomMinimumSize = new Vector2(Columns[i].MinWidth, 0);
			cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			if (cell is Label label)
				label.HorizontalAlignment = HorizontalAlignment.Center;
			row.AddChild(cell);
		}
		return row;
	}

	private static Label CellLabel(string text, Color? color = null) => UiTheme.CreateLabel(text, FontSize, color);

	/// <summary>A per-game average to one decimal (e.g. "18.4"), or a dash if the player hasn't played yet.</summary>
	private static Label StatLabel(PlayerSeasonStats? stats, System.Func<PlayerSeasonStats, double> perGame) =>
		stats is null || stats.GamesPlayed == 0
			? CellLabel(NoStat, UiTheme.MutedText)
			: CellLabel(perGame(stats).ToString("0.0", CultureInfo.InvariantCulture));

	private static StyleBoxFlat CreateRowStyle(Color background) =>
		UiTheme.CreateBox(background, cornerRadius: 4, paddingHorizontal: RowPaddingHorizontal, paddingVertical: RowPaddingVertical);
}
