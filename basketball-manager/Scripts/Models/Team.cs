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

	public Conference Conference => LeagueStructure.ConferenceOf(Division);

	/// <summary>e.g. "Houston Rockets".</summary>
	public string FullName => $"{City} {Name}";

	/// <summary>Combined salary of every rostered player, in millions.</summary>
	public decimal Payroll => Roster.Sum(p => p.Salary);

	public Team(string abbreviation, string city, string name, Division division, TeamColors colors)
	{
		Abbreviation = abbreviation;
		City = city;
		Name = name;
		Division = division;
		Colors = colors;
	}
}
