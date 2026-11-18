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

	/// <summary>Picks an injury type, weighted by how common each one is.</summary>
	public static InjuryType PickRandom(Random random)
	{
		double roll = random.NextDouble() * All.Sum(i => i.Frequency);
		foreach (var type in All)
		{
			roll -= type.Frequency;
			if (roll < 0)
				return type;
		}
		return All[^1];
	}
}
