using System;
using System.Globalization;

namespace Unity.Cursory.Core
{
    /// <summary>
    /// The tour's safety net (UC-T101), engine-free: how long the self-playing tour may stay on one level before it
    /// moves on regardless, read from <c>--tour-level-seconds N</c>, and which level comes next, wrapping back to
    /// level 1 after the lap's last, so a level the tour cannot solve never holds the picture still.
    /// </summary>
    public static class TourPacing
    {
        /// <summary>The command-line flag that sets the per-level limit, in seconds.</summary>
        public const string LevelSecondsArg = "--tour-level-seconds";

        /// <summary>Seconds on one level before the tour moves on when the command line sets none.</summary>
        public const float DefaultLevelSeconds = 45f;

        /// <summary>The shortest limit the flag may set (a level needs time to be framed and tried at all).</summary>
        public const float MinLevelSeconds = 15f;

        /// <summary>The per-level limit from <paramref name="args"/> (<c>--tour-level-seconds N</c> or <c>--tour-level-seconds=N</c>), else the default.</summary>
        public static float LevelSeconds(string[] args)
        {
            if (args == null) return DefaultLevelSeconds;
            for (var i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg == null) continue;
                string value = null;
                if (string.Equals(arg, LevelSecondsArg, StringComparison.OrdinalIgnoreCase))
                {
                    value = i + 1 < args.Length ? args[i + 1] : null;
                }
                else if (arg.StartsWith(LevelSecondsArg + "=", StringComparison.OrdinalIgnoreCase))
                {
                    value = arg.Substring(LevelSecondsArg.Length + 1);
                }
                else
                {
                    continue;
                }

                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds)
                    && !float.IsNaN(seconds) && !float.IsInfinity(seconds))
                {
                    return Math.Max(MinLevelSeconds, seconds);
                }
            }

            return DefaultLevelSeconds;
        }

        /// <summary>True once a level shown since <paramref name="since"/> has run past <paramref name="limit"/> seconds at <paramref name="now"/>.</summary>
        public static bool Overdue(float since, float now, float limit) => now - since >= limit;

        /// <summary>The level after <paramref name="current"/> in a lap of the first <paramref name="levelsPerLap"/> of <paramref name="levelCount"/> levels; level 1 after the last.</summary>
        public static int NextLevel(int current, int levelCount, int levelsPerLap)
        {
            int last = Math.Min(levelCount, levelsPerLap);
            if (last < 1) return 1;
            return current < 1 || current >= last ? 1 : current + 1;
        }
    }
}
