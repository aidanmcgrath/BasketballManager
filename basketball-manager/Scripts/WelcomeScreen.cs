using Godot;

/// <summary>
/// The title screen: the backdrop art with the title and menu buttons in a column on the left. A dark fade
/// across the left side keeps the text readable over the busy image, and the buttons are see-through so the
/// art shows behind them.
/// </summary>
public partial class WelcomeScreen : BaseScreen
{
	/// <summary>Button background opacity (normal / hovered / pressed).</summary>
	private const float ButtonAlpha = 0.55f;
	private const float ButtonHoverAlpha = 0.85f;

	/// <summary>The game's name as players see it (the window title).</summary>
	public const string GameTitle = "Full Court Press";

	public override void _Ready()
	{
		// The window shows the game's name. (The Godot project keeps its original name, since that also
		// decides where save files live; renaming it would make existing saves disappear.)
		GetWindow().Title = $"{GameTitle}: NBA Head Coach Simulator";

		GetNode<TextureRect>("%Shade").Texture = CreateShade();

		foreach (var name in new[] { "%NewGameButton", "%LoadGameButton", "%OptionsButton" })
			StyleMenuButton(GetNode<Button>(name));

		GetNode<Button>("%NewGameButton").Pressed += BeginNewGame;
		GetNode<Button>("%LoadGameButton").Pressed += OnLoadGamePressed;
		GetNode<Button>("%OptionsButton").Pressed += OnOptionsPressed;
	}

	/// <summary>
	/// A left-to-right fade: dark behind the title and buttons, clearing by the middle of the screen so the
	/// dunk on the right is untouched.
	/// </summary>
	private static GradientTexture2D CreateShade()
	{
		var dark = new Color(0.03f, 0.04f, 0.07f);
		var gradient = new Gradient
		{
			Offsets = new[] { 0f, 0.38f, 0.62f },
			Colors = new[] { dark with { A = 0.82f }, dark with { A = 0.6f }, dark with { A = 0f } },
		};
		return new GradientTexture2D
		{
			Gradient = gradient,
			FillFrom = new Vector2(0, 0),
			FillTo = new Vector2(1, 0),
			Width = 256,
			Height = 4,
		};
	}

	/// <summary>See-through dark buttons with a light border; hover and press fill in with the accent orange.</summary>
	private static void StyleMenuButton(Button button)
	{
		var dark = new Color(0.06f, 0.07f, 0.10f);
		var border = new Color(1f, 1f, 1f, 0.3f);
		button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(dark with { A = ButtonAlpha }, cornerRadius: 8, border: border));
		button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.Accent with { A = ButtonHoverAlpha }, cornerRadius: 8, border: border));
		button.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 8, border: border));
		button.AddThemeStyleboxOverride("hover_pressed", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 8, border: border));
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

		// White text with a dark outline reads well over both the dark fill and the orange hover.
		button.AddThemeColorOverride("font_color", UiTheme.Text);
		button.AddThemeColorOverride("font_hover_color", Colors.White);
		button.AddThemeColorOverride("font_pressed_color", Colors.White);
		button.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
		button.AddThemeConstantOverride("outline_size", 4);
	}

	private void OnLoadGamePressed()
	{
		SaveFilesScreen.OpenedForNewGame = false;
		ChangeScreen("SaveFilesScreen");
	}

	// TODO: Navigate to SettingsScreen once options are implemented.
	private void OnOptionsPressed() => GD.Print("Options: not implemented yet");
}
