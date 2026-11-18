/// <summary>A team's win-loss record (and point totals) so far this season.</summary>
public class TeamRecord
{
	public Team Team { get; }
	public int Wins { get; set; }
	public int Losses { get; set; }
	public int PointsFor { get; set; }
	public int PointsAgainst { get; set; }

	public TeamRecord(Team team)
	{
		Team = team;
	}

	public int GamesPlayed => Wins + Losses;

	/// <summary>Share of games won (0-1); 0 before any games are played.</summary>
	public double WinPct => GamesPlayed == 0 ? 0 : (double)Wins / GamesPlayed;

	/// <summary>Average points scored minus points allowed per game.</summary>
	public double PointDifferentialPerGame => GamesPlayed == 0 ? 0 : (double)(PointsFor - PointsAgainst) / GamesPlayed;

	/// <summary>e.g. "13-6".</summary>
	public string Display => $"{Wins}-{Losses}";

	/// <summary>Games behind <paramref name="leader"/>: half the difference in wins plus the difference in losses.</summary>
	public double GamesBehind(TeamRecord leader) => ((leader.Wins - Wins) + (Losses - leader.Losses)) / 2.0;
}
