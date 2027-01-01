// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using PrismPlayer.App.Input;

namespace PrismPlayer.App.Tests.Input
{
    [TestFixture]
    public class TestPlaybackHold
    {
        [Test]
        public void TestShortPressAndHold()
        {
            var hold = new PlaybackHold();
            Assert.That(hold.Begin(PlaybackHoldSource.Space, 0, true), Is.True);
            hold.Update(499);
            Assert.That(hold.IsBoosting, Is.False);
            Assert.That(hold.End(PlaybackHoldSource.Space, 499), Is.True);

            hold.Begin(PlaybackHoldSource.Space, 1000, true);
            hold.Update(1500);
            Assert.That(hold.IsBoosting, Is.True);
            Assert.That(hold.End(PlaybackHoldSource.Space, 1600), Is.False);
            Assert.That(hold.IsBoosting, Is.False);
        }

        [Test]
        public void TestIndependentInputsAndRepeat()
        {
            var hold = new PlaybackHold();
            hold.Begin(PlaybackHoldSource.Space, 0, true);
            Assert.That(hold.Begin(PlaybackHoldSource.Space, 200, true), Is.False);
            hold.Begin(PlaybackHoldSource.Video, 100, true);
            hold.Update(600);
            hold.End(PlaybackHoldSource.Space, 600);
            Assert.That(hold.IsBoosting, Is.True);
            hold.End(PlaybackHoldSource.Video, 600);
            Assert.That(hold.IsBoosting, Is.False);
        }

        [Test]
        public void TestPausedAndCancelledPresses()
        {
            var hold = new PlaybackHold();
            hold.Begin(PlaybackHoldSource.Video, 0, false);
            hold.Update(700);
            Assert.That(hold.IsBoosting, Is.False);
            Assert.That(hold.End(PlaybackHoldSource.Video, 700), Is.False);

            hold.Begin(PlaybackHoldSource.Space, 800, true);
            hold.Update(1400);
            hold.Cancel();
            Assert.That(hold.IsBoosting, Is.False);
            Assert.That(hold.End(PlaybackHoldSource.Space, 1500), Is.False);
        }

        [Test]
        public void TestReleaseAfterThresholdWithoutUpdateIsNotATap()
        {
            var hold = new PlaybackHold();
            hold.Begin(PlaybackHoldSource.Video, 0, true);
            Assert.That(hold.End(PlaybackHoldSource.Video, 500), Is.False);
        }
    }
}
