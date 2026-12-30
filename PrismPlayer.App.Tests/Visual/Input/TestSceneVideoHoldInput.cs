// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using PrismPlayer.App.Graphics.Containers;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Framework.Testing;
using osuTK;
using osuTK.Input;

namespace PrismPlayer.App.Tests.Visual.Input
{
    [TestFixture]
    public partial class TestSceneVideoHoldInput : AXPlayerTestScene
    {
        private TestableVideoHoldInput input = null!;
        private bool enabled;
        private bool shortPress;
        private int presses;
        private int clicks;
        private int doubleTaps;
        private int desktopDoubleTaps;
        private bool? seekForward;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create video surface", () =>
            {
                enabled = true;
                shortPress = true;
                presses = clicks = doubleTaps = desktopDoubleTaps = 0;
                seekForward = null;
                Child = input = new TestableVideoHoldInput
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(320, 180),
                    CanInteract = () => enabled,
                    Pressed = () => presses++,
                    Released = () => shortPress,
                    Clicked = () => clicks++,
                    EnableDoubleTap = true,
                    IsDesktop = false,
                    DesktopDoubleTapped = () => desktopDoubleTaps++,
                    DoubleTapped = forward =>
                    {
                        doubleTaps++;
                        seekForward = forward;
                    },
                    Child = new Box { RelativeSizeAxes = Axes.Both },
                };
            });
        }

        [Test]
        public void TestShortPress()
        {
            AddStep("press and release", () => input.SimulatePress());
            AddWaitStep("wait for double tap window", 30);
            AddAssert("click invoked", () => presses == 1 && clicks == 1);
        }

        [Test]
        public void TestHeldPressDoesNotClick()
        {
            AddStep("mark as held", () => shortPress = false);
            AddStep("press and release", () => input.SimulatePress());
            AddAssert("no click after hold", () => presses == 1 && clicks == 0);
        }

        [TestCase(0, 600, false)]
        [TestCase(199, 600, false)]
        [TestCase(300, 600, null)]
        [TestCase(401, 600, true)]
        [TestCase(600, 600, true)]
        [TestCase(50, 150, null)]
        [TestCase(0, 0, null)]
        public void TestSeekAreas(double x, double width, bool? expected)
        {
            AddAssert("seek direction matches video area", () => VideoHoldInput.GetSeekDirection(x, width) == expected);
        }

        [Test]
        public void TestDoubleTapCancelsSingleTap()
        {
            AddStep("tap right side twice", () =>
            {
                input.SimulatePress();
                input.SimulateDoubleTap();
            });
            AddWaitStep("wait for double tap window", 30);
            AddAssert("only forward seek invoked", () => doubleTaps == 1 && seekForward == true && clicks == 0);
        }

        [Test]
        public void TestDesktopDoubleClickUsesFullscreenAction()
        {
            AddStep("create desktop surface", () =>
            {
                Child = input = new TestableVideoHoldInput
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(320, 180),
                    IsDesktop = true,
                    CanInteract = () => enabled,
                    Pressed = () => presses++,
                    Released = () => shortPress,
                    Clicked = () => clicks++,
                    DesktopDoubleTapped = () => desktopDoubleTaps++,
                    DoubleTapped = _ => doubleTaps++,
                    Child = new Box { RelativeSizeAxes = Axes.Both },
                };
            });
            AddStep("double click right side", () =>
            {
                input.SimulatePress();
                input.SimulateDoubleTap();
            });
            AddWaitStep("wait for double click window", 30);
            AddAssert("fullscreen action only", () => desktopDoubleTaps == 1 && doubleTaps == 0 && clicks == 0);
        }

        private partial class TestableVideoHoldInput : VideoHoldInput
        {
            public void SimulatePress()
            {
                OnMouseDown(new MouseDownEvent(new InputState(), MouseButton.Left));
                OnMouseUp(new MouseUpEvent(new InputState(), MouseButton.Left));
                OnClick(new ClickEvent(new InputState(), MouseButton.Left));
            }

            public void SimulateDoubleTap()
            {
                var state = new InputState();
                state.Mouse.Position = ToScreenSpace(new Vector2(DrawWidth - 10, DrawHeight / 2));
                OnMouseDown(new MouseDownEvent(state, MouseButton.Left));
                OnMouseUp(new MouseUpEvent(state, MouseButton.Left));
                OnDoubleClick(new DoubleClickEvent(state, MouseButton.Left));
            }
        }
    }
}
