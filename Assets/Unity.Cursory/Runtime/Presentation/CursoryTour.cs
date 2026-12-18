using System;
using System.Collections;
using Unity.Cursory.Core;
using Unity.Multiplayer;
using Unity.Multiplayer.Core;
using Unity.Multiplayer.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Unity.Cursory
{
    /// <summary>
    /// The self-playing showcase (UC-T98), started with <c>--tour</c>: from the main menu it hosts a private game (no join
    /// code published), starts it, and plays through the same <see cref="PointerInput"/> a mouse drives -- a whistle, then
    /// level 1 solved with the bots' <see cref="BotPlan"/> (grab the block's edge, pull it onto the pad), then a look at
    /// the next levels switched by the room's vote, a try at each one's block, and the in-game menu -- and loops, about
    /// three minutes a lap. Esc quits; a mouse click, a wheel turn or any other key hands the game back to the player.
    /// </summary>
    /// <remarks>Nothing is saved: Cursory keeps no scores, and the tour never touches the player's name, colour or settings.</remarks>
    [DisallowMultipleComponent]
    public sealed class CursoryTour : MonoBehaviour
    {
        /// <summary>The command-line flag that starts the tour.</summary>
        public const string TourArg = "--tour";

        /// <summary>How many levels a lap shows, level 1 included.</summary>
        public const int LevelsPerLap = 5;

        /// <summary>Seconds a lap spends pulling on level 1 before it moves on unsolved.</summary>
        public const float SolveSeconds = 75f;

        /// <summary>Seconds a lap spends on each later level.</summary>
        public const float VisitSeconds = 16f;

        private CursoryClient _client;
        private float _ms;

        /// <summary>True while the tour drives the game (false once the player took over).</summary>
        public bool Running { get; private set; }

        /// <summary>True when the command line asks for the tour.</summary>
        public static bool Requested(string[] args)
        {
            if (args == null) return false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, TourArg, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!Requested(args) || !CursoryClient.ShouldPresent(args, Application.isBatchMode)) return;
            if (FindAnyObjectByType<CursoryTour>() != null) return;
            DontDestroyOnLoad(new GameObject("Cursory Tour").AddComponent<CursoryTour>().gameObject);
        }

        private void Start()
        {
            Running = true;
            StartCoroutine(Run());
        }

        private void Update()
        {
            if (!Running) return;
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                Application.Quit();
                return;
            }

            Mouse mouse = Mouse.current;
            bool touched = (keys != null && keys.anyKey.wasPressedThisFrame)
                || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
                    || mouse.middleButton.wasPressedThisFrame || mouse.scroll.ReadValue().y != 0f));
            if (touched) HandBack();
        }

        /// <summary>Stops driving and gives the mouse back to the player.</summary>
        public void HandBack()
        {
            if (!Running) return;
            Running = false;
            StopAllCoroutines();
            if (_client != null)
            {
                _client.Pointer.CancelAll();
                _client.ReadDevices = true;
            }

            Debug.Log("Unity.Cursory: the tour handed the game back to the player.");
        }

        private IEnumerator Run()
        {
            while ((_client = FindAnyObjectByType<CursoryClient>()) == null) yield return null;
            _client.ReadDevices = false;
            Debug.Log("Unity.Cursory: tour started (" + TourArg + "); Esc quits, any click or key takes over.");

            while (true)
            {
                yield return EnterGame();
                if (!_client.IsInGame)
                {
                    yield return Wait(5f);
                    continue;
                }

                yield return Level1();
                int count = LevelCount();
                for (int level = 2; level <= Mathf.Min(LevelsPerLap, count); level++)
                {
                    yield return Visit(level);
                }

                yield return Menu();
            }
        }

        /// <summary>From the main menu: a moment on it, then Host, a moment in the lobby, then Start.</summary>
        private IEnumerator EnterGame()
        {
            NetFrontEnd frontEnd = _client.FrontEnd;
            if (frontEnd == null)
            {
                if (!_client.Session.IsActive && NetBootstrap.Instance != null) NetBootstrap.Instance.StartHost();
                yield return Until(() => _client.LevelNumber > 0, 20f);
                yield break;
            }

            if (frontEnd.State == FrontEndState.InGame) yield break;
            yield return Until(() => frontEnd.State == FrontEndState.Menu, 30f);
            yield return Wait(3f);
            if (frontEnd.State == FrontEndState.Menu)
            {
                NetBootstrap bootstrap = NetBootstrap.Instance;
                if (bootstrap != null && !bootstrap.Session.IsActive) bootstrap.Configure(c => c.JoinCodes = JoinCodeProvider.None);
                frontEnd.Host();
            }

            yield return Until(() => frontEnd.State == FrontEndState.Lobby || frontEnd.State == FrontEndState.InGame, 30f);
            yield return Wait(3f);
            if (frontEnd.State == FrontEndState.Lobby) frontEnd.StartGame();
            yield return Until(() => frontEnd.State == FrontEndState.InGame && _client.LevelNumber > 0, 30f);
        }

        /// <summary>Level 1: frame it, whistle beside the block, then grab its edge and pull it onto the pad.</summary>
        private IEnumerator Level1()
        {
            yield return SwitchTo(1);
            yield return Frame(1, 4f);
            yield return Whistle();
            BotPlan plan = PlanFor(1);
            if (plan == null)
            {
                yield return Wait(8f);
                yield break;
            }

            yield return Pull(plan, SolveSeconds, untilSolved: true);
            yield return Wait(4f);
        }

        /// <summary>A later level: frame it, whistle, and pull on its block for a while (most need more than one cursor).</summary>
        private IEnumerator Visit(int level)
        {
            yield return SwitchTo(level);
            if (_client.LevelNumber != level) yield break;
            yield return Frame(level, 3.5f);
            yield return Whistle();
            BotPlan plan = PlanFor(level);
            if (plan == null)
            {
                yield return Wait(VisitSeconds * 0.5f);
                yield break;
            }

            yield return Pull(plan, VisitSeconds - 6f, untilSolved: true);
            yield return Wait(1.5f);
        }

        /// <summary>The in-game menu, opened as the HUD's pause button does, then closed again.</summary>
        private IEnumerator Menu()
        {
            _client.OpenMenu();
            yield return Wait(3.5f);
            if (_client.FrontEnd != null && _client.FrontEnd.PauseMenu != null) _client.FrontEnd.PauseMenu.Close();
            yield return Wait(1f);
        }

        /// <summary>Proposes level <paramref name="level"/> on the room's vote board (the HUD's level picker) and waits for it.</summary>
        private IEnumerator SwitchTo(int level)
        {
            if (_client.LevelNumber == level && _client.LevelState != null && !_client.LevelState.LevelSolved) yield break;
            yield return Until(() => _client.Board != null && _client.Board.IsSpawned && !_client.Board.IsVoteOpen, 10f);
            if (_client.Board != null && _client.Board.IsSpawned)
            {
                _client.Board.StartVote(_client.LevelNumber == level ? LevelVotes.ResetKind : LevelVotes.LevelKind, _client.LevelNumber == level ? 0 : level);
            }

            yield return Until(() => _client.LevelNumber == level && _client.LevelState != null && !_client.LevelState.LevelSolved, 15f);
            if (_client.LevelNumber != level) Debug.Log("Unity.Cursory: tour's vote for level " + level + " did not pass; still on " + _client.LevelNumber + ".");
            string block = PlanFor(level)?.Block.Id;
            yield return Until(() => block == null || _client.Bodies.ContainsKey(block), 5f);
            yield return Wait(HudText.BannerSeconds * 0.5f);
        }

        /// <summary>Eases the camera over the level's blocks, shapes and pads.</summary>
        private IEnumerator Frame(int level, float seconds)
        {
            LevelData data = CursoryClient.LevelDefinition(level);
            if (data == null) yield break;
            var bounds = new Rect(data.Blocks.Count > 0 ? data.Blocks[0].X : _client.View.X, data.Blocks.Count > 0 ? data.Blocks[0].Y : _client.View.Y, 0f, 0f);
            foreach (Block b in data.Blocks) Include(ref bounds, b.X, b.Y);
            foreach (Shape sh in data.Shapes) Include(ref bounds, sh.X, sh.Y);
            foreach (BlockGoal g in data.BlockGoals) Include(ref bounds, g.X, g.Y);
            foreach (ShapeGoal g in data.ShapeGoals) Include(ref bounds, g.X, g.Y);

            Vector2 size = _client.ScreenSize;
            float zoom = Mathf.Min(size.x / (bounds.width + 1800f), size.y / (bounds.height + 1800f));
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                float k = 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime);
                _client.View.X = Mathf.Lerp(_client.View.X, bounds.center.x, k);
                _client.View.Y = Mathf.Lerp(_client.View.Y, bounds.center.y, k);
                _client.View.Zoom = Mathf.Lerp(_client.View.Zoom, zoom, k);
                MoveTo(Vector2.Lerp(PointerWorld(), bounds.center, k));
                yield return null;
            }
        }

        private static void Include(ref Rect bounds, float x, float y)
        {
            bounds.xMin = Mathf.Min(bounds.xMin, x);
            bounds.xMax = Mathf.Max(bounds.xMax, x);
            bounds.yMin = Mathf.Min(bounds.yMin, y);
            bounds.yMax = Mathf.Max(bounds.yMax, y);
        }

        /// <summary>A click on the floor at the middle of the view: a whistle, as a player calls the room over.</summary>
        private IEnumerator Whistle()
        {
            Vector2 at = new Vector2(_client.View.X, _client.View.Y - 300f);
            yield return Glide(at, 0.6f);
            if (_client.Pick(at).IsHit) yield break;
            _client.Pointer.PointerDown(Screen(at), Now());
            yield return Wait(0.08f);
            _client.Pointer.PointerUp(Now());
            yield return Wait(1.2f);
        }

        /// <summary>Grabs role A's end of the block's leading edge and pulls along the plan's route, as the bots do.</summary>
        private IEnumerator Pull(BotPlan plan, float seconds, bool untilSolved)
        {
            yield return Glide(GrabPoint(plan), 0.8f);
            Vector2 grab = GrabPoint(plan);
            if (_client.Pointer.PointerDown(Screen(grab), Now()) != PressOutcome.Grabbed)
            {
                _client.Pointer.CancelAll();
                Debug.Log("Unity.Cursory: tour missed level " + _client.LevelNumber + "'s block; moving on.");
                yield return Wait(seconds * 0.25f);
                yield break;
            }

            float end = Time.unscaledTime + seconds;
            Vector2 cursor = grab;
            while (Time.unscaledTime < end && !(untilSolved && _client.LevelState != null && _client.LevelState.LevelSolved))
            {
                if (!_client.Bodies.ContainsKey(plan.Block.Id)) break;
                Vector2 block = BlockAt(plan);
                var (tx, ty) = plan.CursorTarget(BotRole.A, block.x, block.y);
                cursor = Vector2.MoveTowards(cursor, new Vector2(tx, ty), 900f * Time.unscaledDeltaTime);
                MoveTo(cursor);
                yield return null;
            }

            _client.Pointer.PointerUp(Now());
            bool solved = _client.LevelState != null && _client.LevelState.LevelSolved;
            Debug.Log("Unity.Cursory: tour " + (solved ? "solved" : "let go of") + " level " + _client.LevelNumber + ".");
        }

        /// <summary>Role A's end of the block's leading edge, a little inside it so the press lands on the block.</summary>
        private Vector2 GrabPoint(BotPlan plan)
        {
            Vector2 block = BlockAt(plan);
            var (gx, gy) = plan.GrabPoint(BotRole.A, block.x, block.y);
            return new Vector2(gx - plan.EdgeSign * plan.Block.W * 0.15f, gy);
        }

        /// <summary>Moves the pointer smoothly to <paramref name="world"/> over <paramref name="seconds"/>.</summary>
        private IEnumerator Glide(Vector2 world, float seconds)
        {
            Vector2 from = PointerWorld();
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
                MoveTo(Vector2.Lerp(from, world, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
        }

        private void MoveTo(Vector2 world) => _client.Pointer.PointerMove(Screen(world));

        private Vector2 PointerWorld()
        {
            Vector2? world = _client.Pointer.World;
            return world ?? new Vector2(_client.View.X, _client.View.Y);
        }

        private Vector2 Screen(Vector2 world)
        {
            Vector2 size = _client.ScreenSize;
            var (sx, sy) = _client.View.WorldToScreen(world.x, world.y, size.x, size.y);
            return new Vector2(sx, sy);
        }

        private Vector2 BlockAt(BotPlan plan)
        {
            if (_client.Bodies.TryGetValue(plan.Block.Id, out Transform body) && body != null)
            {
                return new Vector2(WorldUnits.ToPixels(body.position.x), WorldUnits.ToPixels(body.position.y));
            }

            return new Vector2(plan.Block.X, plan.Block.Y);
        }

        private static BotPlan PlanFor(int level) => BotPlan.TryCreate(CursoryClient.LevelDefinition(level), out BotPlan plan, out _) ? plan : null;

        private static int LevelCount()
        {
            int n = 0;
            while (CursoryClient.LevelDefinition(n + 1) != null) n++;
            return n;
        }

        private static double Now() => Time.unscaledTimeAsDouble * 1000.0;

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }

        private static IEnumerator Until(Func<bool> done, float timeout)
        {
            float end = Time.unscaledTime + timeout;
            while (!done() && Time.unscaledTime < end) yield return null;
        }
    }
}
