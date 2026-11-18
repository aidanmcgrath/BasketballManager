using System;

public enum OffensiveStrategy
{
	Balanced,
	Motion,
	Transition,
	Perimeter,
	Post,
	RunThroughStar,
}

public static class OffensiveStrategyExtensions
{
	public static string DisplayName(this OffensiveStrategy strategy) => strategy switch
	{
		OffensiveStrategy.Balanced => "Balanced",
		OffensiveStrategy.Motion => "Motion",
		OffensiveStrategy.Transition => "Transition",
		OffensiveStrategy.Perimeter => "Perimeter",
		OffensiveStrategy.Post => "Post",
		OffensiveStrategy.RunThroughStar => "Run Through Star",
		_ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null),
	};

	public static string Description(this OffensiveStrategy strategy) => strategy switch
	{
		OffensiveStrategy.Balanced =>
			"Everyone shares the load. No strengths or weaknesses — a safe default.",
		OffensiveStrategy.Motion =>
			"Ball movement through the point guard. Rewards passing and offensive awareness; more assists, fewer turnovers.",
		OffensiveStrategy.Transition =>
			"Push the pace and run. Rewards speed and dunking; faster, higher-scoring games with a few more turnovers.",
		OffensiveStrategy.Perimeter =>
			"Spread the floor around the guards and wings. Rewards 3-point shooting; more threes, fewer shots inside, streakier results.",
		OffensiveStrategy.Post =>
			"Feed the bigs down low. Rewards close shooting, dunking and strength; more inside shots and free throws, fewer threes, slower pace.",
		OffensiveStrategy.RunThroughStar =>
			"Put the ball in your best player's hands. Pays off when your star is far better than the rest of the roster.",
		_ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null),
	};
}
