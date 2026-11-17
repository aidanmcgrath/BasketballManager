using Godot;

public partial class WelcomeScreen : BaseScreen
{
	public override void _Ready()
	{
		GetNode<Button>("%NewGameButton").Pressed += OnNewGamePressed;
		GetNode<Button>("%LoadGameButton").Pressed += OnLoadGamePressed;
		GetNode<Button>("%OptionsButton").Pressed += OnOptionsPressed;
	}

	private void OnNewGamePressed()
	{
		GameSession.StartNewGame();
		ChangeScreen("TeamSelectionScreen");
	}

	// TODO: Navigate to SaveFilesScreen once saving/loading is implemented.
	private void OnLoadGamePressed() => GD.Print("Load Game: not implemented yet");

	// TODO: Navigate to SettingsScreen once options are implemented.
	private void OnOptionsPressed() => GD.Print("Options: not implemented yet");
}
