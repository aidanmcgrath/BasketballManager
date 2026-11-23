using System.Linq;
using Godot;

/// <summary>
/// Offseason step: the draft. Every time this screen is up, the user is on the clock (other teams' picks are
/// made automatically). Left: the available prospects in projected order with their scouted OVR ranges
/// (true ratings are hidden until a player is drafted). Right: the draft board, showing every pick so far.
/// </summary>
public partial class DraftScreen : BaseScreen
{
	private const int FontSize = 15;

	// Prospect columns after the name.
	private const int ProjWidth = 44;
	private const int PosWidth = 44;
	private const int AgeWidth = 44;
	private const int HeightWidth = 54;
	private const int RangeWidth = 100;

	private League _league = null!;
	private Team _team = null!;
	private Draft _draft = null!;
	private DraftProspect? _selected;

	private Label _status = null!;
	private Label _yourPicks = null!;
	private Label _leftTitle = null!;
	private MarginContainer _prospectHeader = null!;

	// Prospect list sort: projected order to begin with; every column heading sorts.
	private static readonly ListSort Sort = new("Proj");
	private VBoxContainer _prospectList = null!;
	private VBoxContainer _actionBar = null!;
	private ScrollContainer _boardScroll = null!;
	private VBoxContainer _board = null!;
	private Button _continueButton = null!;

	/// <summary>
	/// Set by screens that open a preview of the draft before the Draft step (where Back returns to).
	/// Ignored once the Draft step has been reached.
	/// </summary>
	public static string? PreviewReturnTo { get; set; }

	/// <summary>True when looking ahead at the draft class from an earlier offseason step (read-only).</summary>
	private bool _preview;

	private Position? _positionFilter;
	private HBoxContainer _filters = null!;

	private bool IsCurrentStep => !_preview && _league.Season.Offseason!.Stage == OffseasonStage.Draft;
	private bool UserOnClock => _draft.CurrentPick?.Team == _team;
	private bool RosterFull => _team.Roster.Count >= FreeAgencyManager.MaxRosterSize;

	public override void _Ready()
	{
		// Normally reached from the hub. The fallbacks let this scene be run on its own with F6.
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
		_preview = PreviewReturnTo is not null && season.Offseason!.Stage < OffseasonStage.Draft;
		if (_preview)
		{
			// Just looking: create the draft class if needed, but don't make any picks.
			_draft = GameSession.EnsureDraftCreated()!;
		}
		else
		{
			PreviewReturnTo = null;
			while (season.Offseason!.Stage < OffseasonStage.Draft)
				GameSession.FinishOffseasonStage();
			GameSession.EnsureOffseasonStepStarted();
			_draft = season.Offseason.Draft!;
		}

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(BuildHeader());

		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 20);
		content.AddChild(body);

		// Left: available prospects and the pick button.
		var left = CreateCard(body);
		left.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
		var titleRow = new HBoxContainer();
		_leftTitle = UiTheme.CreateLabel("AVAILABLE PROSPECTS", 15, UiTheme.Accent);
		_leftTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		titleRow.AddChild(_leftTitle);
		_yourPicks = UiTheme.CreateLabel("", 14, UiTheme.MutedText);
		titleRow.AddChild(_yourPicks);
		left.AddChild(titleRow);
		_filters = new HBoxContainer();
		_filters.AddThemeConstantOverride("separation", 6);
		left.AddChild(_filters);
		_prospectHeader = new MarginContainer();
		_prospectHeader.AddThemeConstantOverride("margin_left", 10);
		_prospectHeader.AddThemeConstantOverride("margin_right", 10);
		left.AddChild(_prospectHeader);
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		left.AddChild(scroll);
		_prospectList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_prospectList.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(_prospectList);
		_actionBar = new VBoxContainer();
		_actionBar.AddThemeConstantOverride("separation", 6);
		left.AddChild(_actionBar);

		// Right: the draft board.
		var right = CreateCard(body);
		right.GetParent<Control>().CustomMinimumSize = new Vector2(440, 0);
		right.AddChild(UiTheme.CreateLabel("DRAFT BOARD", 15, UiTheme.Accent));
		_boardScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		right.AddChild(_boardScroll);
		_board = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_board.AddThemeConstantOverride("separation", 2);
		_boardScroll.AddChild(_board);

		content.AddChild(BuildFooter());
		Refresh();
	}

	// ---------------------------------------------------------------------
	// Layout
	// ---------------------------------------------------------------------

	private Control BuildHeader()
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 16, paddingVertical: 8));
		var row = new HBoxContainer();
		header.AddChild(row);
		var title = UiTheme.CreateLabel(_preview ? $"{_draft.Year} NBA Draft Preview" : $"{_draft.Year} NBA Draft", 28, _team.Colors.TextOnPrimary);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(title);
		_status = UiTheme.CreateLabel("", 18, _team.Colors.TextOnPrimary);
		row.AddChild(_status);
		row.AddThemeConstantOverride("separation", 20);
		row.AddChild(CreateRosterButton("DraftScreen"));
		return header;
	}

	private Control BuildFooter()
	{
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		footer.AddThemeConstantOverride("separation", 20);
		_continueButton = new Button
		{
			Text = _preview ? "< Back" : IsCurrentStep ? "Continue" : "Back to Hub",
			CustomMinimumSize = new Vector2(200, 46),
		};
		_continueButton.AddThemeFontSizeOverride("font_size", 19);
		_continueButton.Pressed += OnContinuePressed;
		footer.AddChild(_continueButton);
		return footer;
	}

	private static VBoxContainer CreateCard(HBoxContainer parent)
	{
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 12, border: UiTheme.Border));
		parent.AddChild(card);
		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 8);
		card.AddChild(stack);
		return stack;
	}

	private static void ClearChildren(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	private void Refresh()
	{
		if (_preview)
			_status.Text = "The draft is held after free agency";
		else if (_draft.CurrentPick is { } pick)
			_status.Text = UserOnClock
				? $"Round {pick.Round}, Pick {pick.PickInRound} (#{pick.Number})  ·  You're on the clock!"
				: $"Round {pick.Round}, Pick {pick.PickInRound}  ·  {pick.Team.Abbreviation}" +
				  (pick.Via is { } via ? $" (via {via.Abbreviation})" : "") + " on the clock";
		else
			_status.Text = "Draft complete";

		var yours = _draft.Picks.Where(p => p.Team == _team).Select(p => $"#{p.Number} (Rd {p.Round})").ToList();
		_yourPicks.Text = yours.Count == 0 ? "You have no picks" : $"Your picks: {string.Join(", ", yours)}";
		_yourPicks.AddThemeColorOverride("font_color", UiTheme.Accent);

		if (_selected is not null && _draft.PickOf(_selected) is not null)
			_selected = null;
		_selected ??= _draft.Available.FirstOrDefault();

		// During the draft, the left side lists prospects; afterwards, the user's picks to sign or let go.
		bool signing = _draft.IsComplete;
		_leftTitle.Text = signing ? "YOUR DRAFT PICKS" : "AVAILABLE PROSPECTS";
		_prospectHeader.Visible = !signing;
		_filters.Visible = !signing;
		if (!signing)
			BuildFilters();
		if (signing)
			BuildSigningList();
		else
			BuildProspects();
		BuildActionBar();
		BuildBoard();
		_continueButton.Disabled = IsCurrentStep && (!_draft.IsComplete || _draft.UndecidedPicks(_team).Any());
	}

	// ---------------------------------------------------------------------
	// Signing picks (after the draft)
	// ---------------------------------------------------------------------

	/// <summary>
	/// Each of the user's picks with his real ratings (now revealed), rookie contract, and Sign / Don't Sign
	/// buttons (or what was decided).
	/// </summary>
	private void BuildSigningList()
	{
		ClearChildren(_prospectList);
		var picks = _draft.Picks.Where(p => p.Team == _team && p.Selection is not null).ToList();
		if (picks.Count == 0)
		{
			_prospectList.AddChild(UiTheme.CreateLabel("You didn't draft anyone.", 16, UiTheme.MutedText));
			return;
		}
		foreach (var pick in picks)
			_prospectList.AddChild(SigningCard(pick));
	}

	private Control SigningCard(DraftPick pick)
	{
		var player = pick.Selection!.Player;
		var card = new PanelContainer();
		var style = UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 6, paddingHorizontal: 14, paddingVertical: 10, border: UiTheme.Border);
		style.BorderColor = pick.Signed switch { true => NegotiationUi.GoodColor, false => UiTheme.MutedText, _ => UiTheme.Accent };
		style.BorderWidthLeft = 4;
		card.AddThemeStyleboxOverride("panel", style);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 14);
		card.AddChild(row);

		var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		info.AddThemeConstantOverride("separation", 2);
		var nameRow = new HBoxContainer();
		nameRow.AddThemeConstantOverride("separation", 10);
		nameRow.AddChild(UiTheme.CreateLabel($"#{pick.Number}", 16, UiTheme.MutedText));
		nameRow.AddChild(NegotiationUi.PlayerLink(this, player, _team, 18));
		info.AddChild(nameRow);
		info.AddChild(UiTheme.CreateLabel(
			$"{player.Position.Abbreviation()}  ·  Age {player.Age}  ·  {player.Overall} OVR  ·  Rookie deal: {ContractNegotiation.YearsText(player.ContractYearsRemaining)}, {player.SalaryDisplay}/yr",
			14, UiTheme.MutedText));
		row.AddChild(info);

		if (pick.Signed is { } signed)
		{
			row.AddChild(UiTheme.CreateLabel(signed ? "Signed" : "Not signed (free agent)", 16,
				signed ? NegotiationUi.GoodColor : UiTheme.MutedText));
			return card;
		}
		if (!IsCurrentStep)
			return card;

		var sign = new Button { Text = "Sign", CustomMinimumSize = new Vector2(110, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		sign.AddThemeFontSizeOverride("font_size", 17);
		sign.Pressed += () => OnSignPressed(pick);
		row.AddChild(sign);

		var decline = new Button { Text = "Don't Sign", CustomMinimumSize = new Vector2(120, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		decline.AddThemeFontSizeOverride("font_size", 17);
		decline.Pressed += () => ConfirmPopup.Show(this, $"Don't sign {player.FullName}?",
			$"{player.FullName} will become a free agent.", "Don't Sign", "Cancel", () =>
			{
				GameSession.DeclineDraftPick(pick);
				GameSession.AutoSave();
				Refresh();
			}, destructive: true);
		row.AddChild(decline);
		return card;
	}

	/// <summary>Signs the pick, first asking who to release if the roster is full.</summary>
	private void OnSignPressed(DraftPick pick)
	{
		void SignAndRefresh(Player? release)
		{
			GameSession.SignDraftPick(pick, release);
			GameSession.AutoSave();
			Callable.From(Refresh).CallDeferred();
		}

		if (RosterFull)
			ReleasePlayerPopup.Show(this, _team, pick.Selection!.Player, released => SignAndRefresh(released));
		else
			SignAndRefresh(null);
	}

	// ---------------------------------------------------------------------
	// Prospects
	// ---------------------------------------------------------------------

	/// <summary>Clickable column headings (rebuilt with the list so the sorted one is marked).</summary>
	private Control ProspectHeaderRow()
	{
		return ProspectCells(Sort.Header("Prospect", FontSize, Refresh, HorizontalAlignment.Left),
			Header("Proj", ProjWidth), Header("Pos", PosWidth), Header("Age", AgeWidth), Header("Ht", HeightWidth), Header("Scouted OVR", RangeWidth));

		Control Header(string column, int width)
		{
			var header = Sort.Header(column, FontSize, Refresh);
			header.CustomMinimumSize = new Vector2(width, 0);
			return header;
		}
	}

	private static System.IComparable? SortKey(DraftProspect prospect, string column) => column switch
	{
		"Prospect" => $"{prospect.Player.LastName} {prospect.Player.FirstName}",
		"Pos" => (int)prospect.Player.Position,
		"Age" => prospect.Player.Age,
		"Ht" => prospect.Player.HeightInches,
		"Scouted OVR" => ScoutedMidpoint(prospect),
		_ => prospect.ProjectedPick,
	};

	/// <summary>Middle of the prospect's scouted range (as the user sees it, with Scout Master).</summary>
	private static int ScoutedMidpoint(DraftProspect prospect)
	{
		var (low, high) = prospect.ScoutedRange(GameSession.ScoutLevel);
		return (low + high) / 2;
	}

	private static Label FixedLabel(Label label, int width)
	{
		label.CustomMinimumSize = new Vector2(width, 0);
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.MouseFilter = MouseFilterEnum.Ignore;
		return label;
	}

	/// <summary>Proj column first, then the name (taking the spare width), then the fixed columns.</summary>
	private static HBoxContainer ProspectCells(Control name, Control proj, params Control[] cells)
	{
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 6);
		row.AddChild(proj);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		if (name is not BaseButton) // the header's sort button must stay clickable
			name.MouseFilter = MouseFilterEnum.Ignore;
		row.AddChild(name);
		foreach (var cell in cells)
			row.AddChild(cell);
		return row;
	}

	/// <summary>All / PG / SG / SF / PF / C toggles for the prospect list.</summary>
	private void BuildFilters()
	{
		ClearChildren(_filters);
		var group = new ButtonGroup();
		foreach (var position in new Position?[] { null }.Concat(System.Enum.GetValues<Position>().Select(p => (Position?)p)))
		{
			var button = new Button
			{
				Text = position?.Abbreviation() ?? "All",
				ToggleMode = true,
				ButtonGroup = group,
				ButtonPressed = position == _positionFilter,
				CustomMinimumSize = new Vector2(52, 30),
			};
			button.AddThemeFontSizeOverride("font_size", 14);
			button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 4, border: UiTheme.Border));
			button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.RowEven.Lightened(0.08f), cornerRadius: 4, border: UiTheme.Border));
			button.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 4));
			button.AddThemeStyleboxOverride("hover_pressed", UiTheme.CreateBox(UiTheme.Accent.Lightened(0.1f), cornerRadius: 4));
			button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
			button.AddThemeColorOverride("font_pressed_color", Colors.Black);
			button.AddThemeColorOverride("font_hover_pressed_color", Colors.Black);
			button.Pressed += () =>
			{
				_positionFilter = position;
				Callable.From(Refresh).CallDeferred();
			};
			_filters.AddChild(button);
		}
	}

	private void BuildProspects()
	{
		ClearChildren(_prospectHeader);
		_prospectHeader.AddChild(ProspectHeaderRow());
		// Clicking a row rebuilds the list: stay scrolled where the user was.
		UiTheme.PreserveScroll(_prospectList.GetParent<ScrollContainer>());
		ClearChildren(_prospectList);
		// Ties (e.g. equal scouted midpoints) go to the better projection.
		var available = Sort.Apply(_draft.Available.Where(p => _positionFilter is null || p.Player.Position == _positionFilter),
			SortKey, p => -p.ProjectedPick).ToList();
		if (available.Count == 0)
			_prospectList.AddChild(UiTheme.CreateLabel("No prospects left here.", 16, UiTheme.MutedText));
		for (int i = 0; i < available.Count; i++)
			_prospectList.AddChild(ProspectRow(available[i], i));
	}

	/// <summary>A clickable row selecting the prospect. His name opens a scouting report (ratings as ranges, since real ratings stay hidden until he's drafted).</summary>
	private Control ProspectRow(DraftProspect prospect, int index)
	{
		var player = prospect.Player;
		bool selected = prospect == _selected;

		var row = new Button { CustomMinimumSize = new Vector2(0, 32) };
		var background = selected ? UiTheme.RowEven.Lightened(0.1f) : index % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd;
		var normal = UiTheme.CreateBox(background, cornerRadius: 4, border: selected ? UiTheme.Accent : null);
		var hover = UiTheme.CreateBox(background.Lightened(0.06f), cornerRadius: 4, border: selected ? UiTheme.Accent : null);
		row.AddThemeStyleboxOverride("normal", normal);
		row.AddThemeStyleboxOverride("hover", hover);
		row.AddThemeStyleboxOverride("pressed", hover);
		row.AddThemeStyleboxOverride("hover_pressed", hover);
		row.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		row.Pressed += () =>
		{
			_selected = prospect;
			Callable.From(Refresh).CallDeferred();
		};

		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.SetAnchorsPreset(LayoutPreset.FullRect);
		margin.AddThemeConstantOverride("margin_left", 10);
		margin.AddThemeConstantOverride("margin_right", 10);
		row.AddChild(margin);

		// The name opens his scouting report; the rest of the row selects him.
		var name = new HBoxContainer();
		name.AddChild(ProspectLink(prospect));

		margin.AddChild(ProspectCells(
			name,
			FixedLabel(UiTheme.CreateLabel(prospect.ProjectedPick.ToString(), FontSize, UiTheme.MutedText), ProjWidth),
			FixedLabel(UiTheme.CreateLabel(player.Position.Abbreviation(), FontSize), PosWidth),
			FixedLabel(UiTheme.CreateLabel(player.Age.ToString(), FontSize), AgeWidth),
			FixedLabel(UiTheme.CreateLabel(player.HeightDisplay, FontSize), HeightWidth),
			FixedLabel(UiTheme.CreateLabel(prospect.ScoutedRangeText(GameSession.ScoutLevel), FontSize,
				UiTheme.RatingColor(ScoutedMidpoint(prospect))), RangeWidth)));
		return row;
	}

	/// <summary>A prospect's name that opens his scouting report (ratings shown as ranges).</summary>
	private LinkButton ProspectLink(DraftProspect prospect)
	{
		var link = new LinkButton
		{
			Text = prospect.Player.FullName,
			Underline = LinkButton.UnderlineMode.OnHover,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			TooltipText = "View scouting report",
		};
		link.AddThemeFontSizeOverride("font_size", FontSize);
		link.AddThemeColorOverride("font_color", UiTheme.Text);
		link.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
		link.AddThemeColorOverride("font_focus_color", UiTheme.Text);
		link.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
		link.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		link.Pressed += () => PlayerStatsPopup.ShowProspect(this, prospect, _draft.Year);
		return link;
	}

	/// <summary>The selected prospect and the Draft button (or Skip if the roster is full).</summary>
	private void BuildActionBar()
	{
		ClearChildren(_actionBar);
		_actionBar.AddChild(new HSeparator());

		if (_preview)
		{
			var picks = _draft.Picks.Where(p => p.Team == _team).Select(p => $"#{p.Number}").ToList();
			_actionBar.AddChild(UiTheme.CreateLabel(picks.Count == 0
				? "Preview only: you don't have a pick in this draft."
				: $"Preview only: you'll pick at {string.Join(" and ", picks)}. Projections may change as the draft unfolds.",
				16, UiTheme.Text));
			return;
		}

		if (!IsCurrentStep || _draft.IsComplete)
		{
			int undecided = _draft.UndecidedPicks(_team).Count();
			string text = !IsCurrentStep || undecided == 0
				? "The draft is over."
				: $"The draft is over. Sign or let go of each pick to continue  ·  Roster: {_team.Roster.Count} / {FreeAgencyManager.MaxRosterSize}";
			_actionBar.AddChild(UiTheme.CreateLabel(text, 16, UiTheme.Text));
			return;
		}

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 14);
		_actionBar.AddChild(row);

		var info = UiTheme.CreateLabel(_selected is { } s
			? $"{s.Player.FullName}  ·  {s.Player.Position.Abbreviation()}  ·  Projected #{s.ProjectedPick}  ·  Scouted {s.ScoutedRangeText(GameSession.ScoutLevel)}"
			: "Select a prospect.", 16);
		info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(info);

		var draftButton = new Button { Text = "Draft Player", CustomMinimumSize = new Vector2(180, 44), Disabled = _selected is null || !UserOnClock };
		draftButton.AddThemeFontSizeOverride("font_size", 18);
		draftButton.Pressed += () =>
		{
			if (_selected is null)
				return;
			GameSession.DraftProspect(_selected);
			GameSession.AutoSave();
			_selected = null;
			Callable.From(Refresh).CallDeferred();
		};
		row.AddChild(draftButton);
	}

	// ---------------------------------------------------------------------
	// Draft board
	// ---------------------------------------------------------------------

	/// <summary>Every pick in order: made picks show the player (with his real OVR, now revealed); the rest show who's up.</summary>
	private void BuildBoard()
	{
		ClearChildren(_board);
		Control? current = null;

		foreach (var pick in _draft.Picks)
		{
			if (pick.PickInRound == 1)
				_board.AddChild(UiTheme.CreateLabel($"ROUND {pick.Round}", 13, UiTheme.MutedText));

			bool isCurrent = !_preview && pick == _draft.CurrentPick;
			bool isUser = pick.Team == _team;
			var row = BoardRow(pick, isCurrent, isUser);
			if (isCurrent)
				current = row;
			_board.AddChild(row);
		}

		// Keep the latest picks in view.
		if (current is not null)
			Callable.From(() => _boardScroll.EnsureControlVisible(current)).CallDeferred();
	}

	private Control BoardRow(DraftPick pick, bool isCurrent, bool isUser)
	{
		var background = isCurrent ? UiTheme.Accent with { A = 0.18f } : pick.Number % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd;
		var style = UiTheme.CreateBox(background, cornerRadius: 4, paddingHorizontal: 8, paddingVertical: 3);
		if (isUser)
		{
			style.BorderColor = UiTheme.Accent;
			style.BorderWidthLeft = 4;
		}
		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel", style);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);
		panel.AddChild(row);

		var number = UiTheme.CreateLabel(pick.Number.ToString(), 14, UiTheme.MutedText, HorizontalAlignment.Right);
		number.CustomMinimumSize = new Vector2(24, 0);
		row.AddChild(number);

		var swatch = new PanelContainer { CustomMinimumSize = new Vector2(5, 16), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		swatch.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(pick.Team.Colors.Primary, cornerRadius: 2));
		row.AddChild(swatch);

		var team = UiTheme.CreateLabel(pick.Team.Abbreviation, 14, isUser ? UiTheme.Accent : UiTheme.Text);
		team.CustomMinimumSize = new Vector2(40, 0);
		if (pick.Via is { } via)
			team.TooltipText = $"Traded pick (via {via.Abbreviation})";
		row.AddChild(team);

		if (pick.Selection is { } selection)
		{
			// Drafted players' ratings are revealed: the name opens their ratings card.
			var player = selection.Player;
			row.AddChild(NegotiationUi.PlayerLink(this, player, pick.Team, 14, isUser ? UiTheme.Accent : UiTheme.Text));
			var detail = UiTheme.CreateLabel($"{player.Position.Abbreviation()}  ·  {player.Overall} OVR  ·  proj #{selection.ProjectedPick}",
				13, UiTheme.MutedText);
			detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			detail.HorizontalAlignment = HorizontalAlignment.Right;
			row.AddChild(detail);
		}
		else
		{
			string text = pick.Skipped ? "Passed" : isCurrent ? (isUser ? "You're on the clock" : "On the clock") : "";
			row.AddChild(UiTheme.CreateLabel(text, 14, isCurrent ? UiTheme.Accent : UiTheme.MutedText));
		}
		return panel;
	}

	private void OnContinuePressed()
	{
		if (_preview)
		{
			string back = PreviewReturnTo ?? "MainHub";
			PreviewReturnTo = null;
			ChangeScreen(back);
			return;
		}
		if (IsCurrentStep)
		{
			GameSession.FinishOffseasonStage();
			GameSession.AutoSave();
		}
		ChangeScreen("MainHub");
	}
}
