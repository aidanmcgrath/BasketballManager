using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Offseason step: sign free agents. The pool is on the left (filterable by position, best first; click a name
/// for his ratings, click the row to talk to him; column headings sort it). The selected player's negotiation is on the right.
/// Free agents ask for more than in an extension, and after each of the first two offers that don't land,
/// another team may sign him first.
/// </summary>
public partial class FreeAgencyScreen : BaseScreen
{
	private const int FontSize = 15;

	// Pool columns after the name.
	private const int PosWidth = 40;
	private const int AgeWidth = 40;
	private const int OverallWidth = 44;
	private const int AskWidth = 110;
	private const int StatusWidth = 118;

	private League _league = null!;
	private Team _team = null!;
	private Season _season = null!;
	private Offseason _offseason = null!;

	private ContractNegotiation? _selected;
	private Position? _positionFilter;

	private Label _headerInfo = null!;
	private HBoxContainer _filters = null!;
	private MarginContainer _poolHeader = null!;
	private VBoxContainer _pool = null!;

	// Player, Pos, Age, OVR and Asking sort the pool (players still available always come first).
	private static readonly ListSort Sort = new("OVR");
	private VBoxContainer _negotiationPanel = null!;

	private bool IsCurrentStep => _offseason.Stage == OffseasonStage.FreeAgency;
	private bool RosterFull => _team.Roster.Count >= FreeAgencyManager.MaxRosterSize;

	public override void _Ready()
	{
		// Normally reached from the hub. The fallbacks let this scene be run on its own with F6.
		_league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= _league.Teams[0];
		_season = _league.Season;
		if (_season.Offseason is null)
		{
			if (!_season.IsRegularSeasonComplete)
				GameSession.SimulateThrough(_season.Games[^1].Date);
			GameSession.EnsurePlayoffsStarted();
			GameSession.SimulateRestOfPlayoffs();
			GameSession.StartOffseason();
		}
		while (_season.Offseason!.Stage < OffseasonStage.FreeAgency)
			GameSession.FinishOffseasonStage();
		GameSession.EnsureOffseasonStepStarted();
		_offseason = _season.Offseason;

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(BuildHeader());

		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 20);
		content.AddChild(body);

		// Left: the free-agent pool.
		var poolCard = CreateCard(body);
		poolCard.GetParent<Control>().CustomMinimumSize = new Vector2(600, 0);
		_filters = new HBoxContainer();
		_filters.AddThemeConstantOverride("separation", 6);
		poolCard.AddChild(_filters);
		_poolHeader = new MarginContainer();
		_poolHeader.AddThemeConstantOverride("margin_left", 10);
		_poolHeader.AddThemeConstantOverride("margin_right", 10);
		poolCard.AddChild(_poolHeader);
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		poolCard.AddChild(scroll);
		_pool = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_pool.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(_pool);

		// Right: talks with the selected player.
		_negotiationPanel = CreateCard(body);
		_negotiationPanel.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;

		content.AddChild(BuildFooter());

		_selected = _offseason.FreeAgentTalks.FirstOrDefault(t => t.IsOpen);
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

		var title = UiTheme.CreateLabel("Free Agency", 28, _team.Colors.TextOnPrimary);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(title);

		_headerInfo = UiTheme.CreateLabel("", 18, _team.Colors.TextOnPrimary with { A = 0.9f });
		row.AddChild(_headerInfo);
		row.AddThemeConstantOverride("separation", 20);
		row.AddChild(SalaryCapPopup.CreateButton(this, _team));
		row.AddChild(CreateDraftPreviewButton("FreeAgencyScreen"));
		row.AddChild(CreateRosterButton("FreeAgencyScreen"));
		return header;
	}

	private Control BuildFooter()
	{
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		footer.AddThemeConstantOverride("separation", 20);
		if (IsCurrentStep)
			footer.AddChild(UiTheme.CreateLabel("When you continue, other teams sign the best players left.", 15, UiTheme.MutedText));

		var button = new Button { Text = IsCurrentStep ? "Continue" : "Back to Hub", CustomMinimumSize = new Vector2(220, 48) };
		button.AddThemeFontSizeOverride("font_size", 19);
		button.Pressed += OnContinuePressed;
		footer.AddChild(button);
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

	private void Refresh()
	{
		_headerInfo.Text = $"Roster: {_team.Roster.Count} / {FreeAgencyManager.MaxRosterSize}   ·   Payroll: {ContractNegotiation.Money(_team.Payroll)}";

		BuildFilters();
		BuildPool();
		BuildNegotiation();
	}

	private static void ClearChildren(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	/// <summary>All / PG / SG / SF / PF / C toggles.</summary>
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

	// ---------------------------------------------------------------------
	// Pool
	// ---------------------------------------------------------------------

	/// <summary>Clickable column headings (rebuilt with the pool so the sorted one is marked).</summary>
	private Control PoolHeaderRow()
	{
		return PoolCells(Sort.Header("Player", FontSize, Refresh, HorizontalAlignment.Left),
			Header("Pos", PosWidth), Header("Age", AgeWidth), Header("OVR", OverallWidth), Header("Asking", AskWidth),
			Fixed(UiTheme.CreateLabel("", FontSize), StatusWidth));

		Control Header(string column, int width)
		{
			var header = Sort.Header(column, FontSize, Refresh);
			header.CustomMinimumSize = new Vector2(width, 0);
			return header;
		}
	}

	private static System.IComparable? SortKey(ContractNegotiation talks, string column) => column switch
	{
		"Player" => $"{talks.Player.LastName} {talks.Player.FirstName}",
		"Pos" => (int)talks.Player.Position,
		"Age" => talks.Player.Age,
		"Asking" => talks.AskingSalary,
		_ => talks.Player.Overall,
	};

	private static Label Fixed(Label label, int width)
	{
		label.CustomMinimumSize = new Vector2(width, 0);
		label.HorizontalAlignment = HorizontalAlignment.Center;
		return label;
	}

	private static HBoxContainer PoolCells(Control name, params Control[] cells)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 6);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.CustomMinimumSize = new Vector2(170, 0);
		row.AddChild(name);
		foreach (var cell in cells)
			row.AddChild(cell);
		return row;
	}

	/// <summary>The pool, best first: players still available, then those already signed or gone.</summary>
	private void BuildPool()
	{
		ClearChildren(_poolHeader);
		_poolHeader.AddChild(PoolHeaderRow());
		// Clicking a row rebuilds the list: stay scrolled where the user was.
		UiTheme.PreserveScroll(_pool.GetParent<ScrollContainer>());
		ClearChildren(_pool);
		var filtered = _offseason.FreeAgentTalks.Where(t => _positionFilter is null || t.Player.Position == _positionFilter).ToList();
		var talks = Sort.Apply(filtered.Where(t => t.IsOpen), SortKey, t => t.Player.Overall)
			.Concat(Sort.Apply(filtered.Where(t => !t.IsOpen), SortKey, t => t.Player.Overall))
			.ToList();

		if (talks.Count == 0)
			_pool.AddChild(UiTheme.CreateLabel("No free agents here.", 16, UiTheme.MutedText));
		for (int i = 0; i < talks.Count; i++)
			_pool.AddChild(PoolRow(talks[i], i));
	}

	/// <summary>
	/// A row you can click to open talks with the player. His name is a separate link that shows his ratings.
	/// </summary>
	private Control PoolRow(ContractNegotiation talks, int index)
	{
		var player = talks.Player;
		bool selected = talks == _selected;

		var row = new Button { CustomMinimumSize = new Vector2(0, 34) };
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
			_selected = talks;
			Callable.From(Refresh).CallDeferred();
		};

		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.SetAnchorsPreset(LayoutPreset.FullRect);
		margin.AddThemeConstantOverride("margin_left", 10);
		margin.AddThemeConstantOverride("margin_right", 10);
		row.AddChild(margin);

		// The name link sits on top of the row and catches its own clicks; the rest of the row passes them through.
		var name = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		name.AddChild(NegotiationUi.PlayerLink(this, player, null, FontSize, talks.IsOpen ? UiTheme.Text : UiTheme.MutedText));

		var (status, statusColor) = StatusOf(talks);
		var cells = PoolCells(name,
			Ignore(Fixed(UiTheme.CreateLabel(player.Position.Abbreviation(), FontSize), PosWidth)),
			Ignore(Fixed(UiTheme.CreateLabel(player.Age.ToString(), FontSize), AgeWidth)),
			Ignore(Fixed(UiTheme.CreateLabel(player.Overall.ToString(), FontSize, UiTheme.RatingColor(player.Overall)), OverallWidth)),
			Ignore(Fixed(UiTheme.CreateLabel($"{talks.AskingYears}y {ContractNegotiation.Money(talks.AskingSalary)}", FontSize, UiTheme.MutedText), AskWidth)),
			Ignore(Fixed(UiTheme.CreateLabel(status, 13, statusColor), StatusWidth)));
		cells.MouseFilter = MouseFilterEnum.Ignore;
		margin.AddChild(cells);
		return row;
	}

	private static Label Ignore(Label label)
	{
		label.MouseFilter = MouseFilterEnum.Ignore;
		return label;
	}

	private (string Text, Color Color) StatusOf(ContractNegotiation talks) => talks.Status switch
	{
		NegotiationStatus.Signed => ("Signed with you", NegotiationUi.GoodColor),
		NegotiationStatus.SignedElsewhere => ($"Signed: {talks.SignedWith?.Abbreviation}", UiTheme.MutedText),
		NegotiationStatus.Refused => ("Not interested", UiTheme.Injury),
		_ when talks.OffersMade == 0 => ("", UiTheme.MutedText),
		_ => ($"{talks.OffersLeft} offer{(talks.OffersLeft == 1 ? "" : "s")} left", UiTheme.Accent),
	};

	// ---------------------------------------------------------------------
	// Negotiation
	// ---------------------------------------------------------------------

	private void BuildNegotiation()
	{
		ClearChildren(_negotiationPanel);
		var panel = _negotiationPanel;

		if (_selected is not { } talks)
		{
			panel.AddChild(UiTheme.CreateLabel("Pick a free agent to start talks.", 18, UiTheme.MutedText));
			return;
		}

		var player = talks.Player;
		panel.AddChild(NegotiationUi.PlayerLink(this, player, null, 28));
		panel.AddChild(UiTheme.CreateLabel($"{player.Position.DisplayName()}  ·  Age {player.Age}  ·  {player.Overall} OVR", 16, UiTheme.MutedText));

		var stats = _season.StatsFor(player);
		string line = stats is null || stats.GamesPlayed == 0
			? "Did not play last season"
			: $"Last season: {stats.PointsPerGame.ToString("0.0", CultureInfo.InvariantCulture)} PPG  ·  " +
			  $"{stats.ReboundsPerGame.ToString("0.0", CultureInfo.InvariantCulture)} RPG  ·  " +
			  $"{stats.AssistsPerGame.ToString("0.0", CultureInfo.InvariantCulture)} APG";
		panel.AddChild(UiTheme.CreateLabel(line, 15, UiTheme.MutedText));
		panel.AddChild(new HSeparator());

		panel.AddChild(UiTheme.CreateLabel("ASKING FOR", 14, UiTheme.MutedText));
		panel.AddChild(UiTheme.CreateLabel(
			$"{ContractNegotiation.YearsText(talks.AskingYears)}  ·  {ContractNegotiation.Money(talks.AskingSalary)} per year",
			24, UiTheme.Accent));

		if (talks.LastResponse is { } response)
			panel.AddChild(NegotiationUi.ResponseBubble(player, response, talks.LastReaction, talks.Status));

		if (!talks.IsOpen)
		{
			var (text, color) = talks.Status switch
			{
				NegotiationStatus.Signed => ($"Signed: {ContractNegotiation.YearsText(talks.SignedYears!.Value)}, {ContractNegotiation.Money(talks.SignedSalary!.Value)} per year", NegotiationUi.GoodColor),
				NegotiationStatus.SignedElsewhere => ($"Signed with the {talks.SignedWith!.FullName}.", UiTheme.Injury),
				_ => ("He's no longer interested in joining your team.", UiTheme.Injury),
			};
			var outcome = UiTheme.CreateLabel(text, 20, color);
			outcome.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			panel.AddChild(outcome);
			return;
		}

		if (!IsCurrentStep)
			return;

		BuildOfferForm(talks);
	}

	private void BuildOfferForm(ContractNegotiation talks)
	{
		var panel = _negotiationPanel;
		panel.AddChild(new HSeparator());
		panel.AddChild(UiTheme.CreateLabel("YOUR OFFER", 14, UiTheme.MutedText));

		var form = new HBoxContainer();
		form.AddThemeConstantOverride("separation", 24);
		panel.AddChild(form);

		var years = NegotiationUi.CreateSpinBox(ContractNegotiation.MinYears, ContractNegotiation.MaxYears, 1, talks.AskingYears, "", " yrs");
		var salary = NegotiationUi.CreateSpinBox((double)ContractNegotiation.MinSalary, (double)ContractNegotiation.MaxSalary, 0.1,
			(double)talks.AskingSalary, "$", "M");
		form.AddChild(NegotiationUi.LabeledField("Years", years, 130));
		form.AddChild(NegotiationUi.LabeledField("Salary per year", salary, 170));

		var offersLeft = UiTheme.CreateLabel($"{talks.OffersLeft} of {talks.OffersAllowed} offers left",
			16, talks.OffersLeft == 1 ? UiTheme.Injury : UiTheme.Accent);
		offersLeft.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		form.AddChild(offersLeft);

		if (talks.OffersMade < 2)
		{
			var warning = UiTheme.CreateLabel("Other teams are interested too. If your offer falls short, someone else may sign him first.",
				14, UiTheme.MutedText);
			warning.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			panel.AddChild(warning);
		}

		// Salary cap: the most this team can offer him (cap space, the Mid-Level Exception, or his minimum).
		decimal maxOffer = SalaryCap.MaxOffer(_team, talks.Player);
		var capNote = UiTheme.CreateLabel(
			$"You can offer up to {ContractNegotiation.Money(maxOffer)} per year  ·  {SalaryCap.Status(_team)}",
			15, maxOffer < talks.AskingSalary ? UiTheme.Injury : UiTheme.MutedText);
		capNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		panel.AddChild(capNote);

		var offer = new Button { Text = "Make Offer", CustomMinimumSize = new Vector2(200, 48), Disabled = RosterFull };
		offer.AddThemeFontSizeOverride("font_size", 19);
		offer.Pressed += () =>
		{
			decimal amount = (decimal)System.Math.Round(salary.Value, 1);
			if (SalaryCap.HowToSign(_team, talks.Player, amount) is null)
			{
				ConfirmPopup.Show(this, "Over the Cap", SalaryCap.CantSignReason(_team, talks.Player), confirmText: "OK", cancelText: null);
				return;
			}
			FreeAgencyManager.MakeOffer(_league, _team, talks, (int)years.Value, amount, System.Random.Shared);
			GameSession.AutoSave();
			Callable.From(Refresh).CallDeferred();
		};
		panel.AddChild(offer);

		if (RosterFull)
			panel.AddChild(UiTheme.CreateLabel($"Your roster is full ({FreeAgencyManager.MaxRosterSize} players).", 15, UiTheme.Injury));
	}

	private void OnContinuePressed()
	{
		if (!IsCurrentStep)
		{
			ChangeScreen("MainHub");
			return;
		}

		ConfirmPopup.Show(this, "Finish free agency?",
			"Other teams will sign the best remaining free agents, and you won't be able to make any more offers.",
			"Continue", "Keep Shopping", () =>
			{
				GameSession.FinishOffseasonStage();
				GameSession.AutoSave();
				ChangeScreen("MainHub");
			});
	}
}
