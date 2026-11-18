using System.Collections.Generic;
using Godot;

/// <summary>
/// A multi-part conversation with Assistant Coach Johnson: a header in the team's colors, his picture,
/// and a speech bubble where each line types out. Continue shows the whole line (if still typing) or
/// moves to the next part; after the last part, <see cref="OnFinished"/> runs.
/// Subclasses supply the title and the lines. The scene needs the nodes used in <see cref="_Ready"/>.
/// </summary>
public abstract partial class CoachConversationScreen : BaseScreen
{
	public const string AssistantCoachName = "Assistant Coach Johnson";

	protected const string AssetsPath = "res://Scripts/Assets/";

	/// <summary>How fast each line types out.</summary>
	private const float CharactersPerSecond = 55f;

	/// <summary>One part of the conversation: which coach image to show and what he says.</summary>
	protected record DialoguePart(string ImageFile, string Text);

	private readonly List<(Texture2D Image, string Text)> _parts = new();
	private int _currentPart;

	private TextureRect _coachImage = null!;
	private Label _message = null!;
	private Label _progress = null!;
	private Button _continueButton = null!;
	private Tween? _typingTween;

	/// <summary>Header text, e.g. "Welcome to the Boston Celtics".</summary>
	protected abstract string Title(Team team);

	/// <summary>The lines, in order. "Coach" is how to address the user.</summary>
	protected abstract List<DialoguePart> BuildConversation(Team team, string coach);

	/// <summary>Runs after the last part (usually changes screen).</summary>
	protected abstract void OnFinished();

	/// <summary>Button text on the last part.</summary>
	protected virtual string FinalButtonText => "Let's Go!";

	public override void _Ready()
	{
		// Normally a game is in progress. The fallbacks let these scenes be run on their own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		var team = GameSession.SelectedTeam ??= league.Teams[0];

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 10));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = Title(team);
		title.AddThemeColorOverride("font_color", team.Colors.TextOnPrimary);

		// Speech bubble: a raised panel with an accent edge on the side facing the coach.
		var bubbleStyle = UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 14,
			paddingHorizontal: 28, paddingVertical: 24, border: UiTheme.Border);
		bubbleStyle.BorderWidthLeft = 4;
		bubbleStyle.BorderColor = UiTheme.Accent;
		GetNode<PanelContainer>("%SpeechBubble").AddThemeStyleboxOverride("panel", bubbleStyle);

		GetNode<Label>("%NameTag").Text = AssistantCoachName;

		_coachImage = GetNode<TextureRect>("%CoachImage");
		_message = GetNode<Label>("%MessageLabel");
		_progress = GetNode<Label>("%ProgressLabel");
		_continueButton = GetNode<Button>("%ContinueButton");
		_continueButton.Pressed += OnContinuePressed;

		foreach (var part in BuildConversation(team, GameSession.Coach?.AddressedAs ?? "Coach"))
			_parts.Add((GD.Load<Texture2D>(AssetsPath + part.ImageFile), part.Text));

		ShowPart(0);
	}

	private bool IsLastPart => _currentPart == _parts.Count - 1;

	/// <summary>Swaps in the part's coach image and starts typing its line.</summary>
	private void ShowPart(int index)
	{
		_currentPart = index;
		var (image, text) = _parts[index];

		_coachImage.Texture = image;
		_message.Text = text;
		_progress.Text = $"{index + 1} / {_parts.Count}";
		_continueButton.Text = IsLastPart ? FinalButtonText : "Continue";

		_typingTween?.Kill();
		_message.VisibleRatio = 0f;
		_typingTween = CreateTween();
		_typingTween.TweenProperty(_message, "visible_ratio", 1.0f, text.Length / CharactersPerSecond);
	}

	private bool IsTyping => _typingTween is not null && _typingTween.IsRunning();

	/// <summary>While typing, shows the whole line; otherwise moves to the next part (or finishes after the last).</summary>
	private void OnContinuePressed()
	{
		if (IsTyping)
		{
			_typingTween!.Kill();
			_message.VisibleRatio = 1f;
			return;
		}

		if (IsLastPart)
			OnFinished();
		else
			ShowPart(_currentPart + 1);
	}
}
