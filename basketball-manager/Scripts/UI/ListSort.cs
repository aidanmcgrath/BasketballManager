using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Sorting for player lists: which column is sorted and in which direction, clickable column headings
/// (the sorted one in the accent color with ▲/▼), and the ordering itself.
///
/// Clicking the sorted column flips its direction; clicking another sorts by it, starting the natural way
/// (Name, Pos, Age and the like ascending; ratings and stats highest first). Ties go to the higher overall.
/// </summary>
public sealed class ListSort
{
	/// <summary>Columns whose first click sorts ascending. Everything else starts highest first.</summary>
	private static readonly HashSet<string> AscendingFirst = new() { "Player", "Name", "Prospect", "Pos", "Age", "Team", "Proj", "Contract", "Asking" };

	public string Column { get; private set; }
	public bool Descending { get; private set; }

	public ListSort(string column, bool? descending = null)
	{
		Column = column;
		Descending = descending ?? !AscendingFirst.Contains(column);
	}

	public void Click(string column)
	{
		if (column == Column)
		{
			Descending = !Descending;
			return;
		}
		Column = column;
		Descending = !AscendingFirst.Contains(column);
	}

	/// <summary>
	/// Orders <paramref name="items"/> by the sorted column's key (null keys go last), then by
	/// <paramref name="tiebreak"/> (usually overall), highest first.
	/// </summary>
	public IEnumerable<T> Apply<T>(IEnumerable<T> items, Func<T, string, IComparable?> key, Func<T, double> tiebreak)
	{
		var keyed = items.Select(item => (Item: item, Key: key(item, Column))).ToList();
		var ordered = keyed.OrderBy(x => x.Key is null);
		ordered = Descending ? ordered.ThenByDescending(x => x.Key) : ordered.ThenBy(x => x.Key);
		return ordered.ThenByDescending(x => tiebreak(x.Item)).Select(x => x.Item);
	}

	/// <summary>A clickable heading for <paramref name="column"/>; <paramref name="onChanged"/> runs (deferred) after the sort changes.</summary>
	public Button Header(string column, int fontSize, Action onChanged, HorizontalAlignment alignment = HorizontalAlignment.Center, string? text = null)
	{
		bool sorted = column == Column;
		string label = text ?? column;
		var button = new Button
		{
			Text = sorted ? $"{label} {(Descending ? "▼" : "▲")}" : label,
			Flat = true,
			Alignment = alignment,
			MouseDefaultCursorShape = Control.CursorShape.PointingHand,
			ClipText = false,
		};
		button.AddThemeFontSizeOverride("font_size", fontSize);
		var color = sorted ? UiTheme.Accent : UiTheme.MutedText;
		button.AddThemeColorOverride("font_color", color);
		button.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
		button.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
		button.AddThemeColorOverride("font_focus_color", color);
		// No padding, so headings line up with the cells below.
		foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
			button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
		button.Pressed += () =>
		{
			Click(column);
			// Deferred: rebuilding the list usually removes this button.
			Callable.From(onChanged).CallDeferred();
		};
		return button;
	}
}
