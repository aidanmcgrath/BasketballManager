using System;
using System.Collections.Generic;

/// <summary>A single scheduled game between two teams.</summary>
public class Game
{
	public DateOnly Date { get; set; }
	public Team HomeTeam { get; }
	public Team AwayTeam { get; }

	/// <summary>Final scores; null until the game has been played.</summary>
	public int? HomeScore { get; private set; }
	public int? AwayScore { get; private set; }

	/// <summary>Box scores; null until the game has been played.</summary>
	public TeamGameStats? HomeStats { get; private set; }
	public TeamGameStats? AwayStats { get; private set; }

	/// <summary>Number of overtime periods played (0 = ended in regulation).</summary>
	public int OvertimePeriods { get; private set; }

	/// <summary>Injuries suffered during this game (both teams).</summary>
	public List<Injury> Injuries { get; } = new();

	public bool IsPlayed => HomeScore.HasValue && AwayScore.HasValue;

	public Game(DateOnly date, Team homeTeam, Team awayTeam)
	{
		Date = date;
		HomeTeam = homeTeam;
		AwayTeam = awayTeam;
	}

	/// <summary>Stores the result of a simulated game. Scores come from the box scores.</summary>
	public void RecordResult(TeamGameStats homeStats, TeamGameStats awayStats, int overtimePeriods)
	{
		HomeStats = homeStats;
		AwayStats = awayStats;
		HomeScore = homeStats.Points;
		AwayScore = awayStats.Points;
		OvertimePeriods = overtimePeriods;
	}

	public bool Involves(Team team) => HomeTeam == team || AwayTeam == team;

	public bool IsHome(Team team) => HomeTeam == team;

	public Team OpponentOf(Team team) => HomeTeam == team ? AwayTeam : HomeTeam;

	/// <summary>Points scored by <paramref name="team"/>, or null if unplayed.</summary>
	public int? ScoreFor(Team team) => HomeTeam == team ? HomeScore : AwayScore;

	/// <summary>Box score for <paramref name="team"/>, or null if unplayed.</summary>
	public TeamGameStats? StatsFor(Team team) => HomeTeam == team ? HomeStats : AwayStats;

	/// <summary>The winning team, or null if unplayed.</summary>
	public Team? Winner => !IsPlayed ? null : HomeScore > AwayScore ? HomeTeam : AwayTeam;
}
