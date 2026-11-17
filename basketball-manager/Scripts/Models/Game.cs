using System;

/// <summary>A single scheduled game between two teams.</summary>
public class Game
{
	public DateOnly Date { get; set; }
	public Team HomeTeam { get; }
	public Team AwayTeam { get; }

	/// <summary>Final scores; null until the game has been played.</summary>
	public int? HomeScore { get; set; }
	public int? AwayScore { get; set; }

	public bool IsPlayed => HomeScore.HasValue && AwayScore.HasValue;

	public Game(DateOnly date, Team homeTeam, Team awayTeam)
	{
		Date = date;
		HomeTeam = homeTeam;
		AwayTeam = awayTeam;
	}

	public bool Involves(Team team) => HomeTeam == team || AwayTeam == team;

	public bool IsHome(Team team) => HomeTeam == team;

	public Team OpponentOf(Team team) => HomeTeam == team ? AwayTeam : HomeTeam;

	/// <summary>Points scored by <paramref name="team"/>, or null if unplayed.</summary>
	public int? ScoreFor(Team team) => HomeTeam == team ? HomeScore : AwayScore;
}
