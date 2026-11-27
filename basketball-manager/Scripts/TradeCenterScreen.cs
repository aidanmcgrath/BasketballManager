using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Trades, reached from My Team (regular season only). Two ways in:
///   - Trade Away a Player: pick one of your players and see the offers other teams make for him.
///   - Trade For a Player: browse the league's best players (top 25 by overall, age or position, optionally
///     at one position), pick one, and his team says what it wants for him, or that he isn't available.
/// Accepting asks for confirmation, then both rotations are redone with Auto-assign.
/// </summary>
public partial class TradeCenterScreen : BaseScreen
{
	private enum View { Menu, TradeAway, TradeFor }

	private const int FontSize = 16;
	private const int ListCount = 25;

	// Remembered while the game is running, so coming back keeps the same lists.
	private static readonly ListSort AwaySort = new("OVR");
	private static readonly ListSort ForSort = new("OVR");
	private static Position? _positionFilter;

	/// <summary>The league list sorts by these (each shows its own top 25).</summary>
	private static readonly HashSet<string> ForSortable = new() { "Pos", "Age", "OVR" };

	private League _league = null!;
	private Team _team = null!;
	private TradeManager.Context _context = null!;
	private View _view = View.Menu;
	private Player? _selected;

	private VBoxContainer _content = null!;
	private Label _title = null!;
	private Label _info = null!;

	/// <summary>The player list's scroll area (rebuilt with the screen), and whether the next rebuild keeps its position.</summary>
	private ScrollContainer? _playerScroll;
	private bool _keepPlayerScroll;

	public override void _Ready()
	{
		// Normally reached from My Team. The fallbacks let this scene be run on its own with F6.
		_league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= _league.Teams[0];

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		_title = GetNode<Label>("%TitleLabel");
		_title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		// The header also holds roster, payroll, deadline and the Salary Cap button: a long title shortens rather than widening the page.
		_title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		_info = GetNode<Label>("%InfoLabel");
		_info.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		_info.GetParent().AddChild(SalaryCapPopup.CreateButton(this, _team));
		GetNode<Button>("%BackButton").Pressed += OnBackPressed;
		_content = GetNode<VBoxContainer>("%Content");

		Refresh();
		ShowFirstVisitTip();
	}

	/// <summary>
	/// The first time here (while trading is open), Coach Johnson explains how trades work. The tip sits on
	/// the screen itself, so it stays up while the user moves between the menu and the two lists.
	/// </summary>
	private void ShowFirstVisitTip()
	{
		if (GameSession.Coach is not { HasSeenTradesTip: false } coach || !TradeManager.IsTradingOpen(_league))
			return;
		CoachTip.Show(this, TipCorner.BottomRight, 620, Tutorial.HandInPocket, Tutorial.TradesText,
			"Got It", () =>
			{
				coach.HasSeenTradesTip = true;
				GameSession.AutoSave();
				CoachTip.Clear(this);
			},
			fontSize: 18, imageSize: new Vector2(150, 180));
	}

	private void OnBackPressed()
	{
		if (_view == View.Menu)
		{
			ChangeScreen("MyTeamScreen");
			return;
		}
		_view = View.Menu;
		_selected = null;
		Refresh();
	}

	private void OpenView(View view)
	{
		_view = view;
		_selected = null;
		Callable.From(Refresh).CallDeferred();
	}

	private void Refresh()
	{
		// Selecting a player rebuilds the whole screen: keep the list scrolled where it was.
		int playerScroll = _keepPlayerScroll && _playerScroll is not null && IsInstanceValid(_playerScroll)
			? _playerScroll.ScrollVertical
			: 0;
		_keepPlayerScroll = false;
		_playerScroll = null;

		ClearChildren(_content);
		_context = new TradeManager.Context(_league);
		_info.Text = $"Roster: {_team.Roster.Count} / {FreeAgencyManager.MaxRosterSize}   ·   " +
			$"Payroll: {ContractNegotiation.Money(_team.Payroll)}   ·   {DeadlineText()}";
		_title.Text = _view switch
		{
			View.TradeAway => "Trades  ·  Trade Away a Player",
			View.TradeFor => "Trades  ·  Trade For a Player",
			_ => "Trades",
		};

		if (!TradeManager.IsTradingOpen(_league))
		{
			string closed = _league.Season.Offseason is null && !_league.Season.IsRegularSeasonComplete
				? $"The trade deadline ({DeadlineDate()}) has passed. Trading reopens next season."
				: "Trades can only be made during the regular season, up to the trade deadline.";
			_content.AddChild(UiTheme.CreateLabel(closed, 20, UiTheme.MutedText));
			return;
		}

		switch (_view)
		{
			case View.Menu: BuildMenu(); break;
			case View.TradeAway: BuildTradeAway(); break;
			case View.TradeFor: BuildTradeFor(); break;
		}
		UiTheme.RestoreScroll(_playerScroll, playerScroll);
	}

	private static void ClearChildren(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	// ---------------------------------------------------------------------
	// Menu
	// ---------------------------------------------------------------------

	private string DeadlineDate() =>
		TradeManager.TradeDeadline(_league.Season).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);

	/// <summary>e.g. "Deadline: Feb 5 (12 days)" or "Deadline: today".</summary>
	private string DeadlineText() => TradeManager.DaysUntilDeadline(_league) switch
	{
		null => "Trade deadline passed",
		0 => "Deadline: today!",
		1 => $"Deadline: {DeadlineDate()} (tomorrow)",
		int days => $"Deadline: {DeadlineDate()} ({days} days)",
	};

	private void BuildMenu()
	{
		var rules = UiTheme.CreateLabel(
			$"Trade deadline: {DeadlineDate()}. Teams that end up over the cap must match salaries: roughly up to double what they " +
			"send for small contracts and 125% for big ones, only 110% over the first apron, and no added salary over the second.",
			14, UiTheme.MutedText, HorizontalAlignment.Center);
		rules.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_content.AddChild(rules);
		var tiles = MenuTile.CreateGrid();
		_content.AddChild(tiles);
		tiles.AddChild(MenuTile.Create("Trade Away a Player",
			"Pick one of your players and see what other teams will offer for him.",
			"See offers", highlight: false, onPressed: () => OpenView(View.TradeAway)));
		tiles.AddChild(MenuTile.Create("Trade For a Player",
			"Browse the league's top players and find out what it would take to get one.",
			"Browse players", highlight: false, onPressed: () => OpenView(View.TradeFor)));

		var picks = _context.PicksOwnedBy(_team);
		_content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
		_content.AddChild(UiTheme.CreateLabel("YOUR DRAFT PICKS", 14, UiTheme.MutedText, HorizontalAlignment.Center));
		_content.AddChild(Wrap(UiTheme.CreateLabel(
			picks.Count == 0 ? "None (all traded)" : string.Join("     ", picks.Select(_context.Describe)),
			16, UiTheme.Text, HorizontalAlignment.Center)));
		_content.AddChild(Wrap(UiTheme.CreateLabel(
			"Picks for the next two drafts can be traded. A pick's value depends on where its original team is likely to finish.",
			14, UiTheme.MutedText, HorizontalAlignment.Center)));
	}

	/// <summary>
	/// Lets a label wrap to its container's width. Long unwrapped labels make their container (and the page)
	/// as wide as the text, pushing the screen past the window edge.
	/// </summary>
	private static Label Wrap(Label label)
	{
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		return label;
	}

	// ---------------------------------------------------------------------
	// Shared layout
	// ---------------------------------------------------------------------

	/// <summary>Two cards side by side: a player list on the left, details on the right.</summary>
	private (VBoxContainer List, VBoxContainer Details) TwoColumns(string listTitle)
	{
		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 20);
		_content.AddChild(body);

		var listCard = Card(body);
		listCard.GetParent<Control>().CustomMinimumSize = new Vector2(640, 0);
		listCard.AddChild(UiTheme.CreateLabel(listTitle, 20, UiTheme.Accent));

		var details = Card(body);
		details.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
		return (listCard, details);
	}

	private static VBoxContainer Card(HBoxContainer parent)
	{
		var card = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 12, border: UiTheme.Border));
		parent.AddChild(card);
		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 8);
		card.AddChild(stack);
		return stack;
	}

	private static VBoxContainer ScrollList(VBoxContainer parent)
	{
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		parent.AddChild(scroll);
		var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		list.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(list);
		return list;
	}

	// Columns after the name: (header, width).
	private static readonly (string Header, int Width)[] AwayColumns = { ("Pos", 46), ("Age", 46), ("OVR", 50), ("Contract", 90) };
	private static readonly (string Header, int Width)[] ForColumns = { ("Team", 56), ("Pos", 46), ("Age", 46), ("OVR", 50) };

	/// <summary>Column headings; those in <paramref name="sortable"/> (all, if null) are clickable and sort with <paramref name="sort"/>.</summary>
	private Control HeaderRow((string Header, int Width)[] columns, ListSort sort, ISet<string>? sortable = null)
	{
		Control Heading(string column, HorizontalAlignment alignment = HorizontalAlignment.Center) =>
			sortable is null || sortable.Contains(column)
				? sort.Header(column, FontSize, Refresh, alignment)
				: UiTheme.CreateLabel(column, FontSize, UiTheme.MutedText);

		var cells = columns.Select(c => Heading(c.Header)).ToArray();
		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 10);
		margin.AddThemeConstantOverride("margin_right", 10);
		margin.AddChild(Cells(Heading("Player", HorizontalAlignment.Left), columns, cells));
		return margin;
	}

	private static System.IComparable? SortKey(Player player, Team team, string column) => column switch
	{
		"Player" => $"{player.LastName} {player.FirstName}",
		"Team" => team.Abbreviation,
		"Pos" => (int)player.Position,
		"Age" => player.Age,
		"Contract" => player.ContractYearsRemaining,
		_ => player.Overall,
	};

	private static HBoxContainer Cells(Control name, (string Header, int Width)[] columns, Control[] cells)
	{
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 6);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.CustomMinimumSize = new Vector2(220, 0);
		row.AddChild(name);
		for (int i = 0; i < cells.Length; i++)
		{
			cells[i].CustomMinimumSize = new Vector2(columns[i].Width, 0);
			if (cells[i] is Label label)
			{
				label.HorizontalAlignment = HorizontalAlignment.Center;
				label.MouseFilter = MouseFilterEnum.Ignore;
			}
			row.AddChild(cells[i]);
		}
		return row;
	}

	/// <summary>A clickable row (selects the player). The name is a separate link to his ratings card.</summary>
	private Control PlayerRow(Player player, Team? team, (string Header, int Width)[] columns, Control[] cells, int index)
	{
		bool selected = player == _selected;
		var row = new Button { CustomMinimumSize = new Vector2(0, 34) };
		var background = selected ? UiTheme.RowEven.Lightened(0.1f) : index % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd;
		var border = selected ? UiTheme.Accent : (Color?)null;
		var normal = UiTheme.CreateBox(background, cornerRadius: 4, border: border);
		var hover = UiTheme.CreateBox(background.Lightened(0.06f), cornerRadius: 4, border: border);
		row.AddThemeStyleboxOverride("normal", normal);
		row.AddThemeStyleboxOverride("hover", hover);
		row.AddThemeStyleboxOverride("pressed", hover);
		row.AddThemeStyleboxOverride("hover_pressed", hover);
		row.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		row.Pressed += () =>
		{
			_selected = player;
			_keepPlayerScroll = true;
			Callable.From(Refresh).CallDeferred();
		};

		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.SetAnchorsPreset(LayoutPreset.FullRect);
		margin.AddThemeConstantOverride("margin_left", 10);
		margin.AddThemeConstantOverride("margin_right", 10);
		row.AddChild(margin);
		margin.AddChild(Cells(NameCell(player, team), columns, cells));
		return row;
	}

	/// <summary>Name link (ratings card), plus rookie and injury tags.</summary>
	private Control NameCell(Player player, Team? team, int fontSize = FontSize)
	{
		var name = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		name.AddThemeConstantOverride("separation", 6);
		name.AddChild(NegotiationUi.PlayerLink(this, player, team, fontSize));
		if (player.IsRookie)
			name.AddChild(UiTheme.CreateRookieTag(fontSize - 2));
		if (player.IsInjuredOn(_context.Today))
			name.AddChild(UiTheme.CreateInjuryTag(player.Injury!, _context.Today));
		return name;
	}

	private static Label Cell(string text, Color? color = null) => UiTheme.CreateLabel(text, FontSize, color);

	// ---------------------------------------------------------------------
	// Trade away
	// ---------------------------------------------------------------------

	private void BuildTradeAway()
	{
		var (listCard, details) = TwoColumns("Your Players");
		listCard.AddChild(HeaderRow(AwayColumns, AwaySort));
		var list = ScrollList(listCard);
		_playerScroll = list.GetParent<ScrollContainer>();
		int i = 0;
		foreach (var player in AwaySort.Apply(_team.Roster, (p, column) => SortKey(p, _team, column), p => p.Overall))
		{
			list.AddChild(PlayerRow(player, _team, AwayColumns, new Control[]
			{
				Cell(player.Position.Abbreviation()),
				Cell(player.Age.ToString()),
				Cell(player.Overall.ToString(), UiTheme.RatingColor(player.Overall)),
				Cell(player.ContractDisplay, UiTheme.MutedText),
			}, i++));
		}

		if (_selected is not { } selected || !_team.Roster.Contains(selected))
		{
			details.AddChild(UiTheme.CreateLabel("Pick a player to see the offers for him.", 18, UiTheme.MutedText));
			return;
		}

		details.AddChild(UiTheme.CreateLabel($"Offers for {selected.FullName}", 22, UiTheme.Accent));
		details.AddChild(Wrap(UiTheme.CreateLabel(
			$"{selected.Position.DisplayName()}  ·  Age {selected.Age}  ·  {selected.Overall} OVR  ·  {selected.SalaryDisplay}, {selected.ContractDisplay}",
			15, UiTheme.MutedText)));

		var offers = GameSession.TradeOffersFor(selected).Where(o => TradeManager.IsStillValid(_league, _team, o)).ToList();
		if (offers.Count == 0)
		{
			details.AddChild(UiTheme.CreateLabel("No one has made an offer for him today.", 17, UiTheme.MutedText));
			return;
		}

		var offerList = ScrollList(details);
		offerList.AddThemeConstantOverride("separation", 10);
		foreach (var offer in offers)
			offerList.AddChild(OfferCard(offer, $"{offer.Partner.FullName} offer:", offer.UserGets, "Accept Trade"));
	}

	// ---------------------------------------------------------------------
	// Trade for
	// ---------------------------------------------------------------------

	private void BuildTradeFor()
	{
		var (listCard, details) = TwoColumns("League Players");
		listCard.AddChild(PositionFilters());

		listCard.AddChild(HeaderRow(ForColumns, ForSort, ForSortable));

		var list = ScrollList(listCard);
		_playerScroll = list.GetParent<ScrollContainer>();
		int i = 0;
		foreach (var (player, team) in TopPlayers())
		{
			list.AddChild(PlayerRow(player, team, ForColumns, new Control[]
			{
				Cell(team.Abbreviation, UiTheme.MutedText),
				Cell(player.Position.Abbreviation()),
				Cell(player.Age.ToString()),
				Cell(player.Overall.ToString(), UiTheme.RatingColor(player.Overall)),
			}, i++));
		}

		if (_selected is not { } selected || _league.Teams.FirstOrDefault(t => t != _team && t.Roster.Contains(selected)) is not { } owner)
		{
			details.AddChild(UiTheme.CreateLabel("Pick a player to ask his team about a trade.", 18, UiTheme.MutedText));
			return;
		}

		details.AddChild(NameCell(selected, owner, 24));
		details.AddChild(Wrap(UiTheme.CreateLabel(
			$"{owner.FullName}  ·  {selected.Position.DisplayName()}  ·  Age {selected.Age}  ·  {selected.Overall} OVR  ·  {selected.SalaryDisplay}, {selected.ContractDisplay}",
			15, UiTheme.MutedText)));

		var response = GameSession.AskAboutPlayer(selected);
		var quote = UiTheme.CreateLabel($"\"{response.Message}\"", 17, response.Refused ? UiTheme.Injury : UiTheme.Text);
		quote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		details.AddChild(quote);
		details.AddChild(UiTheme.CreateLabel($"— {owner.Name} front office", 14, UiTheme.MutedText));

		var options = response.Options.Where(o => TradeManager.IsStillValid(_league, _team, o)).ToList();
		if (options.Count == 0)
			return;
		var optionList = ScrollList(details);
		optionList.AddThemeConstantOverride("separation", 10);
		int n = 1;
		foreach (var option in options)
			optionList.AddChild(OfferCard(option, $"Option {n++}: you send", option.UserGives, "Make Trade"));
	}

	/// <summary>All / PG / SG / SF / PF / C toggles for the league list.</summary>
	private Control PositionFilters()
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 6);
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
			row.AddChild(button);
		}
		row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		row.AddChild(UiTheme.CreateLabel($"Top {ListCount}", 14, UiTheme.MutedText));
		return row;
	}

	/// <summary>
	/// The top 25 players on other teams for the current sort (and position filter). By OVR or Age, that's
	/// simply the first 25. By position, it's the best five at each position (or the best 25 at the filtered
	/// one), grouped PG to C (or C to PG).
	/// </summary>
	private IEnumerable<(Player Player, Team Team)> TopPlayers()
	{
		var players = _league.Teams.Where(t => t != _team)
			.SelectMany(t => t.Roster.Select(p => (Player: p, Team: t)))
			.Where(x => _positionFilter is null || x.Player.Position == _positionFilter)
			.ToList();

		if (ForSort.Column == "Pos")
		{
			int perPosition = _positionFilter is null ? ListCount / System.Enum.GetValues<Position>().Length : ListCount;
			var best = players.GroupBy(x => x.Player.Position)
				.SelectMany(g => g.OrderByDescending(x => x.Player.Overall).Take(perPosition));
			return ForSort.Apply(best, (x, column) => SortKey(x.Player, x.Team, column), x => x.Player.Overall);
		}
		return ForSort.Apply(players, (x, column) => SortKey(x.Player, x.Team, column), x => x.Player.Overall).Take(ListCount);
	}

	// ---------------------------------------------------------------------
	// Offers
	// ---------------------------------------------------------------------

	/// <summary>A card listing one side of a trade (the side that changes from offer to offer), with a button to make it.</summary>
	private Control OfferCard(TradeOffer offer, string heading, TradePackage shown, string buttonText)
	{
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 6, paddingHorizontal: 14, paddingVertical: 10, border: UiTheme.Border));
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 16);
		card.AddChild(row);

		var assets = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		assets.AddThemeConstantOverride("separation", 4);
		row.AddChild(assets);
		assets.AddChild(UiTheme.CreateLabel(heading, 15, UiTheme.MutedText));
		var owner = shown == offer.UserGets ? offer.Partner : _team;
		foreach (var line in AssetLines(shown, owner))
			assets.AddChild(line);

		var button = new Button { Text = buttonText, CustomMinimumSize = new Vector2(150, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		button.AddThemeFontSizeOverride("font_size", 16);
		button.Pressed += () => ConfirmTrade(offer);
		row.AddChild(button);
		return card;
	}

	/// <summary>
	/// Per player: "Name (R)  78 OVR", with "SF · 24 yrs · $12.0M, 3 yrs" underneath (two lines, so offer
	/// cards fit the narrower details column). Per pick: one line.
	/// </summary>
	private IEnumerable<Control> AssetLines(TradePackage package, Team owner)
	{
		foreach (var player in package.Players.OrderByDescending(p => p.Overall))
		{
			var block = new VBoxContainer();
			block.AddThemeConstantOverride("separation", 0);
			var top = new HBoxContainer();
			top.AddThemeConstantOverride("separation", 10);
			top.AddChild(NameCell(player, owner));
			top.AddChild(UiTheme.CreateLabel($"{player.Overall} OVR", FontSize, UiTheme.RatingColor(player.Overall)));
			block.AddChild(top);
			block.AddChild(Wrap(UiTheme.CreateLabel(
				$"{player.Position.Abbreviation()}  ·  {player.Age} yrs  ·  {player.SalaryDisplay}, {player.ContractDisplay}", 14, UiTheme.MutedText)));
			yield return block;
		}
		foreach (var pick in package.Picks)
			yield return Wrap(UiTheme.CreateLabel("Pick: " + _context.Describe(pick), FontSize, UiTheme.Text));
	}

	private static string Summary(TradePackage package, TradeManager.Context context) =>
		string.Join(", ", package.Players.Select(p => $"{p.FullName} ({p.Overall} OVR)")
			.Concat(package.Picks.Select(p => $"the {p.Name} pick ({p.OriginalTeam.Abbreviation})")));

	private void ConfirmTrade(TradeOffer offer)
	{
		string message =
			$"You send: {Summary(offer.UserGives, _context)}.\n" +
			$"You get: {Summary(offer.UserGets, _context)}.\n\n" +
			"Coach Johnson will redo your rotation to fit the new roster. This can't be undone.";
		ConfirmPopup.Show(this, $"Trade with the {offer.Partner.Name}?", message, "Make Trade", "Cancel", () =>
		{
			GameSession.ExecuteTrade(offer);
			_selected = null;
			Callable.From(() =>
			{
				Refresh();
				ConfirmPopup.Show(this, "Trade Complete",
					$"The deal with the {offer.Partner.FullName} is done. Check Game Strategy to fine-tune your new rotation.",
					confirmText: "OK", cancelText: null);
			}).CallDeferred();
		});
	}
}
