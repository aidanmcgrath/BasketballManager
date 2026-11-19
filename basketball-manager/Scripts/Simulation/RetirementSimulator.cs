using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Decides which players retire at the start of the offseason.
///
/// Each player has an expected retirement age that rises with their overall rating: fringe players
/// tend to be out of the league in their early 30s, solid starters play into their mid 30s, and elite
/// players often last into their late 30s or early 40s. Every offseason, the chance a player retires
/// climbs steeply as they near (and pass) that age.
///
/// A serious injury during the season can push an older player who was already thinking about it
/// into retirement, but doesn't make young players quit.
/// </summary>
public static class RetirementSimulator
{
	/// <summary>Nobody younger than this retires.</summary>
	private const int MinRetirementAge = 30;

	/// <summary>Everyone this old or older retires.</summary>
	private const int MaxPlayingAge = 44;

	/// <summary>Expected retirement age for a 65 OVR player, and how much each OVR point adds.</summary>
	private const double BaseRetirementAge = 32.0;
	private const double BaseOverall = 65;
	private const double YearsPerOverallPoint = 0.3;

	/// <summary>How quickly the chance rises around the expected age (smaller = sharper).</summary>
	private const double Spread = 1.3;

	/// <summary>An injury only matters if the player already had at least this chance of retiring.</summary>
	private const double InjuryConsiderationThreshold = 0.05;

	/// <summary>Injuries this long (or longer) count as serious / significant.</summary>
	private const int SeriousInjuryDays = 42;
	private const int SignificantInjuryDays = 21;

	/// <summary>Share of the remaining "won't retire" chance a serious / significant injury converts into retiring.</summary>
	private const double SeriousInjuryPush = 0.35;
	private const double SignificantInjuryPush = 0.12;

	public static double ExpectedRetirementAge(int overall) =>
		BaseRetirementAge + (overall - BaseOverall) * YearsPerOverallPoint;

	/// <summary>Chance (0-1) a healthy player of this age and overall retires this offseason.</summary>
	public static double BaseChance(int age, int overall)
	{
		if (age < MinRetirementAge)
			return 0;
		if (age >= MaxPlayingAge)
			return 1;
		return 1 / (1 + Math.Exp(-(age - ExpectedRetirementAge(overall)) / Spread));
	}

	/// <summary>
	/// Rolls retirement for every player in the league, removes retirees from their rosters
	/// (and re-does those teams' rotations), and returns who retired.
	/// </summary>
	public static List<Retirement> Run(League league, Random random)
	{
		var season = league.Season;
		var worstInjuries = WorstInjuriesThisSeason(season);
		var retirements = new List<Retirement>();

		foreach (var team in league.Teams)
		{
			foreach (var player in team.Roster.ToList())
			{
				double chance = BaseChance(player.Age, player.Overall);
				double withInjury = chance;
				Injury? injury = worstInjuries.GetValueOrDefault(player);

				if (injury is not null && chance >= InjuryConsiderationThreshold && chance < 1)
				{
					int days = injury.ReturnDate.DayNumber - injury.StartDate.DayNumber;
					double push = days >= SeriousInjuryDays ? SeriousInjuryPush : days >= SignificantInjuryDays ? SignificantInjuryPush : 0;
					withInjury = chance + (1 - chance) * push;
				}

				double roll = random.NextDouble();
				if (roll >= withInjury)
					continue;

				// The injury made the difference if they'd have kept playing without it.
				string? injuryReason = roll >= chance ? injury!.Type.Name : null;
				retirements.Add(new Retirement(player, team, player.Age, player.Overall,
					CareerStats.Through(player, season), injuryReason));
				team.Roster.Remove(player);
			}
		}

		// Retirees' minutes go back out to their old teammates.
		foreach (var team in retirements.Select(r => r.Team).Distinct())
			Lineup.AssignDefaultMinutes(team);

		return retirements;
	}

	/// <summary>Each player's longest injury this season (regular season and postseason).</summary>
	private static Dictionary<Player, Injury> WorstInjuriesThisSeason(Season season)
	{
		var games = season.Games.Concat(season.Playoffs?.AllGames ?? Enumerable.Empty<Game>());
		return games
			.SelectMany(g => g.Injuries)
			.GroupBy(i => i.Player)
			.ToDictionary(g => g.Key, g => g.OrderByDescending(i => i.ReturnDate.DayNumber - i.StartDate.DayNumber).First());
	}
}
