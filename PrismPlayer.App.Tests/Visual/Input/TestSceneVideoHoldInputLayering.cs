// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using PrismPlayer.App.Graphics.Containers;
using PrismPlayer.App.Graphics.UserInterface;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK;
using osuTK.Input;

namespace PrismPlayer.App.Tests.Visual.Input
{
    [TestFixture]
    public partial class TestSceneVideoHoldInputLayering : AXPlayerTestScene
    {
        private ManualInputManager input = null!;
        private VideoHoldInput hold = null!;
        private IconButton chat = null!;
        private int chatClicks;
        private int holdPresses;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create video and chat controls", () =>
            {
                chatClicks = holdPresses = 0;
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            hold = new VideoHoldInput
                            {
                                RelativeSizeAxes = Axes.Both,
                                CanInteract = () => true,
                                Pressed = () => holdPresses++,
                                IsInputBlockedAt = position => chat != null && chat.IsPresent && chat.ReceivePositionalInputAt(position),
                                EnableDoubleTap = false,
                            },
                            chat = new IconButton
                            {
                                Anchor = Anchor.BottomRight,
                                Origin = Anchor.BottomRight,
                                Size = new Vector2(40),
                                Action = () => chatClicks++,
                            },
                        },
                    },
                };
            });
        }

        [Test]
        public void TestChatButtonReceivesInputFirst()
        {
            AddStep("move to chat button", () => input.MoveMouseTo(chat));
            AddStep("click chat button", () => input.Click(MouseButton.Left));
            AddAssert("video hold does not receive press", () => holdPresses == 0);
            AddAssert("chat receives click", () => chatClicks == 1);
        }

        [Test]
        public void TestVideoSurfaceStillReceivesInput()
        {
            AddStep("move to video centre", () => input.MoveMouseTo(hold));
            AddStep("press video surface", () => input.Click(MouseButton.Left));
            AddAssert("video receives press without chat click", () => holdPresses == 1 && chatClicks == 0);
        }
    }
}
