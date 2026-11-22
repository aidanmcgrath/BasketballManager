using Godot;

/// <summary>
/// Game-wide sound (an autoload, so it lives for the whole session and survives scene changes).
///
/// Button clicks: every button that enters the scene tree (in .tscn scenes, built in code, or inside popups)
/// gets the click sound hooked to its Pressed signal, so no screen has to do anything. Pressed only fires for
/// a real click on an enabled button, so disabled buttons stay silent.
/// </summary>
public partial class AudioManager : Node
{
	private const string ButtonClickPath = "res://Scripts/Assets/Audio/SFX/ButtonClick1.wav";

	/// <summary>How many clicks can overlap (quick double-clicks don't cut each other off).</summary>
	private const int ClickPolyphony = 4;

	private AudioStreamPlayer _clickPlayer = null!;

	public override void _Ready()
	{
		// Keep playing while the game is paused (e.g. clicking buttons on a pause menu).
		ProcessMode = ProcessModeEnum.Always;

		_clickPlayer = new AudioStreamPlayer
		{
			Stream = GD.Load<AudioStream>(ButtonClickPath),
			MaxPolyphony = ClickPolyphony,
		};
		AddChild(_clickPlayer);

		// Buttons already in the tree (the first scene loads before or alongside this autoload)...
		HookButtonsUnder(GetTree().Root);
		// ...and every button added from now on.
		GetTree().NodeAdded += OnNodeAdded;
	}

	public override void _ExitTree()
	{
		GetTree().NodeAdded -= OnNodeAdded;
	}

	/// <summary>Plays the button click sound.</summary>
	public void PlayClick()
	{
		if (_clickPlayer.Stream is not null)
			_clickPlayer.Play();
	}

	private void OnNodeAdded(Node node)
	{
		if (node is BaseButton button)
			Hook(button);
	}

	private void HookButtonsUnder(Node node)
	{
		if (node is BaseButton button)
			Hook(button);
		foreach (var child in node.GetChildren())
			HookButtonsUnder(child);
	}

	/// <summary>
	/// Connects the click sound to the button's Pressed signal. Screens sometimes remove a button and add it
	/// back (e.g. when a list is rebuilt), so it's only connected once.
	/// </summary>
	private void Hook(BaseButton button)
	{
		var click = new Callable(this, MethodName.PlayClick);
		if (!button.IsConnected(BaseButton.SignalName.Pressed, click))
			button.Connect(BaseButton.SignalName.Pressed, click);
	}
}
