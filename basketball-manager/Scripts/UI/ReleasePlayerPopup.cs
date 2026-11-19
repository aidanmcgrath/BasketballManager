using System;
using System.Linq;
using Godot;

/// <summary>
/// "Make room" popup: the user's roster (best first), each with a Release button, for when signing someone
/// would go over the roster limit. Names open the player's full ratings card.
/// </summary>
public static class ReleasePlayerPopup
{
	private const int PopupWidth = 640;
	private const int ListHeight = 400;

	/// <param name="incoming">The player being signed (named in the title).</param>
	/// <param name="onRelease">Called with the player the user chose to release (after the popup closes).</param>
	public static PopupPanel Show(Node parent, Team team, Player incoming, Action<Player> onRelease)
	{
		var popup = new PopupPanel { Exclusive = true };
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 20, border: UiTheme.Border));

		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 10);
		popup.AddChild(content);

		content.AddChild(UiTheme.CreateLabel($"Make room for {incoming.FullName}", 22, UiTheme.Accent));
		content.AddChild(UiTheme.CreateWrappedLabel(
			$"Your roster is full ({FreeAgencyManager.MaxRosterSize} players). Choose a player to release; he'll become a free agent.",
			PopupWidth, 15, UiTheme.MutedText));

		// Column headings.
		content.AddChild(Row(UiTheme.CreateLabel("Player", 14, UiTheme.MutedText),
			new[] { "Pos", "Age", "OVR", "Salary", "Contract" }.Select(h => (Control)UiTheme.CreateLabel(h, 14, UiTheme.MutedText)).ToArray(),
			new Control()));

		var scroll = new ScrollContainer
		{
			CustomMinimumSize = new Vector2(PopupWidth, ListHeight),
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		content.AddChild(scroll);
		var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		list.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(list);

		int index = 0;
		foreach (var player in team.Roster.OrderByDescending(p => p.Overall))
		{
			var release = new Button { Text = "Release", CustomMinimumSize = new Vector2(90, 30) };
			release.AddThemeFontSizeOverride("font_size", 14);
			release.Pressed += () =>
			{
				popup.Hide();
				onRelease(player);
			};

			// The ratings card opens on top of this popup (as its child), so this one stays open underneath.
			var name = NegotiationUi.PlayerLink(popup, player, team, 15);

			var row = new PanelContainer();
			row.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(index++ % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd,
				cornerRadius: 4, paddingHorizontal: 8, paddingVertical: 2));
			row.AddChild(Row(name, new Control[]
			{
				UiTheme.CreateLabel(player.Position.Abbreviation(), 15),
				UiTheme.CreateLabel(player.Age.ToString(), 15),
				UiTheme.CreateLabel(player.Overall.ToString(), 15, UiTheme.RatingColor(player.Overall)),
				UiTheme.CreateLabel(player.SalaryDisplay, 15),
				UiTheme.CreateLabel(player.ContractDisplay, 15),
			}, release));
			list.AddChild(row);
		}

		var cancel = new Button { Text = "Cancel", CustomMinimumSize = new Vector2(120, 40), SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
		cancel.Pressed += popup.Hide;
		content.AddChild(cancel);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		UiTheme.ShowFitted(popup);
		return popup;
	}

	private static readonly int[] ColumnWidths = { 44, 44, 44, 76, 76 };

	private static HBoxContainer Row(Control name, Control[] cells, Control action)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);
		var nameHolder = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		nameHolder.AddChild(name);
		row.AddChild(nameHolder);
		for (int i = 0; i < cells.Length; i++)
		{
			cells[i].CustomMinimumSize = new Vector2(ColumnWidths[i], 0);
			if (cells[i] is Label label)
				label.HorizontalAlignment = HorizontalAlignment.Center;
			row.AddChild(cells[i]);
		}
		action.CustomMinimumSize = new Vector2(Math.Max(action.CustomMinimumSize.X, 90), action.CustomMinimumSize.Y);
		row.AddChild(action);
		return row;
	}
}
