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
}
