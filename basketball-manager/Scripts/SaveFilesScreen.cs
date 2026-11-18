using System;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Load Game screen: the five save slots, each with its coach, team and in-game month/year,
/// plus Load and Delete buttons. Also used when starting a new game with every slot full:
/// the user is asked to delete a save, after which they can start the new game here.
/// </summary>
public partial class SaveFilesScreen : BaseScreen
{
	/// <summary>Set before opening this screen when it's being shown because New Game found no free slot.</summary>
	public static bool OpenedForNewGame { get; set; }

	private const int SwatchWidth = 10;

	private bool _forNewGame;
	private VBoxContainer _slotList = null!;
	private Label _notice = null!;
	private Button _newGameButton = null!;

	public override void _Ready()
	{
		_forNewGame = OpenedForNewGame;
		OpenedForNewGame = false;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8, border: UiTheme.Border));
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("WelcomeScreen");

		_slotList = GetNode<VBoxContainer>("%SlotList");
		_notice = GetNode<Label>("%NoticeLabel");
		_newGameButton = GetNode<Button>("%NewGameButton");
		_newGameButton.Pressed += BeginNewGame;

		Refresh();
	}

	/// <summary>Rebuilds the slot list (e.g. after a delete) and the new-game notice/button.</summary>
	private void Refresh()
	{
		foreach (var child in _slotList.GetChildren())
		{
			_slotList.RemoveChild(child);
			child.QueueFree();
		}

		for (int slot = 1; slot <= SaveManager.SlotCount; slot++)
			_slotList.AddChild(BuildSlotCard(slot));

		if (_forNewGame)
		{
			bool hasFreeSlot = SaveManager.FirstFreeSlot() is not null;
			_notice.Visible = true;
			_notice.Text = hasFreeSlot
				? "A save slot is free. You can start your new game now."
				: $"All {SaveManager.SlotCount} save slots are full. Delete a save to start a new game.";
			_newGameButton.Visible = hasFreeSlot;
		}
	}

	private Control BuildSlotCard(int slot)
	{
		bool used = SaveManager.IsSlotUsed(slot);
		var summary = used ? SaveManager.GetSummary(slot) : null;

		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(used ? UiTheme.RowEven : UiTheme.RowOdd, cornerRadius: 6, paddingHorizontal: 14, paddingVertical: 10, border: UiTheme.Border));

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 14);
		card.AddChild(row);

		// Team color stripe (grey when empty).
		var team = summary is null ? null : LeagueFactory.CreateNbaTeams().FirstOrDefault(t => t.Abbreviation == summary.TeamAbbreviation);
		var swatch = new PanelContainer { CustomMinimumSize = new Vector2(SwatchWidth, 64) };
		swatch.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team?.Colors.Primary ?? UiTheme.RowOdd.Lightened(0.1f), cornerRadius: 3, border: UiTheme.Border));
		row.AddChild(swatch);

		var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		info.AddThemeConstantOverride("separation", 0);
		row.AddChild(info);
		info.AddChild(UiTheme.CreateLabel($"SLOT {slot}", 13, UiTheme.MutedText));

		if (!used)
		{
			info.AddChild(UiTheme.CreateLabel("Empty", 20, UiTheme.MutedText));
			return card;
		}

		if (summary is null)
		{
			// The save exists but its summary can't be read; still allow deleting it.
			info.AddChild(UiTheme.CreateLabel("Unreadable save", 20, UiTheme.Injury));
			row.AddChild(CreateDeleteButton(slot, "this unreadable save"));
			return card;
		}

		string monthYear = summary.CurrentDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
		info.AddChild(UiTheme.CreateLabel(summary.CoachFullName, 20));
		info.AddChild(UiTheme.CreateLabel($"{summary.TeamName}  ·  {monthYear}", 16, UiTheme.MutedText));

		var loadButton = new Button { Text = "Load", CustomMinimumSize = new Vector2(110, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		loadButton.AddThemeFontSizeOverride("font_size", 18);
		loadButton.Pressed += () => LoadSlot(slot);
		row.AddChild(loadButton);

		row.AddChild(CreateDeleteButton(slot, $"{summary.CoachFullName} ({summary.TeamName}, {monthYear})"));
		return card;
	}

	private Button CreateDeleteButton(int slot, string description)
	{
		var button = new Button { Text = "Delete", CustomMinimumSize = new Vector2(100, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		button.AddThemeFontSizeOverride("font_size", 18);
		button.AddThemeColorOverride("font_color", UiTheme.Injury);
		button.AddThemeColorOverride("font_hover_color", UiTheme.Injury.Lightened(0.2f));
		button.Pressed += () => ConfirmPopup.Show(
			this,
			"Delete Save?",
			$"Are you sure you want to delete slot {slot}: {description}? This can't be undone.",
			confirmText: "Delete",
			onConfirm: () =>
			{
				SaveManager.Delete(slot);
				Refresh();
			},
			destructive: true);
		return button;
	}

	private void LoadSlot(int slot)
	{
		try
		{
			GameSession.LoadGame(slot);
		}
		catch (Exception e)
		{
			GD.PushError($"Failed to load slot {slot}: {e}");
			ConfirmPopup.Show(this, "Couldn't Load Save",
				$"Slot {slot} couldn't be loaded. The file may be damaged or from an incompatible version.",
				cancelText: null);
			return;
		}

		ChangeScreen("MainHub");
	}
}
