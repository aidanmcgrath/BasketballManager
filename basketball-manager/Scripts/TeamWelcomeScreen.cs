using System.Collections.Generic;
using Godot;

/// <summary>
/// Shown after picking a team: a short multi-part conversation with the assistant coach.
/// Each part has its own coach image and line of dialogue (typed out), and Continue advances.
/// After the last part, the user goes to the main hub.
/// </summary>
public partial class TeamWelcomeScreen : BaseScreen
{
	public const string AssistantCoachName = "Assistant Coach Johnson";

	private const string AssetsPath = "res://Scripts/Assets/";

	/// <summary>How fast each line types out.</summary>
	private const float CharactersPerSecond = 55f;

	/// <summary>One part of the conversation: which coach image to show and what he says.</summary>
	private record DialoguePart(string ImageFile, string Text);

	private readonly List<(Texture2D Image, string Text)> _parts = new();
	private int _currentPart;

	private TextureRect _coachImage = null!;
	private Label _message = null!;
	private Label _progress = null!;
	private Button _continueButton = null!;
	private Tween? _typingTween;

	public override void _Ready()
	{
		// Normally a team has just been picked. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		var team = GameSession.SelectedTeam ??= league.Teams[0];

		var header = GetNode<PanelContainer>("%HeaderBar");
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 10));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"Welcome to the {team.FullName}";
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

		foreach (var part in BuildConversation(team, GameSession.Coach))
			_parts.Add((GD.Load<Texture2D>(AssetsPath + part.ImageFile), part.Text));

		ShowPart(0);
	}

	/// <param name="coach">The user; addressed as "Coach Lastname" (just "Coach" if no name was entered).</param>
	private static List<DialoguePart> BuildConversation(Team team, Coach? coach) => new()
	{
		new("AssistantCoachWelcome.png",
			$"Welcome to {team.City}, {coach?.AddressedAs ?? "Coach"}! I'm Coach Johnson, I'll be your Assistant Coach for this season. " +
			"Great to finally meet you, the team and I have heard a lot about you..."),
		new("AssistantCoachConfused.png",
			"Come to think of it... how did you even get this job? You've never coached professional basketball at all, " +
			"you look too short to have played yourself..."),
		new("AssistantCoachShrug.png",
			"Eh, who cares. The paperwork has already been done, I'm still getting paid, plus you have a talented roster " +
			"full of legitimate NBA talent, so how bad could you be?"),
		new("AssistantCoachConfident.png",
			"The team is very confident in their ability to win this season, and so am I. " +
			"I'm confident that you'll help lead the team to the championship in no time!"),
	};

	private bool IsLastPart => _currentPart == _parts.Count - 1;

	/// <summary>Swaps in the part's coach image and starts typing its line.</summary>
	private void ShowPart(int index)
	{
		_currentPart = index;
		var (image, text) = _parts[index];

		_coachImage.Texture = image;
		_message.Text = text;
		_progress.Text = $"{index + 1} / {_parts.Count}";
		_continueButton.Text = IsLastPart ? "Let's Go!" : "Continue";

		_typingTween?.Kill();
		_message.VisibleRatio = 0f;
		_typingTween = CreateTween();
		_typingTween.TweenProperty(_message, "visible_ratio", 1.0f, text.Length / CharactersPerSecond);
	}

	private bool IsTyping => _typingTween is not null && _typingTween.IsRunning();

	/// <summary>While typing, shows the whole line; otherwise moves to the next part (or the hub after the last).</summary>
	private void OnContinuePressed()
	{
		if (IsTyping)
		{
			_typingTween!.Kill();
			_message.VisibleRatio = 1f;
			return;
		}

		if (IsLastPart)
			ChangeScreen("MainHub");
		else
			ShowPart(_currentPart + 1);
	}
}
