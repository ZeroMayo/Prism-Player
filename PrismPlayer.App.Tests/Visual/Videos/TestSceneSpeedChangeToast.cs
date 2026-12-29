// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using System;
using PrismPlayer.App.Overlays.OSD;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osuTK.Graphics;

namespace PrismPlayer.App.Tests.Visual.Videos
{
    [TestFixture]
    public partial class TestSceneSpeedChangeToast : AXPlayerTestScene
    {
        private SpeedChangeToast toast = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("show speed change toast", () =>
            {
                Child = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.Black,
                        },
                        toast = new SpeedChangeToast(1.5),
                    },
                };
            });
        }

        [Test]
        public void TestSpeedIndicatorIsVisible()
        {
            AddAssert("speed gauge icon is shown", () => toast.ChildrenOfType<SpriteIcon>().Any());
            AddAssert("circular speed progress is shown", () =>
            {
                var progress = toast.ChildrenOfType<CircularProgress>().Single();
                return progress.IsPresent && Math.Abs(progress.Progress - (0.5 + Math.Log2(1.5) / 6)) < 0.0001;
            });
        }

        [TestCase(0.1, 0)]
        [TestCase(1, 0.5)]
        [TestCase(2, 2.0 / 3)]
        [TestCase(8, 1)]
        [TestCase(20, 1)]
        [TestCase(double.NaN, 0.5)]
        public void TestSpeedProgressMapping(double speed, double expected)
        {
            Assert.That(SpeedChangeToast.getSpeedProgress(speed), Is.EqualTo(expected).Within(0.0001));
        }
    }
}
