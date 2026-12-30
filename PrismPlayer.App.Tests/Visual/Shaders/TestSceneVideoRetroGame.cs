// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Testing;
using osuTK;
using osuTK.Graphics;
using PrismPlayer.App.Graphics.Shaders.New;
using PrismPlayer.App.Graphics.Shaders.New.RetroGame;

namespace PrismPlayer.App.Tests.Visual.Shaders
{
    [TestFixture]
    public partial class TestSceneVideoRetroGame : AXPlayerTestScene
    {
        private RetroGameContainer effect = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            effect = new RetroGameContainer
            {
                RelativeSizeAxes = Axes.Both,
                Strength = 1,
                Child = createPattern(),
            };

            AddStep("show effect and source", () =>
            {
                Add(new FillFlowContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Direction = FillDirection.Horizontal,
                    AutoSizeAxes = Axes.Both,
                    Spacing = new Vector2(20, 0),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            Size = new Vector2(400, 225),
                            Child = createPattern(),
                        },
                        new Container { Size = new Vector2(400, 225), Child = effect },
                    },
                });
            });

            AddSliderStep("strength", 0f, 1f, 1f, value => effect.Strength = value);
            AddSliderStep("pixel size", RetroGameContainer.MinPixelSize, RetroGameContainer.MaxPixelSize, 4, value => effect.PixelSize = value);
        }

        [Test]
        public void TestPixelSizeAndStrength()
        {
            AddUntilStep("effect loaded", () => effect.IsLoaded);
            AddAssert("correct shader type", () => effect.Type == ShaderType.RetroGame);
            AddStep("set size below minimum", () => effect.PixelSize = 0);
            AddAssert("size clamped to minimum", () => effect.PixelSize == RetroGameContainer.MinPixelSize);
            AddStep("set size above maximum", () => effect.PixelSize = 100);
            AddAssert("size clamped to maximum", () => effect.PixelSize == RetroGameContainer.MaxPixelSize);
            AddStep("disable effect", () => effect.Strength = 0);
            AddAssert("effect disabled", () => effect.Strength == 0);
            AddStep("enable effect", () => effect.Strength = 1);
            AddAssert("effect enabled", () => effect.Strength == 1);
        }

        private static Container createPattern()
        {
            var pattern = new Container { RelativeSizeAxes = Axes.Both };
            pattern.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = ColourInfo.GradientHorizontal(Color4.Blue, Color4.Orange),
            });

            for (int i = 0; i < 12; i++)
            {
                pattern.Add(new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    RelativePositionAxes = Axes.Both,
                    Position = new Vector2(i / 12f, 0.35f),
                    Size = new Vector2(1 / 24f, 0.3f),
                    Colour = Color4.White,
                });
            }

            return pattern;
        }
    }
}
