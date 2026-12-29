// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using PrismPlayer.App.Graphics.Videos;
using osu.Framework.Graphics;
using osu.Framework.Testing;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestScenePlaybackHoldIndicator : AXPlayerTestScene
    {
        private PlaybackHoldIndicator indicator = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create indicator", () => Child = indicator = new PlaybackHoldIndicator
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
            });
        }

        [Test]
        public void TestHoldVisibility()
        {
            AddAssert("initially hidden", () => indicator.Alpha == 0);
            AddStep("activate 2x playback", () => indicator.SetActive(true));
            AddWaitStep("finish fade in", 20);
            AddAssert("indicator visible", () => indicator.Alpha == 1 && indicator.DrawWidth > 0);
            AddStep("release", () => indicator.SetActive(false));
            AddWaitStep("finish fade out", 20);
            AddAssert("indicator hidden", () => indicator.Alpha == 0);
        }
    }
}
