using Godot;

public abstract partial class BaseScreen : Control
{
	protected const string ScenesPath = "res://Scenes/";

	/// <summary>Switches to another screen by scene file name, e.g. "TeamSelectionScreen".</summary>
	protected void ChangeScreen(string sceneName)
	{
		var error = GetTree().ChangeSceneToFile($"{ScenesPath}{sceneName}.tscn");
		if (error != Error.Ok)
			GD.PushError($"Failed to change to screen '{sceneName}': {error}");
	}

	/// <summary>
	/// Starts the new-game flow in the first free save slot. If all slots are full,
	/// sends the user to the Load Game screen to delete one first.
	/// </summary>
	protected void BeginNewGame()
	{
		if (SaveManager.FirstFreeSlot() is not { } slot)
		{
			SaveFilesScreen.OpenedForNewGame = true;
			ChangeScreen("SaveFilesScreen");
			return;
		}

		GameSession.StartNewGame(slot);
		ChangeScreen("CoachCreationScreen");
	}
}
