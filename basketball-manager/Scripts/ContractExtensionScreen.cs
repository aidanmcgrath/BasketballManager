using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Offseason step: negotiate new contracts with the user's players whose deals have expired.
/// The list of players is on the left; the selected player's negotiation is on the right
/// (his asking price, his reaction to the last offer, and the offer form).
/// </summary>
public partial class ContractExtensionScreen : BaseScreen
{
	private static readonly Color GoodColor = new(0.45f, 0.85f, 0.45f);

	private Team _team = null!;
	private Season _season = null!;
	private Offseason _offseason = null!;
	private int _selected;

	private Label _payrollLabel = null!;
	private VBoxContainer _playerList = null!;
	private VBoxContainer _negotiationPanel = null!;

	/// <summary>True while this is the current offseason step (false when looking back at it).</summary>
	private bool IsCurrentStep => _offseason.Stage == OffseasonStage.ContractExtensions;

	public override void _Ready()
	{
		// Normally reached from the hub. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;
		if (_season.Offseason is null)
		{
			if (!_season.IsRegularSeasonComplete)
				GameSession.SimulateThrough(_season.Games[^1].Date);
			GameSession.EnsurePlayoffsStarted();
			GameSession.SimulateRestOfPlayoffs();
			GameSession.StartOffseason();
		}
		while (_season.Offseason!.Stage < OffseasonStage.ContractExtensions)
			GameSession.FinishOffseasonStage();
		GameSession.EnsureOffseasonStepStarted();
		_offseason = _season.Offseason;

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(BuildHeader());

		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 20);
		content.AddChild(body);

		// Left: the players with expiring contracts.
		var listCard = CreateCard(body, expand: false);
		listCard.CustomMinimumSize = new Vector2(400, 0);
		listCard.AddChild(UiTheme.CreateLabel("EXPIRING CONTRACTS", 15, UiTheme.Accent));
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		listCard.AddChild(scroll);
		_playerList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_playerList.AddThemeConstantOverride("separation", 4);
		scroll.AddChild(_playerList);

		// Right: the selected player's negotiation.
		_negotiationPanel = CreateCard(body, expand: true);

		content.AddChild(BuildFooter());
		Refresh();
	}

	private Control BuildHeader()
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 16, paddingVertical: 8));
		var row = new HBoxContainer();
		header.AddChild(row);

		var title = UiTheme.CreateLabel("Contract Extensions", 28, _team.Colors.TextOnPrimary);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(title);

		_payrollLabel = UiTheme.CreateLabel("", 18, _team.Colors.TextOnPrimary with { A = 0.9f });
		row.AddChild(_payrollLabel);
		row.AddThemeConstantOverride("separation", 20);
		row.AddChild(CreateDraftPreviewButton("ContractExtensionScreen"));
		row.AddChild(CreateRosterButton("ContractExtensionScreen"));
		return header;
	}

	private Control BuildFooter()
	{
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		footer.AddThemeConstantOverride("separation", 20);
		if (IsCurrentStep)
			footer.AddChild(UiTheme.CreateLabel("Players you don't re-sign will become free agents.", 15, UiTheme.MutedText));

		var button = new Button { Text = IsCurrentStep ? "Continue" : "Back to Hub", CustomMinimumSize = new Vector2(220, 48) };
		button.AddThemeFontSizeOverride("font_size", 19);
		button.Pressed += OnContinuePressed;
		footer.AddChild(button);
		return footer;
	}

	private static VBoxContainer CreateCard(HBoxContainer parent, bool expand)
	{
		var card = new PanelContainer();
		if (expand)
			card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 20, paddingVertical: 14, border: UiTheme.Border));
		parent.AddChild(card);
		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 10);
		card.AddChild(stack);
		return stack;
	}

	/// <summary>Rebuilds the player list, the negotiation panel and the payroll.</summary>
	private void Refresh()
	{
		// Next season's committed salaries: everyone under contract (including anyone just re-signed).
		decimal payroll = _team.Roster.Where(p => p.ContractYearsRemaining > 0).Sum(p => p.Salary);
		_payrollLabel.Text = $"Next season payroll: {ContractNegotiation.Money(payroll)}";

		ClearChildren(_playerList);
		var negotiations = _offseason.Negotiations;
		if (negotiations.Count == 0)
			_playerList.AddChild(UiTheme.CreateLabel("No contracts expired this offseason.", 16, UiTheme.MutedText));
		for (int i = 0; i < negotiations.Count; i++)
			_playerList.AddChild(BuildPlayerRow(negotiations[i], i));

		ClearChildren(_negotiationPanel);
		if (negotiations.Count == 0)
		{
			_negotiationPanel.AddChild(UiTheme.CreateLabel("Nobody to negotiate with. Press Continue to move on.", 18, UiTheme.MutedText));
			return;
		}
		_selected = System.Math.Clamp(_selected, 0, negotiations.Count - 1);
		BuildNegotiation(negotiations[_selected]);
	}

	private static void ClearChildren(Node node)
	{
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	/// <summary>A clickable row: name, position/age/OVR, and where talks stand.</summary>
	private Control BuildPlayerRow(ContractNegotiation negotiation, int index)
	{
		var player = negotiation.Player;
		bool selected = index == _selected;

		var button = new Button { CustomMinimumSize = new Vector2(0, 58), ToggleMode = false };
		var style = UiTheme.CreateBox(selected ? UiTheme.RowEven.Lightened(0.08f) : UiTheme.RowEven, cornerRadius: 6,
			border: selected ? UiTheme.Accent : UiTheme.Border);
		if (selected)
			style.SetBorderWidthAll(2);
		foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
			button.AddThemeStyleboxOverride(state, state == "normal" ? style : UiTheme.CreateBox(UiTheme.RowEven.Lightened(0.1f), cornerRadius: 6, border: selected ? UiTheme.Accent : UiTheme.Border));
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		button.Pressed += () =>
		{
			_selected = index;
			Callable.From(Refresh).CallDeferred();
		};

		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.SetAnchorsPreset(LayoutPreset.FullRect);
		margin.AddThemeConstantOverride("margin_left", 12);
		margin.AddThemeConstantOverride("margin_right", 12);
		button.AddChild(margin);

		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddChild(row);

		var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
		info.AddThemeConstantOverride("separation", -2);
		info.AddChild(Ignored(UiTheme.CreateLabel(player.FullName, 17)));
		info.AddChild(Ignored(UiTheme.CreateLabel($"{player.Position.Abbreviation()}  ·  Age {player.Age}  ·  {player.Overall} OVR", 13, UiTheme.MutedText)));
		row.AddChild(info);

		var (statusText, statusColor) = StatusOf(negotiation);
		row.AddChild(Ignored(UiTheme.CreateLabel(statusText, 14, statusColor)));
		return button;
	}

	private static Label Ignored(Label label)
	{
		label.MouseFilter = MouseFilterEnum.Ignore;
		return label;
	}

	private static (string Text, Color Color) StatusOf(ContractNegotiation n) => n.Status switch
	{
		NegotiationStatus.Signed => ($"Signed · {n.SignedYears} yr", GoodColor),
		NegotiationStatus.Refused => ("Refused", UiTheme.Injury),
		NegotiationStatus.Released => ("Released", UiTheme.MutedText),
		_ when n.OffersMade == 0 => ("Not started", UiTheme.MutedText),
		_ => ($"{n.OffersLeft} offer{(n.OffersLeft == 1 ? "" : "s")} left", UiTheme.Accent),
	};

	/// <summary>The right-hand panel: who he is, what he wants, how he reacted, and the offer form.</summary>
	private void BuildNegotiation(ContractNegotiation negotiation)
	{
		var player = negotiation.Player;
		var panel = _negotiationPanel;

		panel.AddChild(NegotiationUi.PlayerLink(this, player, _team, 28));
		panel.AddChild(UiTheme.CreateLabel(
			$"{player.Position.DisplayName()}  ·  Age {player.Age}  ·  {player.Overall} OVR",
			16, UiTheme.MutedText));

		var stats = _season.StatsFor(player);
		string line = stats is null || stats.GamesPlayed == 0
			? "Did not play this season"
			: $"This season: {stats.PointsPerGame.ToString("0.0", CultureInfo.InvariantCulture)} PPG  ·  " +
			  $"{stats.ReboundsPerGame.ToString("0.0", CultureInfo.InvariantCulture)} RPG  ·  " +
			  $"{stats.AssistsPerGame.ToString("0.0", CultureInfo.InvariantCulture)} APG";
		panel.AddChild(UiTheme.CreateLabel(line, 15, UiTheme.MutedText));

		panel.AddChild(new HSeparator());

		// What he wants.
		panel.AddChild(UiTheme.CreateLabel("ASKING FOR", 14, UiTheme.MutedText));
		panel.AddChild(UiTheme.CreateLabel(
			$"{ContractNegotiation.YearsText(negotiation.AskingYears)}  ·  {ContractNegotiation.Money(negotiation.AskingSalary)} per year",
			24, UiTheme.Accent));

		// His reaction to the last offer.
		if (negotiation.LastResponse is { } response)
			panel.AddChild(NegotiationUi.ResponseBubble(player, response, negotiation.LastReaction, negotiation.Status));

		if (!negotiation.IsOpen)
		{
			var (text, color) = negotiation.Status switch
			{
				NegotiationStatus.Signed => ($"Signed: {ContractNegotiation.YearsText(negotiation.SignedYears!.Value)}, {ContractNegotiation.Money(negotiation.SignedSalary!.Value)} per year", GoodColor),
				NegotiationStatus.Refused => ("Talks are over. He'll become a free agent.", UiTheme.Injury),
				_ => ("You let him go. He'll become a free agent.", UiTheme.MutedText),
			};
			panel.AddChild(UiTheme.CreateLabel(text, 20, color));
			return;
		}

		if (!IsCurrentStep)
			return;

		BuildOfferForm(negotiation);
	}


	/// <summary>Years and salary inputs (starting at his ask), offers left, and Make Offer / Let Him Go.</summary>
	private void BuildOfferForm(ContractNegotiation negotiation)
	{
		var panel = _negotiationPanel;
		panel.AddChild(new HSeparator());
		panel.AddChild(UiTheme.CreateLabel("YOUR OFFER", 14, UiTheme.MutedText));

		var form = new HBoxContainer();
		form.AddThemeConstantOverride("separation", 24);
		panel.AddChild(form);

		var years = NegotiationUi.CreateSpinBox(ContractNegotiation.MinYears, ContractNegotiation.MaxYears, 1, negotiation.AskingYears, "", " yrs");
		var salary = NegotiationUi.CreateSpinBox((double)ContractNegotiation.MinSalary, (double)ContractNegotiation.MaxSalary, 0.1,
			(double)negotiation.AskingSalary, "$", "M");
		form.AddChild(NegotiationUi.LabeledField("Years", years, 140));
		form.AddChild(NegotiationUi.LabeledField("Salary per year", salary, 180));

		var offersLeft = UiTheme.CreateLabel(
			$"{negotiation.OffersLeft} of {ContractNegotiation.MaxOffers} offers left",
			16, negotiation.OffersLeft == 1 ? UiTheme.Injury : UiTheme.Accent);
		offersLeft.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		form.AddChild(offersLeft);

		var buttons = new HBoxContainer();
		buttons.AddThemeConstantOverride("separation", 14);
		panel.AddChild(buttons);

		var offer = new Button { Text = "Make Offer", CustomMinimumSize = new Vector2(200, 48) };
		offer.AddThemeFontSizeOverride("font_size", 19);
		offer.Pressed += () =>
		{
			negotiation.MakeOffer((int)years.Value, (decimal)System.Math.Round(salary.Value, 1));
			GameSession.AutoSave();
			Callable.From(Refresh).CallDeferred();
		};
		buttons.AddChild(offer);

		var release = new Button { Text = "Let Him Go", CustomMinimumSize = new Vector2(160, 48) };
		release.AddThemeFontSizeOverride("font_size", 17);
		release.Pressed += () => ConfirmPopup.Show(this, "Let him go?",
			$"{negotiation.Player.FullName} will become a free agent, and you won't be able to negotiate with him again this offseason.",
			"Let Him Go", "Cancel", () =>
			{
				negotiation.Release();
				GameSession.AutoSave();
				Refresh();
			}, destructive: true);
		buttons.AddChild(release);
	}



	/// <summary>Finishes the step (after a warning if anyone is still unsigned), or just goes back when looking back at it.</summary>
	private void OnContinuePressed()
	{
		if (!IsCurrentStep)
		{
			ChangeScreen("MainHub");
			return;
		}

		void Finish()
		{
			GameSession.FinishOffseasonStage();
			GameSession.AutoSave();
			ChangeScreen("MainHub");
		}

		int open = _offseason.Negotiations.Count(n => n.IsOpen);
		if (open == 0)
		{
			Finish();
			return;
		}
		ConfirmPopup.Show(this, "Unsigned players",
			open == 1
				? "1 player still hasn't signed. He'll become a free agent if you continue."
				: $"{open} players still haven't signed. They'll become free agents if you continue.",
			"Continue", "Keep Negotiating", Finish);
	}
}
