/// <summary>Holds state for the current game that needs to survive scene changes.</summary>
public static class GameSession
{
	/// <summary>The league for the current game, or null before a game has been started.</summary>
	public static League? League { get; private set; }

	/// <summary>The team the user chose to manage.</summary>
	public static Team? SelectedTeam { get; set; }

	/// <summary>Starts a new game: builds a fresh league with newly generated rosters.</summary>
	public static League StartNewGame()
	{
		League = LeagueFactory.CreateNewLeague();
		SelectedTeam = null;
		return League;
	}
}
