using System;
using System.Collections.Generic;
using Unity.Cursory.Core;
using Unity.Multiplayer;
using Unity.Multiplayer.Core;
using Unity.Multiplayer.UI;
using Unity.Shared.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Unity.Cursory
{
    /// <summary>The game's sound cues besides whistles (UC-T98).</summary>
    public enum Sfx
    {
        Grab,
        Release,
        GoalSolved,
        GoalLost,
        LevelWon,
        LevelStart,
        PlayerJoined,
        PlayerLeft,
        WirePlugged,
        VotePassed,
        VoteFailed,
        Warning,
        Pause,
        Resume,
        MenuMove,
        MenuConfirm,
        MenuBack,
    }

    /// <summary>
    /// Every player-facing event's sound (UC-T98), synthesized in code like the whistles (no samples): grabs and
    /// releases from <see cref="PointerInput"/>, and the rest watched off the client each frame -- goals solved and lost,
    /// the win, a new level, players joining and leaving, wires plugged, vote results, a dropped connection, the in-game
    /// menu opening and closing, and menu moves, confirms and backs. Volume follows the player's shared profile sound
    /// effects volume; a muted profile already silences the listener (<see cref="SessionAudio"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameSfx : MonoBehaviour
    {
        /// <summary>The cues' gain, under the whistles' <see cref="WhistleAudio.Volume"/>.</summary>
        public const float Volume = 0.1f;

        private const int Rate = 44100;

        private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        private CursoryClient _client;
        private AudioSource _source;
        private float _profileVolume = 1f;
        private float _nextProfileLookup;

        private bool _primed;
        private FrontEndState _frontEndState;
        private bool _pauseOpen;
        private int _level;
        private int _solvedMask;
        private int _plugged;
        private int _players;
        private bool _connected;
        private LevelStateSync _watchedLevel;
        private VoteBoard _watchedBoard;
        private GameObject _selected;

        /// <summary>How many cues this has played (tests and diagnostics).</summary>
        public int Played { get; private set; }

        /// <summary>The last cue played, or null.</summary>
        public Sfx? Last { get; private set; }

        internal void Bind(CursoryClient client)
        {
            _client = client;
        }

        /// <summary>Plays <paramref name="cue"/> now.</summary>
        public void Play(Sfx cue)
        {
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }

            if (Time.unscaledTime >= _nextProfileLookup)
            {
                _nextProfileLookup = Time.unscaledTime + 2f;
                _profileVolume = ProfileVolume();
            }

            _source.PlayOneShot(ClipFor(cue), Volume * _profileVolume);
            Played++;
            Last = cue;
        }

        /// <summary>The clip for <paramref name="cue"/>, rendered on first use.</summary>
        public AudioClip ClipFor(Sfx cue)
        {
            if (_clips.TryGetValue(cue, out AudioClip clip) && clip != null) return clip;
            float[] samples = Render(cue);
            clip = AudioClip.Create("Sfx " + cue, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            _clips[cue] = clip;
            return clip;
        }

        private static float ProfileVolume()
        {
            if (!Profiles.IsConfigured) return 1f;
            try
            {
                var common = Profiles.Current.Settings.Common;
                return common.MuteSfx ? 0f : Mathf.Clamp01(common.SfxVolume);
            }
            catch (Exception)
            {
                return 1f;   // a profile the disk refuses just plays at full volume
            }
        }

        private void Update()
        {
            if (_client == null) return;
            NetFrontEnd frontEnd = _client.FrontEnd;
            LevelStateSync level = _client.LevelState != null && _client.LevelState.IsSpawned ? _client.LevelState : null;
            NetSession session = _client.Session;

            FrontEndState state = frontEnd != null ? frontEnd.State : FrontEndState.InGame;
            bool pauseOpen = frontEnd != null && frontEnd.PauseMenu != null && frontEnd.PauseMenu.IsOpen;
            int levelNumber = _client.IsInGame ? _client.LevelNumber : 0;
            int solved = level != null && level.LevelNumber == levelNumber ? level.SolvedMask : 0;
            int plugged = level != null ? Plugged(level.WirePlugs) : 0;
            int players = session != null && session.IsActive ? session.Roster.Count : 0;
            bool connected = session != null && session.IsActive;

            WatchLevel(level);
            WatchBoard(_client.Board != null && _client.Board.IsSpawned ? _client.Board : null);

            if (_primed)
            {
                if (state != _frontEndState && state == FrontEndState.Lobby) Play(Sfx.MenuConfirm);
                if (pauseOpen != _pauseOpen) Play(pauseOpen ? Sfx.Pause : Sfx.Resume);
                if (levelNumber > 0 && levelNumber != _level) Play(Sfx.LevelStart);
                else if (levelNumber > 0 && levelNumber == _level && solved != _solvedMask)
                {
                    if ((solved & ~_solvedMask) != 0) Play(Sfx.GoalSolved);
                    else Play(Sfx.GoalLost);
                }

                if (levelNumber == _level && plugged > _plugged) Play(Sfx.WirePlugged);
                if (connected && _connected && players > _players) Play(Sfx.PlayerJoined);
                else if (connected && _connected && players < _players) Play(Sfx.PlayerLeft);
                if (_connected && !connected && state != FrontEndState.Menu) Play(Sfx.Warning);
                Menus(state, pauseOpen);
            }

            _primed = true;
            _frontEndState = state;
            _pauseOpen = pauseOpen;
            _level = levelNumber;
            _solvedMask = solved;
            _plugged = plugged;
            _players = players;
            _connected = connected;
        }

        /// <summary>Menu sounds: a move when the selection changes, a confirm on a click or Enter over a menu, a back on Esc in the menus.</summary>
        private void Menus(FrontEndState state, bool pauseOpen)
        {
            bool inMenus = state != FrontEndState.InGame || pauseOpen;
            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (!inMenus)
            {
                _selected = selected;
                return;
            }

            bool confirmed = false;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && events != null && events.IsPointerOverGameObject()) confirmed = true;
            Keyboard keys = Keyboard.current;
            if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) && selected != null) confirmed = true;

            if (confirmed) Play(Sfx.MenuConfirm);
            else if (selected != null && selected != _selected) Play(Sfx.MenuMove);
            if (keys != null && keys.escapeKey.wasPressedThisFrame && state != FrontEndState.InGame) Play(Sfx.MenuBack);
            _selected = selected;
        }

        private void WatchLevel(LevelStateSync level)
        {
            if (level == _watchedLevel) return;
            if (_watchedLevel != null) _watchedLevel.Won -= OnWon;
            _watchedLevel = level;
            if (_watchedLevel != null) _watchedLevel.Won += OnWon;
        }

        private void WatchBoard(VoteBoard board)
        {
            if (board == _watchedBoard) return;
            if (_watchedBoard != null)
            {
                _watchedBoard.VoteEnded -= OnVoteEnded;
                _watchedBoard.VoteRefused -= OnVoteRefused;
            }

            _watchedBoard = board;
            if (_watchedBoard != null)
            {
                _watchedBoard.VoteEnded += OnVoteEnded;
                _watchedBoard.VoteRefused += OnVoteRefused;
            }
        }

        private void OnWon() => Play(Sfx.LevelWon);

        private void OnVoteEnded(VoteResult result) => Play(result.Passed ? Sfx.VotePassed : Sfx.VoteFailed);

        private void OnVoteRefused(VoteRefusal refusal, string why) => Play(Sfx.Warning);

        private static int Plugged(int[] plugs)
        {
            if (plugs == null) return 0;
            int n = 0;
            foreach (int plug in plugs)
            {
                if (plug != LevelStateSync.Loose) n++;
            }

            return n;
        }

        private void OnDestroy()
        {
            WatchLevel(null);
            WatchBoard(null);
            foreach (AudioClip clip in _clips.Values)
            {
                if (clip != null) Destroy(clip);
            }

            _clips.Clear();
        }

        // ---- The synth: short notes and sweeps with a quick attack and an exponential tail --------------------------

        private enum Wave
        {
            Sine,
            Triangle,
            Square,
        }

        /// <summary>The samples for <paramref name="cue"/> at 44.1 kHz, peaking at 1.</summary>
        public static float[] Render(Sfx cue)
        {
            var samples = new List<float>();
            switch (cue)
            {
                case Sfx.Grab: Sweep(samples, 420f, 680f, 0.07f, Wave.Triangle, 0.9f); break;
                case Sfx.Release: Sweep(samples, 600f, 340f, 0.08f, Wave.Triangle, 0.6f); break;
                case Sfx.GoalSolved: Notes(samples, Wave.Sine, 0.11f, 1f, 784f, 1047f); break;
                case Sfx.GoalLost: Notes(samples, Wave.Triangle, 0.12f, 0.8f, 392f, 262f); break;
                case Sfx.LevelWon: Notes(samples, Wave.Sine, 0.12f, 1f, 523f, 659f, 784f, 1047f, 1319f); break;
                case Sfx.LevelStart: Sweep(samples, 220f, 880f, 0.32f, Wave.Sine, 0.8f); break;
                case Sfx.PlayerJoined: Notes(samples, Wave.Sine, 0.09f, 0.8f, 523f, 784f); break;
                case Sfx.PlayerLeft: Notes(samples, Wave.Sine, 0.09f, 0.7f, 784f, 523f); break;
                case Sfx.WirePlugged: Sweep(samples, 1500f, 900f, 0.04f, Wave.Square, 0.35f); break;
                case Sfx.VotePassed: Notes(samples, Wave.Triangle, 0.08f, 0.8f, 659f, 880f); break;
                case Sfx.VoteFailed: Notes(samples, Wave.Triangle, 0.1f, 0.8f, 440f, 349f); break;
                case Sfx.Warning: Notes(samples, Wave.Square, 0.12f, 0.4f, 196f, 0f, 196f); break;
                case Sfx.Pause: Notes(samples, Wave.Sine, 0.07f, 0.7f, 523f, 392f); break;
                case Sfx.Resume: Notes(samples, Wave.Sine, 0.07f, 0.7f, 392f, 523f); break;
                case Sfx.MenuMove: Sweep(samples, 1200f, 1200f, 0.025f, Wave.Sine, 0.45f); break;
                case Sfx.MenuConfirm: Sweep(samples, 880f, 1320f, 0.06f, Wave.Sine, 0.7f); break;
                case Sfx.MenuBack: Sweep(samples, 660f, 440f, 0.06f, Wave.Sine, 0.6f); break;
            }

            return samples.ToArray();
        }

        private static void Notes(List<float> into, Wave wave, float seconds, float gain, params float[] hz)
        {
            foreach (float f in hz)
            {
                if (f <= 0f) into.AddRange(new float[(int)(seconds * Rate)]);
                else Sweep(into, f, f, seconds, wave, gain);
            }
        }

        private static void Sweep(List<float> into, float fromHz, float toHz, float seconds, Wave wave, float gain)
        {
            int n = Mathf.Max(1, (int)(seconds * Rate));
            int attack = Mathf.Max(1, (int)(0.004f * Rate));
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float hz = fromHz * Mathf.Pow(toHz / fromHz, t);
                phase += hz / Rate;
                float p = (float)(phase - Math.Floor(phase));
                float s;
                switch (wave)
                {
                    case Wave.Triangle: s = 1f - 4f * Mathf.Abs(p - 0.5f); break;
                    case Wave.Square: s = p < 0.5f ? 0.6f : -0.6f; break;
                    default: s = Mathf.Sin(2f * Mathf.PI * p); break;
                }

                float env = Mathf.Min(1f, (float)i / attack) * Mathf.Exp(-4f * t);
                into.Add(s * env * gain);
            }
        }
    }
}
