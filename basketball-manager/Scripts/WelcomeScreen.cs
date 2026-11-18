using Godot;

public partial class WelcomeScreen : BaseScreen
{
	public override void _Ready()
	{
		GetNode<Button>("%NewGameButton").Pressed += BeginNewGame;
		GetNode<Button>("%LoadGameButton").Pressed += OnLoadGamePressed;
		GetNode<Button>("%OptionsButton").Pressed += OnOptionsPressed;
	}

	private void OnLoadGamePressed()
	{
		SaveFilesScreen.OpenedForNewGame = false;
		ChangeScreen("SaveFilesScreen");
	}

	// TODO: Navigate to SettingsScreen once options are implemented.
	private void OnOptionsPressed() => GD.Print("Options: not implemented yet");
}
