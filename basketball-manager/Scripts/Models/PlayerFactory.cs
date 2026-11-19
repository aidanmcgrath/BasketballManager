using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Creates randomly generated players.</summary>
public static class PlayerFactory
{
	public const int MinOverall = 60;
	public const int MaxOverall = 99;

	// Overalls follow a bell curve centered in the high 70s. Rolls outside
	// [MinOverall, MaxOverall] are re-rolled rather than clamped, so the edges stay rare.
	// With these numbers: ~70% of players land between 72 and 83, ~1 in 30 reach 88+,
	// and 95+ is roughly 1 in 1,500. A 99 is extremely rare (well under 1 in 10,000).
	private const double OverallMean = 77.0;
	private const double OverallStdDev = 5.5;

	// How strongly a position's important ratings are boosted (and unimportant ones lowered),
	// in rating points per unit of overall-formula weight above/below the position's average weight.
	private const double PositionEmphasis = 7.0;

	// Random variation applied to each individual rating so no two players look the same.
	private const double RatingNoiseStdDev = 7.0;

	private const double HeightStdDevInches = 1.5;
	private const int MaxHeightDeviationInches = 5;

	private const int MinWeightPounds = 160;
	private const int MaxWeightPounds = 300;

	private const int MaxRatingAdjustPasses = 25;

	public const int MinAge = 18;
	public const int MaxAge = 42;

	// Ages follow a bell curve centered in the mid-20s; rolls outside [MinAge, MaxAge] are re-rolled.
	// Roughly: ~70% of players are 23-30, 35+ is about 1 in 40, and 40+ is very rare (~1 in 2,000).
	private const double AgeMean = 26.5;
	private const double AgeStdDev = 4.0;

	/// <summary>
	/// Relative likelihood of entering the league at each age. Most players arrive at 19-22.
	/// Experience = current age - entry age, so it always lines up with the player's age.
	/// </summary>
	private static readonly (int Age, double Weight)[] EntryAgeWeights =
	{
		(18, 2),
		(19, 25),
		(20, 22),
		(21, 20),
		(22, 20),
		(23, 7),
		(24, 3),
		(25, 1),
	};

	/// <summary>Relative likelihood of each number of years remaining on a contract. Shorter deals are more common.</summary>
	private static readonly (int Years, double Weight)[] ContractYearsWeights =
	{
		(1, 30),
		(2, 27),
		(3, 22),
		(4, 13),
		(5, 8),
	};

	/// <summary>Players this age or older only get short deals.</summary>
	private const int VeteranContractAge = 34;
	private const int MaxVeteranContractYears = 2;

	// Salary (millions) climbs steeply with overall: a 60 earns about the minimum, a 99 about the max.
	// Curve: Min + (Max - Min) * ((overall - 60) / 39) ^ exponent, then a small random +/- variation.
	// Roughly: 70 ≈ $3M, 77 ≈ $8M, 80 ≈ $11M, 85 ≈ $19M, 90 ≈ $29M, 95 ≈ $42M.
	private const double MinSalaryMillions = 1.1;
	private const double MaxSalaryMillions = 55.0;
	private const double SalaryCurveExponent = 2.5;
	private const double SalaryVariation = 0.10;

	private static readonly string[] FirstNames =
	{
		"James", "John", "Michael", "David", "Chris", "Daniel", "Marcus",
		"Tyler", "Jordan", "Justin", "Brandon", "Kevin", "Aaron", "Derek",
		"Trevor", "Kyle", "Ryan", "Jake", "Malik", "Darius", "Kendall",
		"Javon", "Terrell", "DeShawn", "Lamar", "Cam", "Trey", "Zach",
		"Andre", "Antonio", "Barry", "Ben", "Blake", "Brady", "Brett",
		"Brian", "Calvin", "Carlos", "Chad", "Charles", "Cole", "Colin",
		"Connor", "Corey", "Curtis", "Damian", "Dante", "Darrell", "Darryl", "Deangelo",
		"Deion", "Deon", "Desmond", "Devon", "Dewayne", "Dominic", "Donovan",
		"Drew", "Dwayne", "Dylan", "Earl", "Eddie", "Eli", "Eric",
		"Evan", "Frank", "Fred", "Garrett", "Geno", "George", "Gerald",
		"Grant", "Greg", "Hank", "Henry", "Hunter", "Isaiah", "Ivan",
		"Jack", "Jackson", "Jalen", "Jamaal", "Jamal", "Jameis", "Jared",
		"Jarvis", "Jason", "Jaylen", "Jaylin", "Jeff", "Jeremy", "Jerome", "Jesse",
		"Jimmy", "Joe", "Joey", "Jonathan", "Josh", "Julian", "Julius",
		"Kareem", "Keith", "Kelly", "Ken", "Kenny", "Kirk", "Lance",
		"Larry", "Lavar", "Leonard", "Logan", "Lorenzo", "Luca", "Luke",
		"Malcolm", "Mark", "Marlon", "Marquez", "Matt", "Maurice", "Max",
		"Miles", "Mitchell", "Mohamed", "Nathan", "Nick", "Nigel", "Noah",
		"Odell", "Omar", "Orlando", "Patrick", "Paul", "Pete", "Philip",
		"Preston", "Quentin", "Quincy", "Quinn", "Rashad", "Rasheed", "Ray",
		"Reggie", "Rex", "Ricky", "Riley", "Rob", "Robert", "Rodney",
		"Roger", "Ron", "Ronnie", "Russel", "Sam", "Samuel", "Scott",
		"Sean", "Seth", "Shaun", "Shawn", "Spencer", "Stephen", "Steve",
		"Stevie", "T'Vondre", "T.J.", "Tajae", "Takk", "Tarik", "Tavon", "Taylor",
		"Ted", "Tevin", "Tim", "Todd", "Tom", "Tommy", "Tony",
		"Travis", "Troy", "Tucker", "Tyree", "Tyrell", "Tyrod", "Tyrone",
		"Victor", "Vincent", "Von", "Wade", "Warren", "Wayne", "Will",
		"Willie", "Wyatt", "Xavier", "Zeke",
	};

	private static readonly string[] LastNames =
	{
		"Smith", "Johnson", "Williams", "Brown", "Jones", "Davis", "Miller",
		"Wilson", "Moore", "Taylor", "Anderson", "Thomas", "Jackson", "White",
		"Harris", "Martin", "Thompson", "Robinson", "Clark", "Lewis", "Walker",
		"Young", "Allen", "King", "Wright", "Scott", "Green", "Baker",
		"Adams", "Nelson", "Carter", "Mitchell", "Roberts", "Turner", "Phillips",
		"Alexander", "Bailey", "Barnes", "Bell", "Bennett", "Brooks", "Bryant",
		"Butler", "Campbell", "Collins", "Cook", "Cooper", "Cox", "Cruz",
		"Cunningham", "Dixon", "Edwards", "Elliott", "Ellis", "Evans", "Ferguson",
		"Fisher", "Fleming", "Fletcher", "Ford", "Foster", "Franklin", "Freeman",
		"Gibson", "Gonzalez", "Gordon", "Graham", "Grant", "Gray", "Griffin",
		"Hall", "Hamilton", "Harper", "Henderson", "Henry", "Hill", "Holmes",
		"Howard", "Hudson", "Hughes", "Hunter", "James", "Jenkins", "Jordan",
		"Kennedy", "Lee", "Long", "Lopez", "Marshall", "Mason", "Matthews",
		"McDonald", "McKinney", "Mendez", "Montgomery", "Morgan", "Morris", "Murphy",
		"Murray", "Myers", "Newton", "Nguyen", "Nichols", "Owens", "Parker",
		"Patterson", "Perez", "Perry", "Peters", "Peterson", "Porter", "Powell",
		"Price", "Quinn", "Ramirez", "Reed", "Reid", "Reynolds", "Rice",
		"Richardson", "Rivera", "Rogers", "Ross", "Russell", "Sanders", "Shaw",
		"Simmons", "Simpson", "Singleton", "Sims", "Stafford", "Stanley", "Stevens",
		"Stewart", "Stone", "Sullivan", "Sutton", "Tate", "Terry", "Thomas",
		"Thornton", "Todd", "Torres", "Townsend", "Tucker", "Tyler", "Underwood",
		"Valdez", "Valentine", "Vance", "Vaughn", "Wade", "Wagner", "Wallace",
		"Ward", "Warren", "Washington", "Watkins", "Watson", "Watts", "Webb",
		"Webster", "Wells", "West", "Wheeler", "Whitfield", "Wiggins", "Wiley",
		"Wilkins", "Willis", "Woods", "Woodson", "Worthington", "Yates", "Ziegler",
	};

	/// <summary>
	/// Generates a random player with an overall between <see cref="MinOverall"/> and <see cref="MaxOverall"/>,
	/// most often in the mid-70s to low-80s.
	/// </summary>
	/// <param name="position">Position to generate; random if not given.</param>
	/// <param name="random">Random source; pass a seeded one for reproducible results.</param>
	public static Player GeneratePlayer(Position? position = null, Random? random = null)
	{
		random ??= Random.Shared;

		var playerPosition = position ?? (Position)random.Next(Enum.GetValues<Position>().Length);
		int targetOverall = RollOverall(random);

		var player = new Player(
			Pick(FirstNames, random),
			Pick(LastNames, random),
			playerPosition,
			RollHeight(playerPosition, random),
			weightPounds: 0);

		RollRatings(player, targetOverall, random);
		player.WeightPounds = RollWeight(player, random);
		player.Salary = RollSalary(player.Overall, random);

		player.Age = RollAge(random);
		player.YearsOfExperience = player.Age - RollEntryAge(player.Age, random);
		player.ContractYearsRemaining = RollContractYears(player.Age, random);

		return player;
	}

	/// <summary>
	/// Generates a draft prospect: a player with no NBA experience, no contract yet, and the given overall and age.
	/// </summary>
	public static Player GenerateProspect(Position position, int targetOverall, int age, Random random)
	{
		var player = new Player(
			Pick(FirstNames, random),
			Pick(LastNames, random),
			position,
			RollHeight(position, random),
			weightPounds: 0);

		RollRatings(player, targetOverall, random);
		player.WeightPounds = RollWeight(player, random);
		player.Age = age;
		player.YearsOfExperience = 0;
		player.ContractYearsRemaining = 0;
		player.Salary = (decimal)MinSalaryMillions;
		return player;
	}

	/// <summary>
	/// Generates a full roster with an even spread of positions
	/// (with 15 players: three at each of PG, SG, SF, PF and C).
	/// </summary>
	public static List<Player> GenerateRoster(int size, Random? random = null)
	{
		random ??= Random.Shared;
		var positions = Enum.GetValues<Position>();

		var roster = new List<Player>(size);
		for (int i = 0; i < size; i++)
			roster.Add(GeneratePlayer(positions[i % positions.Length], random));
		return roster;
	}

	/// <summary>Salary in millions for a given overall, before random variation.</summary>
	public static double BaseSalaryForOverall(int overall)
	{
		double t = Math.Clamp((overall - MinOverall) / (double)(MaxOverall - MinOverall), 0, 1);
		return MinSalaryMillions + (MaxSalaryMillions - MinSalaryMillions) * Math.Pow(t, SalaryCurveExponent);
	}

	private static decimal RollSalary(int overall, Random random)
	{
		double variation = 1 + (random.NextDouble() * 2 - 1) * SalaryVariation;
		double salary = Math.Clamp(BaseSalaryForOverall(overall) * variation, MinSalaryMillions, MaxSalaryMillions);
		return (decimal)salary;
	}

	private static int RollOverall(Random random)
	{
		while (true)
		{
			int overall = (int)Math.Round(NextGaussian(random, OverallMean, OverallStdDev));
			if (overall >= MinOverall && overall <= MaxOverall)
				return overall;
		}
	}

	private static int RollHeight(Position position, Random random)
	{
		int typical = OverallCalculator.TypicalHeightFor(position);
		int height = (int)Math.Round(NextGaussian(random, typical, HeightStdDevInches));
		return Math.Clamp(height, typical - MaxHeightDeviationInches, typical + MaxHeightDeviationInches);
	}

	/// <summary>
	/// Rolls position-shaped ratings, then shifts them all up or down together
	/// until the player's overall exactly matches <paramref name="targetOverall"/>.
	/// </summary>
	private static void RollRatings(Player player, int targetOverall, Random random)
	{
		var weights = OverallCalculator.GetWeights(player.Position);
		double averageWeight = weights.Values.Average();
		var ratingTypes = Enum.GetValues<RatingType>();

		// Unshifted rating for each type: important ratings for the position start higher, others lower.
		var baseRatings = new double[ratingTypes.Length];
		foreach (var type in ratingTypes)
		{
			double emphasis = (weights.GetValueOrDefault(type, averageWeight) - averageWeight) * PositionEmphasis;
			baseRatings[(int)type] = targetOverall + emphasis + NextGaussian(random, 0, RatingNoiseStdDev);
		}

		// Shifting every rating by a whole number moves the overall by the same amount
		// (unless ratings hit the 0/99 caps), so this converges within a few passes.
		int shift = 0;
		for (int pass = 0; pass < MaxRatingAdjustPasses; pass++)
		{
			foreach (var type in ratingTypes)
				player.Ratings.Set(type, (int)Math.Round(baseRatings[(int)type] + shift));

			int difference = targetOverall - player.Overall;
			if (difference == 0)
				break;
			shift += difference;
		}
	}

	/// <summary>Weight follows height, with stronger players carrying more mass.</summary>
	private static int RollWeight(Player player, Random random)
	{
		double weight = 200
			+ (player.HeightInches - 78) * 8
			+ (player.Ratings.Strength - 60) * 0.6
			+ NextGaussian(random, 0, 10);
		return Math.Clamp((int)Math.Round(weight), MinWeightPounds, MaxWeightPounds);
	}

	private static int RollAge(Random random)
	{
		while (true)
		{
			int age = (int)Math.Round(NextGaussian(random, AgeMean, AgeStdDev));
			if (age >= MinAge && age <= MaxAge)
				return age;
		}
	}

	/// <summary>Picks the age the player entered the league, which can't be later than their current age.</summary>
	private static int RollEntryAge(int currentAge, Random random)
	{
		var possible = EntryAgeWeights.Where(e => e.Age <= currentAge).ToArray();
		if (possible.Length == 0)
			return currentAge; // younger than every listed entry age: they're a rookie

		return PickWeighted(possible, random);
	}

	private static int RollContractYears(int age, Random random)
	{
		var options = age >= VeteranContractAge
			? ContractYearsWeights.Where(c => c.Years <= MaxVeteranContractYears).ToArray()
			: ContractYearsWeights;
		return PickWeighted(options, random);
	}

	/// <summary>Picks a value from (value, weight) pairs, with chances proportional to the weights.</summary>
	private static int PickWeighted((int Value, double Weight)[] options, Random random)
	{
		double roll = random.NextDouble() * options.Sum(o => o.Weight);
		foreach (var (value, weight) in options)
		{
			roll -= weight;
			if (roll < 0)
				return value;
		}
		return options[^1].Value;
	}

	private static string Pick(string[] options, Random random) => options[random.Next(options.Length)];

	private static double NextGaussian(Random random, double mean, double stdDev) =>
		random.NextGaussian(mean, stdDev);
}
