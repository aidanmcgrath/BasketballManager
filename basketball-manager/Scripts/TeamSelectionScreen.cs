using System;
using System.Linq;
using Godot;

public partial class TeamSelectionScreen : BaseScreen
{
	private static readonly Color ConferenceHeaderColor = new(1f, 0.55f, 0.1f);
	private static readonly Color DivisionHeaderColor = new(0.7f, 0.72f, 0.78f);

	public override void _Ready()
	{
		var container = GetNode<VBoxContainer>("%ConferencesContainer");
		// The league normally exists already (created by New Game). Falling back to a
		// fresh one lets this scene be run on its own with F6 for testing.
		var league = GameSession.League ?? GameSession.StartNewGame();
		var teams = league.Teams;

		AddRandomTeamButton(teams);

		foreach (var conference in Enum.GetValues<Conference>())
		{
			container.AddChild(CreateHeader($"{conference} Conference", 24, ConferenceHeaderColor));

			var divisionsRow = new HBoxContainer();
			divisionsRow.AddThemeConstantOverride("separation", 16);
			container.AddChild(divisionsRow);

			foreach (var division in LeagueStructure.DivisionsIn(conference))
			{
				var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				column.AddThemeConstantOverride("separation", 6);
				divisionsRow.AddChild(column);

				column.AddChild(CreateHeader(division.ToString(), 16, DivisionHeaderColor));

				foreach (var team in teams.Where(t => t.Division == division).OrderBy(t => t.FullName))
					column.AddChild(CreateTeamButton(team));
			}
		}
	}

	/// <summary>A "Random Team" button just under the title, which picks any team for the user.</summary>
	private void AddRandomTeamButton(System.Collections.Generic.IReadOnlyList<Team> teams)
	{
		var button = new Button
		{
			Text = "Random Team",
			CustomMinimumSize = new Vector2(220, 40),
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
		};
		button.AddThemeFontSizeOverride("font_size", 18);
		button.AddThemeStyleboxOverride("normal", CreateButtonStyle(UiTheme.Accent.Darkened(0.15f)));
		button.AddThemeStyleboxOverride("hover", CreateButtonStyle(UiTheme.Accent));
		button.AddThemeStyleboxOverride("pressed", CreateButtonStyle(UiTheme.Accent.Darkened(0.35f)));
		button.AddThemeStyleboxOverride("focus", CreateFocusStyle());
		foreach (var colorName in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
			button.AddThemeColorOverride(colorName, Colors.White);
		button.Pressed += () => OnTeamSelected(teams[Random.Shared.Next(teams.Count)]);

		var title = GetNode<Label>("MarginContainer/VBoxContainer/TitleLabel");
		title.AddSibling(button);
	}

	private void OnTeamSelected(Team team)
	{
		// (Also drops the team's morale: a new coach is taking over.)
		GameSession.ChooseTeamForNewGame(team);
		ChangeScreen("TeamWelcomeScreen");
	}

	private static Label CreateHeader(string text, int fontSize, Color color)
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", fontSize);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	private Button CreateTeamButton(Team team)
	{
		var button = new Button
		{
			Text = team.FullName,
			Alignment = HorizontalAlignment.Left,
			CustomMinimumSize = new Vector2(0, 36),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		button.AddThemeFontSizeOverride("font_size", 16);

		// The team's OVR sits at the right end of the button.
		var overall = UiTheme.CreateLabel($"{team.Overall} OVR", 14, team.Colors.TextOnPrimary with { A = 0.85f },
			HorizontalAlignment.Right);
		overall.MouseFilter = MouseFilterEnum.Ignore;
		overall.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		overall.OffsetRight = -10;
		button.AddChild(overall);

		var primary = team.Colors.Primary;
		button.AddThemeStyleboxOverride("normal", CreateButtonStyle(primary));
		button.AddThemeStyleboxOverride("hover", CreateButtonStyle(primary.Lightened(0.15f)));
		button.AddThemeStyleboxOverride("pressed", CreateButtonStyle(primary.Darkened(0.2f)));
		button.AddThemeStyleboxOverride("focus", CreateFocusStyle());

		var textColor = team.Colors.TextOnPrimary;
		foreach (var colorName in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
			button.AddThemeColorOverride(colorName, textColor);

		button.Pressed += () => OnTeamSelected(team);
		return button;
	}

	private static StyleBoxFlat CreateButtonStyle(Color background)
	{
		// A faint light border keeps dark-colored teams (e.g. Nets) visible on the dark background.
		var style = new StyleBoxFlat
		{
			BgColor = background,
			BorderColor = new Color(1f, 1f, 1f, 0.2f),
		};
		style.SetBorderWidthAll(1);
		style.SetCornerRadiusAll(4);
		style.SetContentMarginAll(6);
		return style;
	}

	private static StyleBoxFlat CreateFocusStyle()
	{
		var style = new StyleBoxFlat
		{
			DrawCenter = false,
			BorderColor = Colors.White,
		};
		style.SetBorderWidthAll(2);
		style.SetCornerRadiusAll(4);
		return style;
	}
}
