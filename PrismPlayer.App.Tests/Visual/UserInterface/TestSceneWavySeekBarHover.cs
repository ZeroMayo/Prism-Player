// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using PrismPlayer.App.Graphics.UserInterface;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneWavySeekBarHover : AXPlayerTestScene
    {
        private ManualInputManager input = null!;
        private WavySeekBar<double> seekBar = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create seek bar", () => Child = input = new ManualInputManager
            {
                RelativeSizeAxes = Axes.Both,
                Child = seekBar = new WavySeekBar<double>
                {
                    Width = 720,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Current = new BindableNumber<double>(0.4) { MinValue = 0, MaxValue = 1 },
                    MarkerLength = { Value = 600 },
                },
            });
        }

        [Test]
        public void TestHoverShowsPointerTimeWithoutSeeking()
        {
            AddStep("hover at one quarter", () => moveToPosition(0.25f));
            AddAssert("shows 2:30", () => seekBar.TooltipText.ToString() == "2:30");
            AddStep("hover at three quarters", () => moveToPosition(0.75f));
            AddAssert("shows 7:30", () => seekBar.TooltipText.ToString() == "7:30");
            AddAssert("playback position is unchanged", () => seekBar.Current.Value == 0.4);
            AddStep("change duration", () => seekBar.MarkerLength.Value = 7200);
            AddAssert("shows hours for long videos", () => seekBar.TooltipText.ToString() == "1:30:00");
            AddStep("clear duration", () => seekBar.MarkerLength.Value = 0);
            AddAssert("unknown duration has no time", () => seekBar.TooltipText.ToString() == string.Empty);
        }

        private void moveToPosition(float position)
            => input.MoveMouseTo(seekBar.ToScreenSpace(new Vector2(seekBar.DrawWidth * position, seekBar.DrawHeight / 2)));
    }
}
