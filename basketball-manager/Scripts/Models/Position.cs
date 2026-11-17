using System;

public enum Position
{
	PointGuard,
	ShootingGuard,
	SmallForward,
	PowerForward,
	Center,
}

public static class PositionExtensions
{
	/// <summary>Short label, e.g. "PG".</summary>
	public static string Abbreviation(this Position position) => position switch
	{
		Position.PointGuard => "PG",
		Position.ShootingGuard => "SG",
		Position.SmallForward => "SF",
		Position.PowerForward => "PF",
		Position.Center => "C",
		_ => throw new ArgumentOutOfRangeException(nameof(position), position, null),
	};

	/// <summary>Full label, e.g. "Point Guard".</summary>
	public static string DisplayName(this Position position) => position switch
	{
		Position.PointGuard => "Point Guard",
		Position.ShootingGuard => "Shooting Guard",
		Position.SmallForward => "Small Forward",
		Position.PowerForward => "Power Forward",
		Position.Center => "Center",
		_ => throw new ArgumentOutOfRangeException(nameof(position), position, null),
	};
}
