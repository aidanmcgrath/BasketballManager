using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>A kind of injury, with how long it takes to recover and how common it is.</summary>
public class InjuryType
{
	public string Name { get; }
	public int MinWeeks { get; }
	public int MaxWeeks { get; }

	/// <summary>Relative likelihood compared to other injuries (higher = more common).</summary>
	public double Frequency { get; }

	public InjuryType(string name, int minWeeks, int maxWeeks, double frequency)
	{
		Name = name;
		MinWeeks = minWeeks;
		MaxWeeks = maxWeeks;
		Frequency = frequency;
	}

	/// <summary>e.g. "2-4 weeks".</summary>
	public string RecoveryRange => MinWeeks == MaxWeeks ? $"{MinWeeks} weeks" : $"{MinWeeks}-{MaxWeeks} weeks";
}

/// <summary>A specific injury suffered by a player.</summary>
public class Injury
{
	public Player Player { get; }
	public InjuryType Type { get; }

	/// <summary>Date of the game the injury happened in.</summary>
	public DateOnly StartDate { get; }

	/// <summary>First date the player is healthy enough to play again.</summary>
	public DateOnly ReturnDate { get; }

	public Injury(Player player, InjuryType type, DateOnly startDate, DateOnly returnDate)
	{
		Player = player;
		Type = type;
		StartDate = startDate;
		ReturnDate = returnDate;
	}

	public int DaysRemaining(DateOnly today) => Math.Max(0, ReturnDate.DayNumber - today.DayNumber);

	/// <summary>Short time-left label, e.g. "5 days" or "3 wks".</summary>
	public string TimeRemainingText(DateOnly today)
	{
		int days = DaysRemaining(today);
		if (days <= 7)
			return days == 1 ? "1 day" : $"{days} days";
		int weeks = (int)Math.Ceiling(days / 7.0);
		return $"{weeks} wks";
	}
}

/// <summary>Common basketball injuries and their typical recovery times.</summary>
public static class InjuryCatalog
{
	/// <summary>
	/// Frequencies are relative. Minor sprains, strains and bruises make up most injuries;
	/// fractures and tears are uncommon; ACL and Achilles injuries are rare and season-ending.
	/// </summary>
	public static readonly IReadOnlyList<InjuryType> All = new List<InjuryType>
	{
		// Minor (1-2 weeks)
		new("Sprained Ankle", 1, 2, 20),
		new("Knee Contusion", 1, 1, 8),
		new("Thigh Contusion", 1, 2, 6),
		new("Back Spasms", 1, 2, 7),
		new("Sprained Finger", 1, 2, 6),
		new("Broken Nose", 1, 1, 2),
		new("Concussion", 1, 2, 4),

		// Moderate (1-4 weeks)
		new("Groin Strain", 1, 3, 6),
		new("Hip Flexor Strain", 1, 3, 4),
		new("Sprained Wrist", 1, 3, 4),
		new("Hamstring Strain", 2, 4, 7),
		new("Calf Strain", 2, 4, 5),
		new("Patellar Tendinitis", 2, 4, 4),
		new("Sprained Shoulder", 2, 4, 3),

		// Serious (3-12 weeks)
		new("High Ankle Sprain", 3, 6, 6),
		new("Plantar Fasciitis", 3, 6, 2),
		new("Broken Hand", 4, 6, 2),
		new("MCL Sprain", 4, 8, 3),
		new("Torn Meniscus", 6, 10, 2),
		new("Foot Stress Fracture", 8, 12, 1),

		// Season-ending
		new("Torn ACL", 36, 52, 0.5),
		new("Ruptured Achilles", 40, 52, 0.3),
	};

	/// <summary>Injuries at least this long (max weeks) count as season-ending / serious when weighting by age.</summary>
	private const int SeasonEndingMaxWeeks = 36;
	private const int SeriousMaxWeeks = 6;

	/// <summary>
	/// How much more (or less) likely serious and season-ending injuries are at a given age, compared with
	/// the base frequencies. Young bodies rarely suffer the worst injuries; veterans' risk climbs.
	///
	///   Age       Serious   Season-ending
	///   &lt;= 26     0.6x      0.2x
	///   27-29     0.85x     0.6x
	///   30-32     1.0x      1.0x
	///   33+       1.3x      1.6x
	/// </summary>
	private static (double Serious, double SeasonEnding) SeverityWeights(int age) => age switch
	{
		<= 26 => (0.6, 0.2),
		<= 29 => (0.85, 0.6),
		<= 32 => (1.0, 1.0),
		_ => (1.3, 1.6),
	};

	/// <summary>How common an injury type is for a player of <paramref name="age"/>.</summary>
	private static double FrequencyAt(InjuryType type, int age)
	{
		var (serious, seasonEnding) = SeverityWeights(age);
		return type.MaxWeeks >= SeasonEndingMaxWeeks ? type.Frequency * seasonEnding
			: type.MaxWeeks >= SeriousMaxWeeks ? type.Frequency * serious
			: type.Frequency;
	}

	/// <summary>Picks an injury type for a player of <paramref name="age"/>, weighted by how common each one is at that age.</summary>
	public static InjuryType PickRandom(Random random, int age)
	{
		double roll = random.NextDouble() * All.Sum(i => FrequencyAt(i, age));
		foreach (var type in All)
		{
			roll -= FrequencyAt(type, age);
			if (roll < 0)
				return type;
		}
		return All[^1];
	}
}
