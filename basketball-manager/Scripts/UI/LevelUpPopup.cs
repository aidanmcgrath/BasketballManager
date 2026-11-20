using System;
using Godot;

/// <summary>
/// Shown whenever the coach levels up: the new level and the perk points available, with a button
/// straight to the Coaching Perks screen and a Close button.
/// </summary>
public static class LevelUpPopup
{
	/// <param name="onViewPerks">Opens the perks screen (each caller knows how to leave its own screen).</param>
	public static PopupPanel Show(Node parent, Coach coach, Action onViewPerks)
	{
		int points = coach.UnspentPoints;
		string available = points == 1
			? "You have a perk point available."
			: $"You have {points} perk points available.";
		return ConfirmPopup.Show(parent,
			"Level Up!",
			$"You've reached level {coach.Level}! {available}",
			confirmText: "View Perks",
			cancelText: "Close",
			onConfirm: onViewPerks);
	}
}
