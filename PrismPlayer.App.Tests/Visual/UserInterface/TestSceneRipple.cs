// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK;
using osuTK.Input;
using PrismPlayer.App.Graphics.UserInterface;
using PrismPlayer.App.Localisation;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneRipple : AXPlayerTestScene
    {
        private ManualInputManager input = null!;
        private ProjectYomiButtonV2 button = null!;
        private RippleLayer ripple = null!;
        private int clicks;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create button", () =>
            {
                clicks = 0;
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = button = new ProjectYomiButtonV2
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(200, 40),
                        Text = AXPlayerStrings.Play,
                        Action = () => clicks++,
                    },
                };
            });
            AddUntilStep("find ripple layer", () => button.ChildrenOfType<RippleLayer>().Any());
            AddStep("capture ripple layer", () => ripple = button.ChildrenOfType<RippleLayer>().Single());
        }

        [Test]
        public void TestPressExpandsAndFades()
        {
            AddStep("move near left edge", () => input.MoveMouseTo(button.ToScreenSpace(new Vector2(12, 20))));
            AddStep("press", () => input.PressButton(MouseButton.Left));
            AddUntilStep("additive ripple expands near pointer", () => ripple.Children.OfType<RippleDrawable>()
                .Any(r => r.RippleOrigin.X < 30 && r.Progress > 0.05f && r.Blending.Equals(BlendingParameters.Additive)));
            AddStep("release", () => input.ReleaseButton(MouseButton.Left));
            AddUntilStep("click is delivered", () => clicks == 1);
            AddUntilStep("ripple expires", () => ripple.Children.Count == 0);
        }

        [Test]
        public void TestDisabledAndRightClickDoNotRipple()
        {
            AddStep("move to button", () => input.MoveMouseTo(button));
            AddStep("right click", () => input.Click(MouseButton.Right));
            AddAssert("no ripple", () => ripple.Children.Count == 0);
            AddStep("disable button", () => button.Enabled.Value = false);
            AddStep("left click", () => input.Click(MouseButton.Left));
            AddAssert("no ripple or click", () => ripple.Children.Count == 0 && clicks == 0);
        }

        [Test]
        public void TestChangingAsymmetricMask()
        {
            Container mask = null!;
            RippleLayer layer = null!;

            AddStep("create rounded mask", () => Child = mask = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(200, 60),
                Masking = true,
                CornerRadius = new CornersInfo(30, 5, 5, 30),
                Child = layer = new RippleLayer(),
            });
            AddUntilStep("mask is loaded", () => layer.IsLoaded);
            AddStep("ripple at the corner", () => layer.Play(mask.ToScreenSpace(new Vector2(5, 5))));
            AddUntilStep("ripple appears", () => layer.Children.Count > 0);
            AddStep("animate corners", () => mask.RoundCornersTo(new CornersInfo(5, 30, 30, 5), 250, Easing.OutQuint));
            AddUntilStep("ripple expires", () => layer.Children.Count == 0);
        }
    }
}
