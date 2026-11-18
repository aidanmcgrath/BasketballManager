using System.Text.RegularExpressions;
using Godot;

/// <summary>First step of a new game: the user enters their name as the new head coach.</summary>
public partial class CoachCreationScreen : BaseScreen
{
	/// <summary>Letters, plus spaces, apostrophes, hyphens and periods inside a name (e.g. "O'Brien-Smith", "J.R.").</summary>
	private static readonly Regex ValidName = new(@"^\p{L}[\p{L} '\-.]*$");

	private LineEdit _firstName = null!;
	private LineEdit _lastName = null!;
	private Label _preview = null!;
	private Button _continueButton = null!;

	public override void _Ready()
	{
		// Normally the new game was started from the start screen. This fallback lets the scene run on its own with F6.
		if (GameSession.League is null)
			GameSession.StartNewGame();

		GetNode<PanelContainer>("%Card").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 10, paddingHorizontal: 32, paddingVertical: 28, border: UiTheme.Border));

		_firstName = GetNode<LineEdit>("%FirstNameInput");
		_lastName = GetNode<LineEdit>("%LastNameInput");
		_preview = GetNode<Label>("%PreviewLabel");
		_continueButton = GetNode<Button>("%ContinueButton");

		foreach (var input in new[] { _firstName, _lastName })
		{
			input.MaxLength = Coach.MaxNameLength;
			// A subtle accent outline while typing instead of the default white focus border.
			input.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 4, paddingHorizontal: 10, border: UiTheme.Border));
			var focus = UiTheme.CreateBox(new Color(0, 0, 0, 0), cornerRadius: 4);
			focus.DrawCenter = false;
			focus.BorderColor = UiTheme.Accent;
			focus.SetBorderWidthAll(2);
			input.AddThemeStyleboxOverride("focus", focus);
			input.TextChanged += _ => Validate();
		}

		// Enter in the first name moves to the last name; Enter in the last name continues.
		_firstName.TextSubmitted += _ => _lastName.GrabFocus();
		_lastName.TextSubmitted += _ => OnContinuePressed();

		// Restore the name if the user came back here from team selection.
		if (GameSession.Coach is { } existing)
		{
			_firstName.Text = existing.FirstName;
			_lastName.Text = existing.LastName;
		}

		_continueButton.Pressed += OnContinuePressed;
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("WelcomeScreen");

		Validate();
		// Put the cursor in the first box so the user can start typing right away
		// (deferred so it happens once the screen is fully in the tree).
		Callable.From(() => _firstName.GrabFocus()).CallDeferred();
	}

	private static string Clean(string text) => Regex.Replace(text.Trim(), @"\s+", " ");

	/// <summary>Enables Continue only for a valid first and last name, and explains any invalid characters.</summary>
	private void Validate()
	{
		string first = Clean(_firstName.Text);
		string last = Clean(_lastName.Text);

		string? problem = null;
		if (first.Length > 0 && !ValidName.IsMatch(first))
			problem = "First name can only contain letters, spaces, apostrophes, hyphens and periods.";
		else if (last.Length > 0 && !ValidName.IsMatch(last))
			problem = "Last name can only contain letters, spaces, apostrophes, hyphens and periods.";

		bool valid = problem is null && first.Length > 0 && last.Length > 0;
		_continueButton.Disabled = !valid;

		// Only used to explain invalid characters; blank otherwise (a space keeps its height so the layout doesn't jump).
		_preview.Text = problem ?? " ";
		_preview.AddThemeColorOverride("font_color", UiTheme.Injury);
	}

	private void OnContinuePressed()
	{
		Validate();
		if (_continueButton.Disabled)
			return;

		GameSession.Coach = new Coach(Clean(_firstName.Text), Clean(_lastName.Text));
		ChangeScreen("TeamSelectionScreen");
	}
}
