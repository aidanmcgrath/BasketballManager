using System;
using System.Globalization;

public class Player
{
	public const int MaxMinutesPerGame = 48;

	private decimal _salary;
	private int _assignedMinutes;

	public string FirstName { get; set; }
	public string LastName { get; set; }
	public Position Position { get; set; }

	/// <summary>Height in inches, e.g. 78 = 6'6".</summary>
	public int HeightInches { get; set; }

	/// <summary>Weight in pounds.</summary>
	public int WeightPounds { get; set; }

	/// <summary>Age in years.</summary>
	public int Age { get; set; }

	/// <summary>Number of completed seasons in the league. 0 = rookie.</summary>
	public int YearsOfExperience { get; set; }

	public bool IsRookie => YearsOfExperience == 0;

	/// <summary>Experience formatted for display: "R" for rookies, otherwise the number of years.</summary>
	public string ExperienceDisplay => IsRookie ? "R" : YearsOfExperience.ToString(CultureInfo.InvariantCulture);

	/// <summary>Annual salary in millions of dollars, kept to one decimal place (e.g. 12.5 = $12.5M).</summary>
	public decimal Salary
	{
		get => _salary;
		set => _salary = Math.Round(value, 1, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// Seasons left on the player's current contract, including this one. When it runs out
	/// the player will need to re-sign or will become a free agent.
	/// </summary>
	public int ContractYearsRemaining { get; set; }

	/// <summary>Contract length formatted for display, e.g. "1 yr" or "3 yrs".</summary>
	public string ContractDisplay => ContractYearsRemaining switch
	{
		<= 0 => "Expiring",
		1 => "1 yr",
		_ => $"{ContractYearsRemaining} yrs",
	};

	public PlayerRatings Ratings { get; } = new();

	/// <summary>Career totals from completed seasons (not including the current one). See <see cref="CareerStats.Through"/>.</summary>
	public CareerStats CareerHistory { get; set; } = new();

	/// <summary>
	/// Minutes per game the coach wants this player to play (0-48), set on the Game Strategy screen.
	/// Stays the same from game to game until the coach changes it.
	/// </summary>
	public int AssignedMinutes
	{
		get => _assignedMinutes;
		set => _assignedMinutes = Math.Clamp(value, 0, MaxMinutesPerGame);
	}

	/// <summary>How happy the player is, 0-100 (60 is neutral). Affects how well he plays; see <see cref="global::Morale"/>.</summary>
	public double Morale { get; set; } = global::Morale.Neutral;

	/// <summary>The player's current or most recent injury. Use <see cref="IsInjuredOn"/> to check if it still applies.</summary>
	public Injury? Injury { get; set; }

	/// <summary>True if the player is hurt and can't play on <paramref name="date"/>.</summary>
	public bool IsInjuredOn(DateOnly date) =>
		Injury is not null && date > Injury.StartDate && date < Injury.ReturnDate;

	public string FullName => $"{FirstName} {LastName}";

	/// <summary>First initial and last name, e.g. "J. Smith".</summary>
	public string ShortName => string.IsNullOrEmpty(FirstName) ? LastName : $"{FirstName[0]}. {LastName}";

	/// <summary>Height formatted as feet and inches, e.g. 6'6".</summary>
	public string HeightDisplay => $"{HeightInches / 12}'{HeightInches % 12}\"";

	/// <summary>Salary formatted for display, e.g. $12.5M.</summary>
	public string SalaryDisplay => $"${Salary.ToString("0.0", CultureInfo.InvariantCulture)}M";

	/// <summary>Overall rating (0-99) at the player's listed position.</summary>
	public int Overall => OverallCalculator.Calculate(this);

	/// <summary>What the player's overall would be if they played a different position.</summary>
	public int OverallAt(Position position) => OverallCalculator.Calculate(Ratings, HeightInches, position);

	public Player(string firstName, string lastName, Position position, int heightInches, int weightPounds)
	{
		FirstName = firstName;
		LastName = lastName;
		Position = position;
		HeightInches = heightInches;
		WeightPounds = weightPounds;
	}
}
