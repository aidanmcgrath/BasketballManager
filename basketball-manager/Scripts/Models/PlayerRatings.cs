using System;

/// <summary>Every skill rating a player has. Used to look up ratings generically (e.g. for overall weights).</summary>
public enum RatingType
{
	Speed,
	ThreePointShooting,
	MidrangeShooting,
	CloseShooting,
	Passing,
	Dunking,
	OffensiveAwareness,
	DefensiveAwareness,
	Strength,
	PerimeterDefense,
	InteriorDefense,
	FreeThrow,
	DrawFoul,
}

public static class RatingTypeExtensions
{
	/// <summary>Label shown in the UI, e.g. "3-Point Shooting".</summary>
	public static string DisplayName(this RatingType type) => type switch
	{
		RatingType.Speed => "Speed",
		RatingType.ThreePointShooting => "3-Point Shooting",
		RatingType.MidrangeShooting => "Midrange Shooting",
		RatingType.CloseShooting => "Close Shooting",
		RatingType.Passing => "Passing",
		RatingType.Dunking => "Dunking",
		RatingType.OffensiveAwareness => "Offensive Awareness",
		RatingType.DefensiveAwareness => "Defensive Awareness",
		RatingType.Strength => "Strength",
		RatingType.PerimeterDefense => "Perimeter Defense",
		RatingType.InteriorDefense => "Interior Defense",
		RatingType.FreeThrow => "Free Throw",
		RatingType.DrawFoul => "Draw Foul",
		_ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
	};
}

/// <summary>A player's skill ratings, each on a 0-99 scale.</summary>
public class PlayerRatings
{
	public const int MinRating = 0;
	public const int MaxRating = 99;
	public const int DefaultRating = 50;

	private readonly int[] _values = new int[Enum.GetValues<RatingType>().Length];

	public PlayerRatings()
	{
		Array.Fill(_values, DefaultRating);
	}

	public int Get(RatingType type) => _values[(int)type];

	public void Set(RatingType type, int value) => _values[(int)type] = Math.Clamp(value, MinRating, MaxRating);

	public int Speed { get => Get(RatingType.Speed); set => Set(RatingType.Speed, value); }
	public int ThreePointShooting { get => Get(RatingType.ThreePointShooting); set => Set(RatingType.ThreePointShooting, value); }
	public int MidrangeShooting { get => Get(RatingType.MidrangeShooting); set => Set(RatingType.MidrangeShooting, value); }
	public int CloseShooting { get => Get(RatingType.CloseShooting); set => Set(RatingType.CloseShooting, value); }
	public int Passing { get => Get(RatingType.Passing); set => Set(RatingType.Passing, value); }
	public int Dunking { get => Get(RatingType.Dunking); set => Set(RatingType.Dunking, value); }
	public int OffensiveAwareness { get => Get(RatingType.OffensiveAwareness); set => Set(RatingType.OffensiveAwareness, value); }
	public int DefensiveAwareness { get => Get(RatingType.DefensiveAwareness); set => Set(RatingType.DefensiveAwareness, value); }
	public int Strength { get => Get(RatingType.Strength); set => Set(RatingType.Strength, value); }
	public int PerimeterDefense { get => Get(RatingType.PerimeterDefense); set => Set(RatingType.PerimeterDefense, value); }
	public int InteriorDefense { get => Get(RatingType.InteriorDefense); set => Set(RatingType.InteriorDefense, value); }
	public int FreeThrow { get => Get(RatingType.FreeThrow); set => Set(RatingType.FreeThrow, value); }
	public int DrawFoul { get => Get(RatingType.DrawFoul); set => Set(RatingType.DrawFoul, value); }
}
