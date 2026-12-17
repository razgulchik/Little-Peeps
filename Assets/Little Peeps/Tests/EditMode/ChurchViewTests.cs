using NUnit.Framework;

namespace LittlePeeps.Tests
{
    // The church bell's swing as numbers (ChurchView.FrameAt): the frames go round in order, as many whole swings
    // as asked for, and then the bell is at rest.
    public class ChurchViewTests
    {
        private const float Frame = 0.25f;   // exact in binary, so a frame's edge is exactly its edge
        private const int Frames = 4;
        private const int Swings = 2;
        private const int AtRest = -1;

        [TestCase(0f, 0)]
        [TestCase(0.24f, 0)]
        [TestCase(0.25f, 1)]
        [TestCase(0.5f, 2)]
        [TestCase(0.75f, 3)]
        public void OneSwing_GoesThroughItsFramesInOrder(float rung, int expected)
        {
            Assert.That(ChurchView.FrameAt(rung, Frame, Frames, Swings), Is.EqualTo(expected));
        }

        [TestCase(1f, 0)]
        [TestCase(1.75f, 3)]
        public void TheNextSwing_StartsTheFramesOver(float rung, int expected)
        {
            Assert.That(ChurchView.FrameAt(rung, Frame, Frames, Swings), Is.EqualTo(expected));
        }

        [TestCase(1.99f, 3)]
        [TestCase(2f, AtRest)]
        [TestCase(60f, AtRest)]
        public void AfterTheLastSwing_TheBellIsAtRest(float rung, int expected)
        {
            Assert.That(ChurchView.FrameAt(rung, Frame, Frames, Swings), Is.EqualTo(expected));
        }

        [Test]
        public void NoFrames_IsABellAtRest()
        {
            Assert.That(ChurchView.FrameAt(0f, Frame, 0, Swings), Is.EqualTo(AtRest));
        }
    }
}
