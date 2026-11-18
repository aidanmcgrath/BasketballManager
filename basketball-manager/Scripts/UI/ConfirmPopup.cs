using System;
using Godot;

/// <summary>A small modal popup with a title, a message, and confirm/cancel buttons.</summary>
public static class ConfirmPopup
{
	private const int PopupWidth = 440;

	/// <summary>Opens the popup centered on screen. It removes itself when closed.</summary>
	/// <param name="cancelText">Text for the cancel button, or null for a single-button message.</param>
	/// <param name="onConfirm">Called after the confirm button is pressed (and the popup has closed).</param>
	/// <param name="destructive">Colors the confirm button red, for actions that can't be undone.</param>
	public static PopupPanel Show(
		Node parent,
		string title,
		string message,
		string confirmText = "OK",
		string? cancelText = "Cancel",
		Action? onConfirm = null,
		bool destructive = false)
	{
		var popup = new PopupPanel { Exclusive = true };
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 20, border: UiTheme.Border));

		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 14);
		popup.AddChild(content);

		content.AddChild(UiTheme.CreateLabel(title, 22, destructive ? UiTheme.Injury : UiTheme.Accent));

		var messageLabel = UiTheme.CreateLabel(message, 16);
		messageLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		content.AddChild(messageLabel);

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		buttons.AddThemeConstantOverride("separation", 10);
		content.AddChild(buttons);

		if (cancelText is not null)
		{
			var cancel = new Button { Text = cancelText, CustomMinimumSize = new Vector2(120, 40) };
			cancel.Pressed += popup.Hide;
			buttons.AddChild(cancel);
		}

		var confirm = new Button { Text = confirmText, CustomMinimumSize = new Vector2(120, 40) };
		if (destructive)
		{
			confirm.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.Injury, cornerRadius: 4));
			confirm.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.Injury.Lightened(0.1f), cornerRadius: 4));
			confirm.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.Injury.Darkened(0.15f), cornerRadius: 4));
			confirm.AddThemeColorOverride("font_color", Colors.White);
			confirm.AddThemeColorOverride("font_hover_color", Colors.White);
		}
		confirm.Pressed += () =>
		{
			popup.Hide();
			onConfirm?.Invoke();
		};
		buttons.AddChild(confirm);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		popup.PopupCentered();
		return popup;
	}
}
