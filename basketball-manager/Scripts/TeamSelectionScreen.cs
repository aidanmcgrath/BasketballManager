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

	private void OnTeamSelected(Team team)
	{
		GameSession.SelectedTeam = team;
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
			CustomMinimumSize = new Vector2(0, 36),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		button.AddThemeFontSizeOverride("font_size", 16);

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
