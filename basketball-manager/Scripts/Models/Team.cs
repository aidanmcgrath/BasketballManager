using System.Collections.Generic;
using System.Linq;

public class Team
{
	public string Abbreviation { get; }
	public string City { get; }
	public string Name { get; }
	public Division Division { get; }
	public TeamColors Colors { get; }

	public List<Player> Roster { get; } = new();

	/// <summary>How the team plays on offense (chosen on the Game Strategy screen).</summary>
	public OffensiveStrategy OffensiveStrategy { get; set; } = OffensiveStrategy.Balanced;

	/// <summary>How the team plays on defense (chosen on the Game Strategy screen).</summary>
	public DefensiveStrategy DefensiveStrategy { get; set; } = DefensiveStrategy.ManToMan;

	/// <summary>
	/// The team's head coach: the user on the user's team, a generated coach everywhere else. The coach's
	/// perks (strategy boosts, fewer injuries) apply to games this team plays; AI coaches have none.
	/// </summary>
	public Coach? HeadCoach { get; set; }

	public Conference Conference => LeagueStructure.ConferenceOf(Division);

	/// <summary>e.g. "Houston Rockets".</summary>
	public string FullName => $"{City} {Name}";

	/// <summary>Salary counting against the cap, in millions (see <see cref="SalaryCap.Payroll"/>; includes dead money).</summary>
	public decimal Payroll => SalaryCap.Payroll(this);

	/// <summary>Salaries still owed to players this team released (they count against the cap).</summary>
	public List<DeadContract> DeadMoney { get; } = new();

	/// <summary>How much of this season's Mid-Level Exception has been used (resets when free agency opens).</summary>
	public decimal MidLevelUsed { get; set; }

	/// <summary>
	/// The team's overall rating: a weighted average of its top 10 players by OVR, with the best five
	/// (the likely starters) counting double. Deep-bench players don't affect it.
	/// </summary>
	public int Overall
	{
		get
		{
			var top = Roster.Select(p => p.Overall).OrderByDescending(o => o).Take(10).ToList();
			if (top.Count == 0)
				return 0;
			double weighted = top.Select((o, i) => o * (i < 5 ? 2.0 : 1.0)).Sum();
			double weights = top.Select((_, i) => i < 5 ? 2.0 : 1.0).Sum();
			return (int)System.Math.Round(weighted / weights);
		}
	}

	public Team(string abbreviation, string city, string name, Division division, TeamColors colors)
	{
		Abbreviation = abbreviation;
		City = city;
		Name = name;
		Division = division;
		Colors = colors;
	}
}
