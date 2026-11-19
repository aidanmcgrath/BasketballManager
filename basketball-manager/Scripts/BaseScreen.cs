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
	/// A "View Roster" button for screen headers. The roster's Back button returns to <paramref name="returnTo"/>.
	/// </summary>
	protected Button CreateRosterButton(string returnTo)
	{
		var button = new Button
		{
			Text = "View Roster",
			CustomMinimumSize = new Vector2(140, 38),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		button.AddThemeFontSizeOverride("font_size", 17);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		button.Pressed += () =>
		{
			RosterScreen.ReturnTo = returnTo;
			ChangeScreen("RosterScreen");
		};
		return button;
	}

	/// <summary>
	/// A "Draft Prospects" button for offseason screen headers: opens a read-only preview of the draft class
	/// and the user's picks. Its Back button returns to <paramref name="returnTo"/>.
	/// </summary>
	protected Button CreateDraftPreviewButton(string returnTo)
	{
		var button = new Button
		{
			Text = "Draft Prospects",
			CustomMinimumSize = new Vector2(160, 38),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		button.AddThemeFontSizeOverride("font_size", 17);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		button.Pressed += () =>
		{
			DraftScreen.PreviewReturnTo = returnTo;
			ChangeScreen("DraftScreen");
		};
		return button;
	}

	/// <summary>
	/// Plays the user's next game (plus the league's games around it), saves, and opens the
	/// game summary screen. Does nothing if the game can't be played (season over, or an injured
	/// player still has minutes).
	/// </summary>
	protected void PlayNextGame()
	{
		var game = GameSession.SimulateNextGame(out var injuries);
		if (game is null)
			return;
		GameSession.AutoSave();

		GameResultScreen.Game = game;
		GameResultScreen.Injuries = injuries;
		ChangeScreen("GameResultScreen");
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
