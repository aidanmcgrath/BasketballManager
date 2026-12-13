# Basketball Manager

A basketball franchise-management game for Windows, built with Godot 4 and C#. You take over as head coach of a professional team. From there you set game plans, manage the roster and salary cap, make trades, draft prospects and try to build a champion over many seasons.

The game was built with AI. I designed the game, directed the work and play-tested it. The code was written with Claude Code, consisting of about 40 commits of features, balancing and polish.

![Title Screen](HomeScreen.png)

![Main Screen](MainScreen.png)

![Strategy Screen](StrategyScreen.png)

## Download and play

1. Download the latest zip from the [Releases](../../releases) page.
2. Unzip it. Don't run the game from inside the zip.
3. Run **Basketball Manager.exe**. No install is needed, and the .NET runtime is included.

Windows may show "Windows protected your PC" because the game isn't code-signed. Click **More info → Run anyway**.

## Features

**Coaching**
- Create your coach then take over any of 30 teams.
- Choose offensive and defensive strategies. Each one helps or hurts depending on your roster and the opponent's.
- Set your starting lineup and rotation minutes.
- Level up your coach as you progress and spend perk points to improve your team.

**Simulation**
- Each game is simulated from the players' ratings and produces full box scores.
- An 82-game schedule with standings, a play-in tournament, a playoff bracket and season awards.
- Injuries depend on minutes played and strategy.
- Player morale goes up and down with wins, losses and playing time, and changes how each player performs.

**Front office**
- Starts with real 2026-27 starting 5 rosters (151 players with hand-set ratings and contracts), plus generated bench players.
- A salary cap modeled on the modern NBA:
  - Cap, salary floor, luxury tax and aprons.
  - The Mid-Level Exception.
  - Minimum and maximum salaries based on experience.
  - Salary matching in trades.
  - Dead money for released players.
- Trades:
  - CPU teams value players by overall rating, age and contract, and draft picks by where they're likely to land.
- In-season free agency and player releases.
- An offseason cycle: retirements, player progression, a draft with scouting ranges, contract extensions and negotiated free agency.

**Presentation**
- An assistant coach character guides new players through a step-by-step tutorial.
- Sortable player lists, a player detail card and career stats.
- Save slots, settings and background music.

## Tech stack

- **Engine:** Godot 4.6 (.NET edition), using the GL Compatibility renderer.
- **Language:** C#, on .NET 8.
- **Size:** about 16,000 lines of C#.

## Project structure

```
basketball-manager/
├── project.godot
├── Scenes/              Godot scene files (.tscn), one per screen
└── Scripts/
    ├── *Screen.cs       Screen controllers (UI logic for each scene)
    ├── Models/          Data: players, teams, league, contracts, salary cap, strategies
    ├── Simulation/      Game engine: game sim, trades, draft, free agency, injuries, morale
    ├── Managers/        Session state, season flow, playoffs, saving and loading
    ├── UI/              Shared UI components: popups, tutorial tips, sortable lists, theme
    └── Assets/          Art and audio
```

The simulation code (`Models/` and `Simulation/`) doesn't depend on the UI. It was balance-tested by running full simulated seasons in a separate command-line harness.

## Running from source

1. Install [Godot 4.6 .NET](https://godotengine.org/download) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Clone this repo, open `basketball-manager/project.godot` in Godot, and press **F5**.

## Disclaimer

This is a non-commercial personal project. Team names, player names and colors refer to real NBA teams and players for realism only. The project isn't affiliated with or endorsed by the NBA, its teams or its players.
