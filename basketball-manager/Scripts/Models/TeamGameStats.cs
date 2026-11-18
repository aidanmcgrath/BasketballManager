using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>A team's box score for a single game. Team totals are the sum of the player lines.</summary>
public class TeamGameStats
{
	public Team Team { get; }

	/// <summary>Box score lines for every player who played (players with 0 minutes are not included).</summary>
	public IReadOnlyList<PlayerGameStats> Players { get; }

	public TeamGameStats(Team team, IReadOnlyList<PlayerGameStats> players)
	{
		Team = team;
		Players = players;
	}

	public int Points => Sum(p => p.Points);
	public int FieldGoalsMade => Sum(p => p.FieldGoalsMade);
	public int FieldGoalsAttempted => Sum(p => p.FieldGoalsAttempted);
	public int TwoPointersMade => Sum(p => p.TwoPointersMade);
	public int TwoPointersAttempted => Sum(p => p.TwoPointersAttempted);
	public int ThreePointersMade => Sum(p => p.ThreePointersMade);
	public int ThreePointersAttempted => Sum(p => p.ThreePointersAttempted);
	public int FreeThrowsMade => Sum(p => p.FreeThrowsMade);
	public int FreeThrowsAttempted => Sum(p => p.FreeThrowsAttempted);
	public int OffensiveRebounds => Sum(p => p.OffensiveRebounds);
	public int DefensiveRebounds => Sum(p => p.DefensiveRebounds);
	public int Rebounds => Sum(p => p.Rebounds);
	public int Assists => Sum(p => p.Assists);
	public int Steals => Sum(p => p.Steals);
	public int Blocks => Sum(p => p.Blocks);
	public int Turnovers => Sum(p => p.Turnovers);

	public int MissedFieldGoals => FieldGoalsAttempted - FieldGoalsMade;
	public int MissedTwoPointers => TwoPointersAttempted - TwoPointersMade;

	/// <summary>The player with the most of a stat (ties go to whoever played more minutes).</summary>
	public PlayerGameStats? Leader(Func<PlayerGameStats, int> stat) =>
		Players.OrderByDescending(stat).ThenByDescending(p => p.Minutes).FirstOrDefault();

	private int Sum(Func<PlayerGameStats, int> stat) => Players.Sum(stat);
}
