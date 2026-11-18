using System;

public enum DefensiveStrategy
{
	ManToMan,
	Zone23,
	Zone32,
	Zone131,
	BoxAndOne,
	Press,
}

public static class DefensiveStrategyExtensions
{
	public static string DisplayName(this DefensiveStrategy strategy) => strategy switch
	{
		DefensiveStrategy.ManToMan => "Man-to-Man",
		DefensiveStrategy.Zone23 => "2-3 Zone",
		DefensiveStrategy.Zone32 => "3-2 Zone",
		DefensiveStrategy.Zone131 => "1-3-1 Zone",
		DefensiveStrategy.BoxAndOne => "Box-and-One",
		DefensiveStrategy.Press => "Press",
		_ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null),
	};

	public static string Description(this DefensiveStrategy strategy) => strategy switch
	{
		DefensiveStrategy.ManToMan =>
			"Everyone guards their man. No strengths or weaknesses against any offense — a safe default.",
		DefensiveStrategy.Zone23 =>
			"Pack the paint. Rewards interior defense and strength; shuts down post play but gives up more threes.",
		DefensiveStrategy.Zone32 =>
			"Run shooters off the line. Rewards perimeter defense and speed; takes away threes but opens up the inside.",
		DefensiveStrategy.Zone131 =>
			"Trap the guards and jump passing lanes. Rewards defensive awareness; forces turnovers and disrupts motion offenses.",
		DefensiveStrategy.BoxAndOne =>
			"Your best perimeter defender shadows their top player while the rest play zone. Best against star-driven teams.",
		DefensiveStrategy.Press =>
			"Full-court pressure. Rewards speed; forces turnovers but speeds up the game, is streaky, and raises injury risk.",
		_ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null),
	};
}
