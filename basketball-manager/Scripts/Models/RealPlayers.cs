using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A real NBA player as of the start of the 2026-27 season, with hand-set ratings.
/// Ratings are listed in <see cref="RatingType"/> order:
/// Speed, 3PT, Mid, Close, Passing, Dunking, Off Awareness, Def Awareness, Strength, Perimeter D, Interior D, Free Throw, Draw Foul.
/// </summary>
/// <param name="Overall">The intended overall; the ratings are tuned to land on it exactly.</param>
/// <param name="Salary">2026-27 salary in millions.</param>
/// <param name="ContractYears">Seasons left on the contract, including 2026-27.</param>
public record RealPlayer(
	string FirstName,
	string LastName,
	Position Position,
	int Overall,
	int HeightInches,
	int WeightPounds,
	int Age,
	int YearsOfExperience,
	decimal Salary,
	int ContractYears,
	int[] Ratings)
{
	public Player Create()
	{
		var player = new Player(FirstName, LastName, Position, HeightInches, WeightPounds)
		{
			Age = Age,
			YearsOfExperience = YearsOfExperience,
			Salary = Salary,
			ContractYearsRemaining = ContractYears,
		};
		foreach (var type in Enum.GetValues<RatingType>())
			player.Ratings.Set(type, Ratings[(int)type]);

		// Safety net: if the overall formula is ever changed, shift every rating together so the player
		// still lands on the intended overall (with today's formula the ratings already hit it exactly).
		OverallCalculator.AdjustToOverall(player, Overall);
		return player;
	}
}

/// <summary>The real players on each team's roster, by team abbreviation. Teams not listed get generated players.</summary>
public static class RealPlayers
{
	private const Position PG = Position.PointGuard;
	private const Position SG = Position.ShootingGuard;
	private const Position SF = Position.SmallForward;
	private const Position PF = Position.PowerForward;
	private const Position C = Position.Center;

	public static readonly IReadOnlyDictionary<string, RealPlayer[]> ByTeam = new Dictionary<string, RealPlayer[]>
	{
		["ATL"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("CJ", "McCollum", PG, 83, 75, 190, 35, 13, 18.0m, 2, new[] { 79, 89, 90, 85, 83, 39, 91, 69, 55, 71, 42, 86, 76 }),
			new("Nickeil", "Alexander-Walker", SG, 84, 77, 205, 28, 7, 15.4m, 3, new[] { 82, 88, 84, 77, 79, 63, 85, 84, 65, 88, 52, 83, 69 }),
			new("Dyson", "Daniels", SF, 82, 79, 199, 23, 4, 25.0m, 4, new[] { 87, 69, 71, 81, 85, 73, 78, 95, 69, 99, 75, 63, 63 }),
			new("Jalen", "Johnson", PF, 87, 81, 220, 24, 5, 30.0m, 4, new[] { 83, 74, 78, 89, 86, 91, 87, 85, 82, 82, 83, 75, 85 }),
			new("Onyeka", "Okongwu", C, 81, 80, 240, 25, 6, 15.4m, 2, new[] { 74, 66, 62, 85, 67, 84, 75, 84, 83, 72, 87, 73, 73 }),
		},
		["BOS"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Payton", "Pritchard", PG, 82, 73, 195, 28, 6, 7.6m, 2, new[] { 85, 92, 85, 77, 81, 34, 89, 73, 54, 75, 34, 89, 69 }),
			new("Derrick", "White", SG, 83, 76, 190, 32, 9, 30.4m, 3, new[] { 77, 86, 81, 77, 81, 52, 87, 89, 62, 88, 62, 85, 70 }),
			new("Paul", "George", SF, 84, 80, 220, 36, 16, 54.1m, 2, new[] { 75, 88, 88, 83, 82, 57, 88, 84, 70, 83, 68, 85, 77 }),
			new("Jayson", "Tatum", PF, 93, 80, 210, 28, 9, 58.5m, 4, new[] { 85, 89, 93, 92, 87, 85, 97, 89, 81, 89, 79, 87, 91 }),
			new("Mitchell", "Robinson", C, 80, 84, 240, 28, 8, 12.0m, 2, new[] { 69, 17, 32, 84, 52, 89, 63, 84, 85, 67, 90, 42, 67 }),
		},
		["BKN"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Mikel", "Brown Jr.", PG, 76, 77, 190, 20, 0, 8.5m, 4, new[] { 86, 79, 75, 75, 75, 69, 73, 63, 54, 71, 44, 81, 73 }),
			new("Egor", "Demin", SG, 76, 81, 200, 20, 1, 5.6m, 3, new[] { 78, 74, 73, 74, 86, 62, 79, 72, 60, 79, 55, 68, 65 }),
			new("Michael", "Porter Jr.", SF, 84, 82, 218, 28, 8, 40.8m, 1, new[] { 75, 90, 88, 87, 69, 77, 90, 76, 73, 73, 71, 80, 71 }),
			new("Julius", "Randle", PF, 83, 80, 250, 31, 12, 33.3m, 2, new[] { 71, 71, 78, 89, 77, 81, 86, 75, 90, 69, 77, 77, 87 }),
			new("Moritz", "Wagner", C, 76, 83, 245, 29, 8, 6.0m, 1, new[] { 69, 71, 71, 85, 65, 73, 76, 71, 77, 63, 71, 79, 83 }),
		},
		["CHA"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Coby", "White", PG, 80, 76, 195, 26, 7, 22.0m, 3, new[] { 86, 86, 82, 78, 78, 60, 82, 68, 58, 72, 38, 84, 73 }),
			new("Brandon", "Miller", SG, 84, 79, 200, 23, 3, 13.4m, 1, new[] { 78, 88, 85, 82, 76, 76, 86, 78, 66, 80, 64, 83, 74 }),
			new("Kon", "Knueppel", SF, 83, 77, 215, 21, 1, 11.0m, 3, new[] { 73, 94, 89, 83, 83, 61, 92, 79, 73, 75, 61, 91, 75 }),
			new("Naz", "Reid", PF, 82, 81, 264, 27, 7, 25.0m, 4, new[] { 70, 82, 80, 89, 72, 80, 84, 77, 85, 68, 80, 76, 74 }),
			new("Moussa", "Diabaté", C, 80, 81, 210, 24, 4, 8.0m, 2, new[] { 79, 22, 42, 87, 59, 90, 70, 83, 81, 73, 87, 57, 73 }),
		},
		["CHI"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Josh", "Giddey", PG, 81, 80, 216, 24, 5, 25.0m, 3, new[] { 72, 78, 74, 82, 92, 64, 86, 70, 70, 68, 58, 72, 64 }),
			new("Norman", "Powell", SG, 83, 75, 215, 33, 11, 20.0m, 2, new[] { 81, 89, 86, 85, 72, 75, 87, 75, 73, 75, 47, 85, 81 }),
			new("Matas", "Buzelis", SF, 80, 82, 209, 22, 2, 5.0m, 2, new[] { 79, 80, 76, 84, 69, 87, 79, 78, 67, 76, 82, 77, 71 }),
			new("Caleb", "Wilson", PF, 82, 82, 215, 20, 0, 10.5m, 4, new[] { 82, 64, 70, 89, 72, 90, 80, 82, 81, 78, 82, 68, 78 }),
			new("Nicolas", "Claxton", C, 81, 83, 215, 27, 7, 25.4m, 2, new[] { 77, 27, 42, 87, 63, 88, 72, 84, 77, 77, 90, 52, 69 }),
		},
		["CLE"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("James", "Harden", PG, 85, 77, 220, 37, 17, 42.3m, 1, new[] { 70, 85, 77, 81, 94, 37, 92, 67, 73, 65, 45, 85, 93 }),
			new("Donovan", "Mitchell", SG, 93, 75, 215, 30, 9, 50.1m, 2, new[] { 92, 89, 91, 92, 84, 90, 96, 80, 80, 84, 50, 88, 90 }),
			new("Peyton", "Watson", SF, 78, 79, 200, 24, 4, 15.0m, 3, new[] { 83, 77, 73, 79, 67, 85, 76, 81, 69, 83, 79, 73, 71 }),
			new("Evan", "Mobley", PF, 88, 83, 215, 25, 5, 49.0m, 4, new[] { 80, 72, 76, 89, 80, 88, 82, 91, 80, 84, 92, 70, 78 }),
			new("Jarrett", "Allen", C, 86, 81, 243, 28, 9, 30.3m, 3, new[] { 69, 15, 45, 92, 61, 90, 80, 87, 88, 65, 90, 67, 77 }),
		},
		["DAL"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Kyrie", "Irving", PG, 88, 74, 195, 34, 15, 39.5m, 2, new[] { 86, 90, 93, 94, 83, 58, 96, 72, 62, 74, 40, 90, 82 }),
			new("Naji", "Marshall", SG, 78, 79, 220, 28, 6, 9.0m, 1, new[] { 80, 72, 78, 84, 76, 76, 78, 78, 80, 78, 66, 76, 78 }),
			new("Cooper", "Flagg", SF, 89, 81, 205, 19, 1, 14.2m, 3, new[] { 84, 78, 84, 86, 82, 84, 89, 90, 76, 88, 84, 78, 82 }),
			new("PJ", "Washington", PF, 80, 79, 230, 28, 7, 22.5m, 4, new[] { 74, 80, 74, 86, 68, 78, 79, 83, 86, 78, 81, 72, 70 }),
			new("Daniel", "Gafford", C, 79, 82, 234, 28, 7, 18.0m, 2, new[] { 73, 12, 37, 88, 52, 91, 70, 78, 81, 63, 86, 63, 73 }),
		},
		["DEN"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Jamal", "Murray", PG, 88, 76, 215, 29, 10, 50.1m, 3, new[] { 84, 88, 91, 88, 87, 62, 91, 78, 68, 78, 46, 86, 78 }),
			new("Christian", "Braun", SG, 78, 78, 220, 25, 4, 25.0m, 5, new[] { 83, 75, 70, 87, 69, 81, 73, 81, 77, 83, 63, 74, 77 }),
			new("DeMar", "DeRozan", SF, 81, 78, 220, 37, 17, 25.7m, 1, new[] { 74, 71, 93, 88, 79, 63, 91, 73, 76, 71, 61, 85, 89 }),
			new("Aaron", "Gordon", PF, 81, 80, 235, 31, 12, 34.0m, 1, new[] { 78, 76, 68, 86, 74, 90, 76, 80, 88, 80, 78, 68, 76 }),
			new("Nikola", "Jokić", C, 97, 83, 284, 31, 11, 55.2m, 2, new[] { 63, 85, 95, 98, 99, 77, 99, 87, 93, 67, 83, 85, 93 }),
		},
		["DET"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Cade", "Cunningham", PG, 94, 78, 220, 25, 5, 49.0m, 4, new[] { 83, 84, 89, 91, 93, 81, 96, 83, 83, 83, 63, 85, 89 }),
			new("Duncan", "Robinson", SG, 80, 79, 215, 32, 8, 16.0m, 2, new[] { 71, 95, 84, 71, 75, 47, 86, 71, 59, 67, 42, 87, 59 }),
			new("Ausar", "Thompson", SF, 85, 78, 205, 23, 3, 10.6m, 1, new[] { 93, 64, 67, 87, 77, 93, 78, 93, 79, 96, 83, 63, 77 }),
			new("John", "Collins", PF, 79, 81, 226, 29, 9, 15.0m, 2, new[] { 77, 79, 77, 86, 66, 89, 77, 72, 79, 69, 75, 79, 77 }),
			new("Jalen", "Duren", C, 84, 82, 250, 22, 4, 25.0m, 4, new[] { 74, 11, 46, 88, 66, 91, 77, 82, 91, 62, 87, 62, 80 }),
		},
		["GSW"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Stephen", "Curry", PG, 95, 74, 185, 38, 17, 62.6m, 1, new[] { 88, 99, 97, 92, 90, 48, 99, 76, 62, 75, 42, 97, 86 }),
			new("Brandin", "Podziemski", SG, 79, 76, 205, 23, 3, 5.7m, 1, new[] { 79, 84, 79, 81, 81, 59, 85, 81, 69, 77, 54, 79, 73 }),
			new("Jimmy", "Butler", SF, 85, 78, 230, 37, 15, 56.8m, 1, new[] { 76, 71, 85, 86, 80, 74, 91, 86, 80, 84, 72, 84, 93 }),
			new("Yaxel", "Lendeborg", PF, 83, 81, 240, 24, 0, 5.5m, 4, new[] { 78, 76, 76, 86, 82, 84, 82, 84, 82, 80, 84, 74, 76 }),
			new("Kristaps", "Porziņģis", C, 81, 86, 240, 31, 11, 20.0m, 2, new[] { 65, 85, 85, 81, 65, 78, 83, 78, 71, 61, 84, 85, 79 }),
		},
		["HOU"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Fred", "VanVleet", PG, 81, 72, 197, 32, 10, 25.0m, 1, new[] { 79, 85, 79, 71, 84, 32, 87, 85, 63, 85, 37, 83, 73 }),
			new("Amen", "Thompson", SG, 85, 79, 200, 23, 3, 11.1m, 1, new[] { 94, 66, 70, 89, 83, 93, 81, 89, 79, 92, 77, 67, 83 }),
			new("Kevin", "Durant", SF, 93, 83, 240, 38, 18, 45.0m, 2, new[] { 77, 91, 97, 93, 83, 79, 97, 81, 71, 79, 79, 89, 87 }),
			new("Jabari", "Smith Jr.", PF, 82, 83, 220, 23, 4, 24.4m, 4, new[] { 74, 82, 80, 81, 62, 78, 79, 86, 82, 82, 84, 80, 66 }),
			new("Alperen", "Şengün", C, 89, 83, 243, 24, 5, 37.0m, 4, new[] { 72, 66, 80, 92, 92, 80, 94, 82, 86, 68, 82, 70, 88 }),
		},
		["IND"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Tyrese", "Haliburton", PG, 91, 77, 185, 26, 6, 45.6m, 3, new[] { 86, 90, 84, 82, 97, 56, 94, 78, 58, 78, 43, 86, 70 }),
			new("Andrew", "Nembhard", SG, 80, 76, 191, 26, 4, 19.7m, 2, new[] { 79, 78, 80, 81, 85, 61, 82, 85, 71, 87, 54, 81, 71 }),
			new("Aaron", "Nesmith", SF, 79, 77, 215, 27, 6, 11.0m, 1, new[] { 80, 89, 79, 80, 60, 74, 80, 84, 74, 84, 68, 82, 70 }),
			new("Pascal", "Siakam", PF, 87, 80, 245, 32, 10, 47.4m, 2, new[] { 82, 74, 85, 92, 78, 83, 89, 85, 84, 80, 84, 74, 80 }),
			new("Ivica", "Zubac", C, 83, 84, 240, 29, 10, 19.6m, 2, new[] { 61, 17, 57, 88, 63, 83, 77, 82, 89, 57, 85, 69, 77 }),
		},
		["LAC"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Darius", "Garland", PG, 84, 73, 192, 26, 7, 42.2m, 2, new[] { 88, 88, 86, 80, 88, 41, 90, 72, 48, 74, 31, 86, 74 }),
			new("Max", "Strus", SG, 78, 77, 215, 30, 7, 16.6m, 1, new[] { 77, 87, 77, 75, 73, 65, 80, 77, 73, 77, 54, 81, 65 }),
			new("Derrick", "Jones Jr.", SF, 79, 78, 210, 29, 10, 10.0m, 1, new[] { 90, 71, 63, 85, 60, 96, 71, 83, 74, 88, 80, 68, 74 }),
			new("Brandon", "Ingram", PF, 84, 80, 190, 29, 10, 40.0m, 2, new[] { 81, 85, 95, 88, 85, 77, 94, 77, 65, 79, 69, 87, 87 }),
			new("Brook", "Lopez", C, 79, 85, 282, 38, 18, 9.2m, 1, new[] { 54, 81, 75, 80, 61, 67, 77, 83, 83, 49, 86, 79, 59 }),
		},
		["LAL"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Luka", "Dončić", PG, 97, 78, 230, 27, 8, 54.7m, 2, new[] { 76, 92, 97, 96, 99, 62, 99, 78, 88, 75, 56, 82, 97 }),
			new("Austin", "Reaves", SG, 87, 77, 197, 28, 5, 35.0m, 4, new[] { 82, 88, 87, 86, 84, 62, 91, 80, 66, 80, 51, 86, 88 }),
			new("Matisse", "Thybulle", SF, 77, 77, 201, 29, 7, 8.0m, 2, new[] { 86, 74, 60, 74, 64, 76, 64, 94, 70, 98, 78, 72, 56 }),
			new("Ziaire", "Williams", PF, 77, 81, 185, 25, 5, 8.0m, 1, new[] { 83, 79, 73, 83, 69, 81, 75, 75, 71, 81, 77, 77, 69 }),
			new("Walker", "Kessler", C, 83, 84, 245, 25, 4, 25.0m, 4, new[] { 66, 21, 41, 88, 54, 88, 68, 86, 82, 60, 93, 56, 70 }),
		},
		["MEM"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Ty", "Jerome", PG, 85, 77, 195, 29, 7, 9.4m, 2, new[] { 79, 87, 87, 85, 86, 47, 89, 75, 59, 75, 42, 85, 79 }),
			new("Cedric", "Coward", SG, 79, 78, 206, 23, 1, 5.0m, 3, new[] { 83, 82, 75, 81, 71, 81, 75, 79, 73, 81, 65, 79, 73 }),
			new("Jaylen", "Wells", SF, 79, 79, 206, 23, 2, 2.3m, 2, new[] { 79, 85, 77, 81, 67, 73, 80, 83, 73, 85, 69, 79, 71 }),
			new("Cameron", "Boozer", PF, 82, 81, 250, 19, 0, 11.5m, 4, new[] { 74, 76, 78, 88, 78, 77, 84, 76, 88, 72, 76, 76, 84 }),
			new("Zach", "Edey", C, 81, 88, 305, 24, 2, 5.9m, 2, new[] { 48, 18, 48, 83, 54, 86, 70, 72, 95, 43, 81, 64, 80 }),
		},
		["MIA"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Davion", "Mitchell", PG, 79, 72, 202, 28, 5, 12.0m, 3, new[] { 86, 79, 73, 75, 80, 49, 77, 87, 71, 94, 44, 71, 63 }),
			new("Klay", "Thompson", SG, 80, 78, 220, 36, 15, 17.5m, 1, new[] { 69, 93, 87, 75, 69, 49, 83, 77, 69, 75, 49, 85, 59 }),
			new("Andrew", "Wiggins", SF, 79, 79, 197, 31, 12, 28.2m, 1, new[] { 81, 79, 79, 83, 69, 85, 77, 81, 73, 83, 71, 71, 73 }),
			new("Giannis", "Antetokounmpo", PF, 95, 83, 243, 31, 13, 58.5m, 2, new[] { 87, 59, 69, 96, 85, 96, 92, 89, 93, 83, 89, 61, 96 }),
			new("Bam", "Adebayo", C, 87, 81, 255, 29, 9, 52.0m, 3, new[] { 78, 56, 80, 85, 82, 84, 82, 90, 84, 86, 89, 74, 80 }),
		},
		["MIL"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Ryan", "Rollins", PG, 78, 75, 180, 24, 4, 4.0m, 2, new[] { 85, 80, 76, 78, 77, 64, 76, 78, 64, 82, 48, 76, 70 }),
			new("Tyler", "Herro", SG, 85, 77, 195, 26, 7, 33.0m, 1, new[] { 81, 91, 92, 83, 81, 54, 91, 71, 61, 71, 44, 91, 75 }),
			new("Caris", "LeVert", SF, 79, 78, 205, 32, 10, 14.8m, 1, new[] { 81, 79, 83, 85, 81, 73, 83, 77, 71, 79, 63, 81, 75 }),
			new("Jaime", "Jaquez Jr.", PF, 82, 78, 225, 25, 3, 5.0m, 1, new[] { 78, 72, 84, 90, 82, 74, 86, 80, 84, 80, 76, 78, 84 }),
			new("Kel'el", "Ware", C, 78, 84, 230, 22, 2, 4.6m, 2, new[] { 72, 66, 64, 81, 56, 86, 68, 80, 74, 68, 86, 70, 68 }),
		},
		["MIN"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("LaMelo", "Ball", PG, 89, 79, 180, 25, 6, 40.6m, 3, new[] { 84, 89, 81, 83, 94, 69, 91, 73, 61, 73, 54, 85, 75 }),
			new("Ayo", "Dosunmu", SG, 82, 77, 200, 26, 5, 15.0m, 3, new[] { 86, 83, 79, 84, 80, 74, 80, 82, 72, 86, 58, 82, 74 }),
			new("Anthony", "Edwards", SF, 94, 76, 225, 25, 6, 49.0m, 3, new[] { 94, 93, 89, 92, 82, 96, 95, 84, 86, 88, 68, 84, 88 }),
			new("Jaden", "McDaniels", PF, 85, 81, 185, 26, 6, 26.2m, 3, new[] { 85, 79, 79, 85, 71, 85, 79, 91, 75, 96, 87, 77, 73 }),
			new("Rudy", "Gobert", C, 84, 85, 258, 34, 13, 36.5m, 2, new[] { 59, 7, 27, 85, 47, 87, 63, 93, 87, 57, 95, 61, 77 }),
		},
		["NOP"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Jeremiah", "Fears", PG, 79, 76, 180, 20, 1, 7.0m, 3, new[] { 90, 73, 77, 81, 78, 69, 77, 69, 59, 75, 44, 83, 83 }),
			new("Dejounte", "Murray", SG, 82, 77, 180, 30, 10, 30.0m, 2, new[] { 83, 79, 87, 81, 85, 65, 85, 81, 65, 85, 54, 79, 71 }),
			new("Saddiq", "Bey", SF, 81, 79, 215, 27, 6, 6.2m, 2, new[] { 77, 86, 81, 85, 71, 75, 84, 77, 81, 77, 71, 85, 77 }),
			new("Zion", "Williamson", PF, 86, 78, 284, 26, 7, 42.3m, 2, new[] { 84, 48, 66, 97, 80, 96, 86, 74, 98, 70, 76, 68, 94 }),
			new("Derik", "Queen", C, 79, 82, 250, 21, 1, 4.9m, 3, new[] { 73, 61, 75, 87, 75, 79, 79, 73, 83, 65, 75, 67, 81 }),
		},
		["NYK"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Jalen", "Brunson", PG, 95, 74, 190, 30, 8, 50.6m, 4, new[] { 86, 92, 99, 98, 91, 52, 99, 78, 72, 76, 42, 92, 94 }),
			new("Mikal", "Bridges", SG, 80, 78, 209, 30, 8, 37.5m, 4, new[] { 79, 82, 84, 79, 73, 71, 79, 81, 69, 83, 63, 81, 65 }),
			new("OG", "Anunoby", SF, 86, 79, 240, 29, 9, 42.5m, 3, new[] { 82, 87, 79, 82, 70, 82, 79, 92, 88, 94, 84, 78, 72 }),
			new("Josh", "Hart", PF, 80, 76, 215, 31, 9, 20.0m, 2, new[] { 85, 73, 73, 88, 83, 75, 81, 87, 83, 85, 77, 71, 75 }),
			new("Karl-Anthony", "Towns", C, 90, 84, 248, 30, 11, 57.1m, 2, new[] { 73, 93, 91, 92, 81, 83, 93, 79, 87, 67, 79, 89, 89 }),
		},
		["OKC"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Shai", "Gilgeous-Alexander", PG, 95, 78, 195, 28, 8, 38.3m, 5, new[] { 87, 84, 96, 95, 83, 74, 96, 86, 74, 86, 60, 90, 96 }),
			new("Ajay", "Mitchell", SG, 82, 76, 190, 24, 2, 2.4m, 1, new[] { 84, 80, 84, 86, 82, 68, 84, 80, 68, 82, 56, 84, 82 }),
			new("Jalen", "Williams", SF, 83, 77, 211, 25, 4, 45.0m, 5, new[] { 84, 79, 85, 86, 82, 78, 85, 84, 74, 86, 74, 82, 76 }),
			new("Chet", "Holmgren", PF, 86, 85, 208, 24, 3, 43.0m, 5, new[] { 78, 84, 80, 83, 76, 82, 82, 90, 63, 80, 96, 82, 74 }),
			new("Isaiah", "Hartenstein", C, 81, 84, 250, 28, 8, 28.5m, 1, new[] { 65, 39, 71, 82, 81, 75, 79, 83, 85, 61, 85, 65, 71 }),
		},
		["ORL"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Anthony", "Black", PG, 82, 79, 200, 22, 3, 9.5m, 1, new[] { 84, 74, 74, 82, 81, 74, 78, 82, 70, 86, 60, 72, 76 }),
			new("Desmond", "Bane", SG, 83, 77, 215, 28, 6, 39.4m, 3, new[] { 77, 88, 85, 81, 79, 65, 85, 79, 81, 79, 59, 87, 73 }),
			new("Franz", "Wagner", SF, 87, 82, 220, 25, 5, 44.9m, 4, new[] { 83, 75, 83, 91, 83, 81, 88, 83, 79, 83, 73, 83, 89 }),
			new("Paolo", "Banchero", PF, 87, 82, 250, 23, 4, 47.0m, 5, new[] { 79, 77, 85, 89, 85, 83, 89, 77, 89, 75, 77, 75, 91 }),
			new("Wendell", "Carter Jr.", C, 81, 82, 270, 27, 8, 18.1m, 1, new[] { 67, 71, 69, 83, 69, 79, 77, 83, 87, 65, 83, 73, 73 }),
		},
		["PHI"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Tyrese", "Maxey", PG, 92, 74, 200, 25, 6, 40.8m, 3, new[] { 99, 91, 89, 89, 84, 71, 93, 79, 63, 81, 44, 89, 85 }),
			new("V.J.", "Edgecombe", SG, 82, 77, 193, 21, 1, 11.4m, 3, new[] { 92, 79, 75, 84, 76, 92, 78, 82, 72, 86, 64, 78, 76 }),
			new("Jaylen", "Brown", SF, 92, 78, 223, 29, 10, 57.1m, 3, new[] { 88, 84, 90, 94, 78, 92, 92, 86, 86, 88, 76, 76, 90 }),
			new("LeBron", "James", PF, 90, 81, 250, 41, 23, 25.0m, 1, new[] { 75, 81, 85, 94, 95, 79, 98, 79, 92, 71, 77, 73, 87 }),
			new("Joel", "Embiid", C, 90, 84, 280, 32, 10, 58.5m, 3, new[] { 61, 75, 89, 91, 75, 77, 91, 81, 91, 63, 83, 83, 94 }),
		},
		["PHX"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Jalen", "Green", PG, 80, 76, 186, 24, 5, 36.4m, 1, new[] { 92, 82, 80, 84, 72, 88, 80, 68, 66, 72, 50, 82, 78 }),
			new("Devin", "Booker", SG, 92, 77, 206, 29, 11, 53.1m, 4, new[] { 82, 89, 97, 92, 88, 72, 96, 76, 74, 78, 55, 90, 90 }),
			new("Dillon", "Brooks", SF, 80, 78, 225, 30, 9, 21.1m, 1, new[] { 78, 81, 80, 78, 66, 68, 79, 86, 82, 90, 70, 80, 74 }),
			new("Miles", "Bridges", PF, 81, 79, 225, 28, 8, 23.0m, 1, new[] { 85, 81, 79, 84, 75, 91, 81, 77, 82, 77, 77, 81, 75 }),
			new("Mark", "Williams", C, 79, 84, 240, 24, 4, 20.0m, 3, new[] { 68, 13, 38, 84, 53, 90, 68, 80, 80, 58, 88, 68, 72 }),
		},
		["POR"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Ja", "Morant", PG, 85, 74, 174, 27, 7, 42.2m, 2, new[] { 96, 75, 79, 91, 86, 93, 87, 69, 65, 73, 49, 79, 91 }),
			new("Damian", "Lillard", SG, 86, 74, 195, 36, 14, 14.0m, 2, new[] { 81, 95, 87, 85, 87, 53, 95, 69, 63, 67, 41, 95, 87 }),
			new("Deni", "Avdija", SF, 87, 81, 240, 25, 6, 13.8m, 2, new[] { 79, 80, 79, 89, 87, 79, 88, 83, 85, 83, 77, 77, 91 }),
			new("Toumani", "Camara", PF, 79, 79, 220, 26, 3, 20.0m, 4, new[] { 82, 80, 70, 80, 68, 78, 74, 88, 82, 90, 82, 74, 70 }),
			new("Donovan", "Clingan", C, 81, 86, 280, 22, 2, 7.3m, 2, new[] { 56, 36, 46, 80, 62, 82, 66, 84, 88, 51, 91, 58, 66 }),
		},
		["SAC"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Darius", "Acuff Jr.", PG, 82, 75, 190, 19, 0, 9.0m, 4, new[] { 87, 87, 83, 83, 81, 61, 83, 69, 61, 71, 44, 85, 81 }),
			new("Malik", "Monk", SG, 79, 75, 200, 28, 9, 20.0m, 2, new[] { 86, 85, 82, 82, 80, 76, 82, 66, 64, 68, 50, 86, 74 }),
			new("Zach", "LaVine", SF, 83, 77, 200, 31, 12, 49.0m, 1, new[] { 86, 88, 88, 88, 76, 90, 88, 70, 72, 72, 60, 86, 80 }),
			new("Domantas", "Sabonis", PF, 85, 82, 240, 30, 10, 45.5m, 2, new[] { 68, 72, 80, 92, 90, 74, 90, 78, 90, 64, 76, 74, 86 }),
			new("Maxime", "Raynaud", C, 79, 85, 245, 23, 1, 2.0m, 2, new[] { 65, 75, 79, 84, 71, 75, 77, 75, 81, 59, 77, 77, 73 }),
		},
		["SAS"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("De'Aaron", "Fox", PG, 85, 75, 185, 28, 9, 53.0m, 4, new[] { 95, 78, 84, 88, 81, 80, 86, 78, 62, 82, 48, 76, 86 }),
			new("Dylan", "Harper", SG, 84, 77, 215, 20, 1, 12.8m, 3, new[] { 84, 79, 83, 92, 86, 74, 85, 78, 82, 78, 60, 80, 88 }),
			new("Stephon", "Castle", SF, 85, 78, 215, 21, 2, 9.5m, 2, new[] { 85, 71, 75, 89, 85, 83, 82, 87, 87, 91, 75, 73, 87 }),
			new("Tobias", "Harris", PF, 81, 80, 226, 34, 15, 15.0m, 1, new[] { 72, 82, 86, 87, 74, 74, 84, 78, 81, 74, 74, 84, 76 }),
			new("Victor", "Wembanyama", C, 96, 88, 235, 22, 3, 13.8m, 1, new[] { 81, 81, 83, 90, 75, 93, 87, 96, 73, 85, 96, 79, 79 }),
		},
		["TOR"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Immanuel", "Quickley", PG, 82, 75, 190, 27, 6, 32.5m, 3, new[] { 85, 86, 82, 82, 81, 58, 82, 76, 62, 78, 43, 86, 78 }),
			new("R.J.", "Barrett", SG, 83, 78, 214, 26, 7, 29.0m, 1, new[] { 82, 81, 82, 88, 78, 82, 84, 76, 84, 78, 64, 74, 86 }),
			new("Kawhi", "Leonard", SF, 92, 79, 225, 35, 15, 50.0m, 1, new[] { 77, 86, 94, 89, 79, 79, 92, 91, 87, 91, 81, 87, 83 }),
			new("Scottie", "Barnes", PF, 88, 79, 225, 25, 5, 38.7m, 3, new[] { 83, 75, 79, 90, 87, 85, 87, 89, 86, 87, 86, 75, 81 }),
			new("Collin", "Murray-Boyles", C, 79, 79, 245, 21, 1, 5.9m, 3, new[] { 78, 58, 68, 83, 74, 78, 74, 84, 86, 82, 81, 68, 76 }),
		},
		["UTA"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Keyonte", "George", PG, 84, 76, 185, 22, 3, 4.3m, 1, new[] { 84, 88, 84, 82, 85, 62, 86, 70, 64, 72, 46, 86, 78 }),
			new("Darryn", "Peterson", SG, 80, 77, 205, 19, 0, 13.5m, 4, new[] { 85, 78, 82, 83, 77, 77, 79, 79, 75, 81, 59, 79, 79 }),
			new("Ace", "Bailey", SF, 79, 81, 200, 20, 1, 10.0m, 3, new[] { 82, 80, 84, 82, 64, 84, 78, 74, 70, 74, 72, 80, 74 }),
			new("Lauri", "Markkanen", PF, 85, 84, 240, 29, 9, 46.4m, 3, new[] { 77, 91, 87, 88, 67, 83, 87, 73, 78, 69, 74, 87, 81 }),
			new("Jaren", "Jackson Jr.", C, 86, 82, 242, 27, 8, 47.5m, 4, new[] { 79, 81, 77, 81, 63, 81, 81, 91, 79, 79, 95, 79, 81 }),
		},
		["WAS"] = new RealPlayer[]
		{
			//                                                    Spd 3PT Mid Cls Pas Dnk OAw DAw Str PeD InD FT  DrF
			new("Trae", "Young", PG, 87, 73, 164, 28, 8, 49.0m, 1, new[] { 85, 89, 83, 81, 98, 39, 93, 65, 49, 63, 29, 89, 91 }),
			new("Kyshawn", "George", SG, 80, 80, 205, 22, 2, 3.0m, 2, new[] { 80, 82, 78, 80, 80, 74, 78, 78, 70, 80, 66, 80, 70 }),
			new("AJ", "Dybantsa", SF, 80, 81, 210, 19, 0, 14.0m, 4, new[] { 85, 77, 83, 85, 73, 85, 79, 73, 73, 75, 69, 75, 81 }),
			new("Anthony", "Davis", PF, 92, 82, 253, 33, 14, 58.5m, 2, new[] { 78, 70, 84, 91, 74, 90, 88, 92, 85, 82, 93, 80, 88 }),
			new("Alexandre", "Sarr", C, 82, 84, 224, 21, 2, 12.4m, 2, new[] { 79, 73, 71, 79, 69, 83, 73, 87, 73, 79, 91, 73, 71 }),
		},
	};

	/// <summary>Creates the real players for a team (none if the team hasn't been filled in yet).</summary>
	public static List<Player> CreateFor(Team team) =>
		ByTeam.TryGetValue(team.Abbreviation, out var players) ? players.Select(p => p.Create()).ToList() : new();
}
