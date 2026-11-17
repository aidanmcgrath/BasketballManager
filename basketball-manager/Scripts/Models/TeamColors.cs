using Godot;

public class TeamColors
{
	public Color Primary { get; }
	public Color Secondary { get; }

	/// <summary>White or black, whichever contrasts better against <see cref="Primary"/>.</summary>
	public Color TextOnPrimary => GetReadableTextColor(Primary);

	public TeamColors(string primaryHex, string secondaryHex)
	{
		Primary = Color.FromHtml(primaryHex);
		Secondary = Color.FromHtml(secondaryHex);
	}

	/// <summary>Picks white or black text using the WCAG contrast-ratio formula.</summary>
	public static Color GetReadableTextColor(Color background)
	{
		var linear = background.SrgbToLinear();
		float luminance = 0.2126f * linear.R + 0.7152f * linear.G + 0.0722f * linear.B;

		float contrastWithWhite = 1.05f / (luminance + 0.05f);
		float contrastWithBlack = (luminance + 0.05f) / 0.05f;

		return contrastWithWhite >= contrastWithBlack ? Colors.White : Colors.Black;
	}
}
