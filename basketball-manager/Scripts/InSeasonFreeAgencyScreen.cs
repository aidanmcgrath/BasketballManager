using System.Linq;
using Godot;

/// <summary>
/// Free agency during the season, reached from My Team. Lists every player not signed to a team (best first,
/// filterable by position). In-season free agents don't negotiate: Sign shows his asking contract to confirm.
/// With a full roster, the user picks someone to release first. Click a name for the player's ratings card.
/// </summary>
public partial class InSeasonFreeAgencyScreen : BaseScreen
{
	private const int FontSize = 16;

	// Columns after the name.
	private static readonly (string Header, int Width)[] Columns =
	{
		("Pos", 50),
		("Age", 50),
		("OVR", 56),
		("Asking", 150),
		("", 100),
	};

	private League _league = null!;
	private Team _team = null!;
	private Position? _positionFilter;

	private HBoxContainer _filters = null!;
	private PanelContainer _header = null!;
	private VBoxContainer _rows = null!;

	// Player, Pos, Age, OVR and Asking sort the list.
	private static readonly ListSort Sort = new("OVR");
	private Label _info = null!;
	private Label _capLine = null!;

	private bool RosterFull => _team.Roster.Count >= FreeAgencyManager.MaxRosterSize;

	public override void _Ready()
	{
		// Normally reached from My Team. The fallbacks let this scene be run on its own with F6.
		_league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= _league.Teams[0];

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = "Free Agency";
		title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		_info = GetNode<Label>("%InfoLabel");
		_info.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		_info.GetParent().AddChild(SalaryCapPopup.CreateButton(this, _team));
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("MyTeamScreen");

		var content = GetNode<VBoxContainer>("%Content");
		// Wraps to the screen width (an unwrapped label would stretch the whole page past the screen).
		_capLine = UiTheme.CreateLabel("", 15, UiTheme.Text);
		_capLine.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		content.AddChild(_capLine);

		_filters = new HBoxContainer();
		_filters.AddThemeConstantOverride("separation", 6);
		content.AddChild(_filters);

		_header = new PanelContainer();
		_header.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(new Color(0, 0, 0, 0), paddingHorizontal: 12, paddingVertical: 2));
		content.AddChild(_header);

		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		content.AddChild(scroll);
		_rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_rows.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(_rows);

		Refresh();
		ShowFirstVisitTip();
	}

	/// <summary>The first time here, Coach Johnson explains what the free agent list is for.</summary>
	private void ShowFirstVisitTip()
	{
		if (GameSession.Coach is not { HasSeenFreeAgencyTip: false } coach)
			return;
		CoachTip.Show(this, TipCorner.BottomRight, 620, Tutorial.Confident, Tutorial.FreeAgencyText,
			"Got It", () =>
			{
				coach.HasSeenFreeAgencyTip = true;
				GameSession.AutoSave();
				CoachTip.Clear(this);
			},
			fontSize: 18, imageSize: new Vector2(150, 180));
	}

	private void Refresh()
	{
		_info.Text = $"Roster: {_team.Roster.Count} / {FreeAgencyManager.MaxRosterSize}   ·   " +
			$"Payroll: {ContractNegotiation.Money(_team.Payroll)}";
		decimal space = SalaryCap.CapSpace(_team);
		decimal mle = SalaryCap.MidLevelRemaining(_team);
		_capLine.Text = $"{SalaryCap.Status(_team)}  ·  " +
			(space > 0 ? $"Cap space: {ContractNegotiation.Money(space)}" : "No cap space") + "  ·  " +
			(mle > 0 ? $"Mid-Level Exception left: {ContractNegotiation.Money(mle)}" : "No Mid-Level Exception left");
		_capLine.AddThemeColorOverride("font_color", SalaryCapPopup.StatusColor(_team.Payroll));
		BuildFilters();
		BuildRows();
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

	/// <summary>Clickable column headings (the Sign column has none).</summary>
	private Control HeaderRow() =>
		Cells(Sort.Header("Player", FontSize, Refresh, HorizontalAlignment.Left),
			Columns.Select(c => c.Header == "" ? new Control() : (Control)Sort.Header(c.Header, FontSize, Refresh)).ToArray());

	private static System.IComparable? SortKey(Player player, string column) => column switch
	{
		"Player" => $"{player.LastName} {player.FirstName}",
		"Pos" => (int)player.Position,
		"Age" => player.Age,
		"Asking" => GameSession.InSeasonAsk(player).Salary,
		_ => player.Overall,
	};

	private static HBoxContainer Cells(Control name, Control[] cells)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);
		var nameHolder = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(240, 0) };
		nameHolder.AddChild(name);
		row.AddChild(nameHolder);
		for (int i = 0; i < cells.Length; i++)
		{
			cells[i].CustomMinimumSize = new Vector2(Columns[i].Width, cells[i].CustomMinimumSize.Y);
			if (cells[i] is Label label)
				label.HorizontalAlignment = HorizontalAlignment.Center;
			row.AddChild(cells[i]);
		}
		return row;
	}

	private void BuildRows()
	{
		ClearChildren(_header);
		_header.AddChild(HeaderRow());
		// Signing someone rebuilds the list: stay scrolled where the user was.
		UiTheme.PreserveScroll(_rows.GetParent<ScrollContainer>());
		ClearChildren(_rows);
		var players = Sort.Apply(_league.FreeAgents.Where(p => _positionFilter is null || p.Position == _positionFilter),
			SortKey, p => p.Overall).ToList();

		if (players.Count == 0)
			_rows.AddChild(UiTheme.CreateLabel("No free agents here.", 16, UiTheme.MutedText));

		var today = UiTheme.GameDate;
		for (int i = 0; i < players.Count; i++)
		{
			var player = players[i];
			var (years, salary) = GameSession.InSeasonAsk(player);

			var name = new HBoxContainer();
			name.AddThemeConstantOverride("separation", 8);
			name.AddChild(NegotiationUi.PlayerLink(this, player, null, FontSize));
			if (player.IsInjuredOn(today))
				name.AddChild(UiTheme.CreateInjuryTag(player.Injury!, today));

			// Over the cap, his ask may not fit any exception: the button says so (and explains when pressed).
			bool fits = GameSession.InSeasonSigningMethod(player) is not null;
			var sign = new Button { Text = fits ? "Sign" : "Over cap", CustomMinimumSize = new Vector2(0, 30) };
			sign.AddThemeFontSizeOverride("font_size", 14);
			if (!fits)
			{
				sign.AddThemeColorOverride("font_color", UiTheme.MutedText);
				sign.TooltipText = "His contract doesn't fit your cap space, Mid-Level Exception or a minimum deal.";
			}
			sign.Pressed += () => OnSignPressed(player);

			var row = new PanelContainer();
			row.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(i % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd,
				cornerRadius: 4, paddingHorizontal: 12, paddingVertical: 3));
			row.AddChild(Cells(name, new Control[]
			{
				UiTheme.CreateLabel(player.Position.Abbreviation(), FontSize),
				UiTheme.CreateLabel(player.Age.ToString(), FontSize),
				UiTheme.CreateLabel(player.Overall.ToString(), FontSize, UiTheme.RatingColor(player.Overall)),
				UiTheme.CreateLabel($"{ContractNegotiation.YearsText(years)}, {ContractNegotiation.Money(salary)}", FontSize, UiTheme.MutedText),
				sign,
			}));
			_rows.AddChild(row);
		}
	}

	/// <summary>Confirms the signing; with a full roster, the user first picks someone to release.</summary>
	private void OnSignPressed(Player player)
	{
		var (years, salary) = GameSession.InSeasonAsk(player);
		if (GameSession.InSeasonSigningMethod(player) is not { } method)
		{
			ConfirmPopup.Show(this, "Over the Cap",
				$"{player.FullName} wants {ContractNegotiation.Money(salary)} per year. " + SalaryCap.CantSignReason(_team, player),
				confirmText: "OK", cancelText: null);
			return;
		}

		string terms = $"{ContractNegotiation.YearsText(years)} at {ContractNegotiation.Money(salary)} per year";
		terms += method switch
		{
			SigningMethod.CapSpace => " (using cap space)",
			SigningMethod.MidLevel => " (using your Mid-Level Exception)",
			_ => " (a minimum contract)",
		};

		if (!RosterFull)
		{
			ConfirmPopup.Show(this, $"Sign {player.FullName}?",
				$"He'll join for {terms}. He starts with no minutes: add him to your rotation in Game Strategy.",
				"Sign", "Cancel", () => Sign(player, release: null));
			return;
		}

		ReleasePlayerPopup.Show(this, _team, player, release =>
			ConfirmPopup.Show(this, $"Release {release.FullName}?",
				$"{release.FullName} will be released and become a free agent (his remaining salary stays on your cap as dead money), " +
				$"and {player.FullName} will join for {terms}." +
				(release.AssignedMinutes > 0 ? " Coach Johnson will redo your rotation to cover his minutes." : ""),
				"Release & Sign", "Cancel", () => Sign(player, release), destructive: true));
	}

	private void Sign(Player player, Player? release)
	{
		if (release is not null)
			GameSession.ReleasePlayer(release);
		GameSession.SignFreeAgent(player);
		Callable.From(Refresh).CallDeferred();
	}
}
