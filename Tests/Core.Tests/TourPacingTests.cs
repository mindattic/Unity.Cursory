using NUnit.Framework;

namespace Unity.Cursory.Core.Tests
{
    /// <summary>UC-T101: the tour's per-level limit reads from the command line, and the next level wraps so the tour never sits still.</summary>
    public class TourPacingTests
    {
        [Test]
        public void LevelSeconds_defaults_without_the_flag()
        {
            Assert.That(TourPacing.LevelSeconds(null), Is.EqualTo(TourPacing.DefaultLevelSeconds));
            Assert.That(TourPacing.LevelSeconds(new[] { "--tour" }), Is.EqualTo(TourPacing.DefaultLevelSeconds));
        }

        [Test]
        public void LevelSeconds_reads_both_spellings()
        {
            Assert.That(TourPacing.LevelSeconds(new[] { "--tour", "--tour-level-seconds", "30" }), Is.EqualTo(30f));
            Assert.That(TourPacing.LevelSeconds(new[] { "--TOUR-LEVEL-SECONDS=22.5" }), Is.EqualTo(22.5f));
        }

        [Test]
        public void LevelSeconds_ignores_junk_and_clamps_to_the_minimum()
        {
            Assert.That(TourPacing.LevelSeconds(new[] { "--tour-level-seconds", "soon" }), Is.EqualTo(TourPacing.DefaultLevelSeconds));
            Assert.That(TourPacing.LevelSeconds(new[] { "--tour-level-seconds" }), Is.EqualTo(TourPacing.DefaultLevelSeconds));
            Assert.That(TourPacing.LevelSeconds(new[] { "--tour-level-seconds", "1" }), Is.EqualTo(TourPacing.MinLevelSeconds));
        }

        [Test]
        public void Overdue_once_the_limit_has_passed()
        {
            Assert.That(TourPacing.Overdue(10f, 54.9f, 45f), Is.False);
            Assert.That(TourPacing.Overdue(10f, 55f, 45f), Is.True);
        }

        [Test]
        public void NextLevel_advances_then_wraps_to_level_1()
        {
            Assert.That(TourPacing.NextLevel(3, 14, 5), Is.EqualTo(4));
            Assert.That(TourPacing.NextLevel(4, 14, 5), Is.EqualTo(5));
            Assert.That(TourPacing.NextLevel(5, 14, 5), Is.EqualTo(1));
            Assert.That(TourPacing.NextLevel(2, 2, 5), Is.EqualTo(1));
            Assert.That(TourPacing.NextLevel(0, 14, 5), Is.EqualTo(1));
            Assert.That(TourPacing.NextLevel(9, 14, 5), Is.EqualTo(1));
        }
    }
}
