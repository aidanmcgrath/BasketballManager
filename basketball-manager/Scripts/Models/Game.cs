using System;
using System.Collections.Generic;
using System.Linq;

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

	/// <summary>
	/// Game Score bonus for players on the winning team when picking the Player of the Game,
	/// so the award usually goes to the winners, but a huge game in a loss can still take it.
	/// </summary>
	private const double PlayerOfTheGameWinBonus = 4.0;

	/// <summary>The best individual performance of the game (from either team), or null if unplayed.</summary>
	public PlayerGameStats? PlayerOfTheGame
	{
		get
		{
			if (HomeStats is null || AwayStats is null)
				return null;

			PlayerGameStats? best = null;
			double bestScore = double.MinValue;
			foreach (var stats in new[] { HomeStats, AwayStats })
			{
				double bonus = stats.Team == Winner ? PlayerOfTheGameWinBonus : 0;
				foreach (var line in stats.Players)
				{
					double score = line.GameScore + bonus;
					if (score > bestScore)
					{
						best = line;
						bestScore = score;
					}
				}
			}
			return best;
		}
	}

	/// <summary>The team a box score line belongs to in this game.</summary>
	public Team TeamOf(PlayerGameStats line) =>
		HomeStats is not null && HomeStats.Players.Contains(line) ? HomeTeam : AwayTeam;
}
