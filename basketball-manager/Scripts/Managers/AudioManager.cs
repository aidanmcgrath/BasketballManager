using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Game-wide sound (an autoload, so it lives for the whole session and survives scene changes).
///
/// Button clicks: every button that enters the scene tree (in .tscn scenes, built in code, or inside popups)
/// gets the click sound hooked to its Pressed signal, so no screen has to do anything. Pressed only fires for
/// a real click on an enabled button, so disabled buttons stay silent.
///
/// Background music: every track in the music folder plays one at a time, in an order shuffled fresh each
/// time the game starts. When the whole list has played it's reshuffled (never starting with the song that
/// just ended). Tracks are large, so each one is loaded in the background while the one before it plays.
/// Dropping a new audio file into the folder adds it to the rotation.
/// </summary>
public partial class AudioManager : Node
{
	private const string ButtonClickPath = "res://Scripts/Assets/Audio/SFX/ButtonClick1.wav";
	private const string MusicFolder = "res://Scripts/Assets/Audio/Music";

	/// <summary>Music sits under the game's sound effects.</summary>
	private const float MusicVolumeDb = -8f;

	/// <summary>How many clicks can overlap (quick double-clicks don't cut each other off).</summary>
	private const int ClickPolyphony = 4;

	private AudioStreamPlayer _clickPlayer = null!;
	private AudioStreamPlayer _musicPlayer = null!;

	private readonly List<string> _tracks = new();
	private readonly List<string> _playlist = new();
	private int _nextIndex;
	private string? _current;

	/// <summary>The track being loaded in the background, ready to play next.</summary>
	private string? _preloading;

	public override void _Ready()
	{
		// Keep playing while the game is paused (e.g. clicking buttons on a pause menu).
		ProcessMode = ProcessModeEnum.Always;

		_clickPlayer = new AudioStreamPlayer
		{
			Stream = GD.Load<AudioStream>(ButtonClickPath),
			MaxPolyphony = ClickPolyphony,
		};
		AddChild(_clickPlayer);

		// Buttons already in the tree (the first scene loads before or alongside this autoload)...
		HookButtonsUnder(GetTree().Root);
		// ...and every button added from now on.
		GetTree().NodeAdded += OnNodeAdded;

		_musicPlayer = new AudioStreamPlayer { VolumeDb = MusicVolumeDb };
		_musicPlayer.Finished += PlayNextTrack;
		AddChild(_musicPlayer);
		_tracks.AddRange(FindTracks());
		PlayNextTrack();
	}

	public override void _ExitTree()
	{
		GetTree().NodeAdded -= OnNodeAdded;
	}

	/// <summary>Plays the button click sound.</summary>
	public void PlayClick()
	{
		if (_clickPlayer.Stream is not null)
			_clickPlayer.Play();
	}

	// ---------------------------------------------------------------------
	// Background music
	// ---------------------------------------------------------------------

	/// <summary>
	/// Every audio file in the music folder. In an exported game the folder holds ".import"/".remap" entries
	/// rather than the original files, so those suffixes are stripped to get the paths to load.
	/// </summary>
	private static List<string> FindTracks()
	{
		var tracks = new SortedSet<string>();
		using var dir = DirAccess.Open(MusicFolder);
		if (dir is null)
			return new List<string>();
		foreach (var file in dir.GetFiles())
		{
			string name = file.Replace(".import", "").Replace(".remap", "");
			if (name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
				tracks.Add($"{MusicFolder}/{name}");
		}
		return tracks.ToList();
	}

	/// <summary>
	/// A new random order for all the tracks. When reshuffling between rounds, the song that just played
	/// isn't allowed to come first, so the same song never plays twice in a row.
	/// </summary>
	private void Shuffle()
	{
		_playlist.Clear();
		_playlist.AddRange(_tracks.OrderBy(_ => Random.Shared.Next()));
		if (_playlist.Count > 1 && _playlist[0] == _current)
			(_playlist[0], _playlist[^1]) = (_playlist[^1], _playlist[0]);
		_nextIndex = 0;
	}

	/// <summary>The track after <see cref="_nextIndex"/> in the shuffled list (reshuffling when the round is over).</summary>
	private string? TakeNext()
	{
		if (_tracks.Count == 0)
			return null;
		if (_nextIndex >= _playlist.Count)
			Shuffle();
		return _playlist[_nextIndex++];
	}

	/// <summary>Starts the next song, then begins loading the one after it so there's no gap.</summary>
	private void PlayNextTrack()
	{
		var path = _preloading ?? TakeNext();
		_preloading = null;
		if (path is null)
			return;

		var stream = PreloadedStream(path) ?? ResourceLoader.Load<AudioStream>(path);
		if (stream is null)
		{
			GD.PushWarning($"Couldn't load music track {path}.");
			return;
		}
		// Songs play once and then hand over to the next one (a looping song would never finish).
		switch (stream)
		{
			case AudioStreamOggVorbis ogg:
				ogg.Loop = false;
				break;
			case AudioStreamMP3 mp3:
				mp3.Loop = false;
				break;
			case AudioStreamWav wav:
				wav.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
				break;
		}

		_current = path;
		_musicPlayer.Stream = stream;
		_musicPlayer.Play();

		// Load the next song in the background while this one plays.
		_preloading = TakeNext();
		if (_preloading is not null && _preloading != path)
			ResourceLoader.LoadThreadedRequest(_preloading);
	}

	/// <summary>The background-loaded stream for <paramref name="path"/>, if it was requested (waits if it's still loading).</summary>
	private static AudioStream? PreloadedStream(string path) =>
		ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InvalidResource
			? null
			: ResourceLoader.LoadThreadedGet(path) as AudioStream;

	// ---------------------------------------------------------------------
	// Button clicks
	// ---------------------------------------------------------------------

	private void OnNodeAdded(Node node)
	{
		if (node is BaseButton button)
			Hook(button);
	}

	private void HookButtonsUnder(Node node)
	{
		if (node is BaseButton button)
			Hook(button);
		foreach (var child in node.GetChildren())
			HookButtonsUnder(child);
	}

	/// <summary>
	/// Connects the click sound to the button's Pressed signal. Screens sometimes remove a button and add it
	/// back (e.g. when a list is rebuilt), so it's only connected once.
	/// </summary>
	private void Hook(BaseButton button)
	{
		var click = new Callable(this, MethodName.PlayClick);
		if (!button.IsConnected(BaseButton.SignalName.Pressed, click))
			button.Connect(BaseButton.SignalName.Pressed, click);
	}
}
