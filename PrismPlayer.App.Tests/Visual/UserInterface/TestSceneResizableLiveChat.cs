// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK;
using osuTK.Input;
using PrismPlayer.App.Config;
using PrismPlayer.App.Graphics.UserInterface.LiveChat;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneResizableLiveChat : AXPlayerTestScene
    {
        [Resolved]
        private AXPlayerConfigManager config { get; set; } = null!;

        [Test]
        public void TestResizeAndViewportLimits()
        {
            ManualInputManager input = null!;
            Container area = null!;
            ResizableLiveChatContainer chat = null!;
            Vector2 pointer = default;
            Vector2 resized = default;

            AddStep("create chat panel", () =>
            {
                config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayWidth).Value = 320;
                config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayHeight).Value = 300;
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = area = new Container
                    {
                        Size = new Vector2(700, 500),
                        Child = chat = new ResizableLiveChatContainer(new Container { RelativeSizeAxes = Axes.Both }, config)
                        {
                            Anchor = Anchor.BottomRight,
                            Origin = Anchor.BottomRight,
                            Margin = new MarginPadding { Right = 16, Bottom = 20 },
                        },
                    },
                };
            });
            AddUntilStep("default size is applied", () => chat.Size == new Vector2(320, 300));
            AddStep("grab resize handle", () =>
            {
                pointer = chat.Handle.ScreenSpaceDrawQuad.Centre;
                input.MoveMouseTo(pointer);
                input.PressButton(MouseButton.Left);
            });
            AddStep("start dragging", () => input.MoveMouseTo(pointer - new Vector2(12, 12)));
            AddStep("enlarge panel", () => input.MoveMouseTo(pointer - new Vector2(80, 50)));
            AddStep("release handle", () =>
            {
                input.ReleaseButton(MouseButton.Left);
                resized = chat.Size;
            });
            AddAssert("panel grew and size was saved", () => resized.X > 320 && resized.Y > 300 &&
                config.Get<int>(AXPlayerSetting.LiveChatOverlayWidth) == (int)resized.X &&
                config.Get<int>(AXPlayerSetting.LiveChatOverlayHeight) == (int)resized.Y);
            AddAssert("content scale increased", () => ResizableLiveChatContainer.CalculateFontScale(resized) > 1);
            AddStep("shrink available area", () => area.Size = new Vector2(250, 220));
            AddUntilStep("panel fits the available area", () => chat.Size.X <= 218 && chat.Size.Y <= 184);
            AddStep("restore available area", () => area.Size = new Vector2(700, 500));
            AddUntilStep("saved size is restored", () => chat.Size == resized);
            AddStep("reset saved size", () =>
            {
                config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayWidth).Value = 320;
                config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayHeight).Value = 300;
            });
        }

        [Test]
        public void TestFontScale()
        {
            AddAssert("default size uses normal text", () => ResizableLiveChatContainer.CalculateFontScale(new Vector2(320, 300)) == 1);
            AddAssert("smaller panels use smaller text", () => ResizableLiveChatContainer.CalculateFontScale(new Vector2(200, 160)) < 1);
            AddAssert("larger panels use larger text", () => ResizableLiveChatContainer.CalculateFontScale(new Vector2(600, 500)) > 1);
            AddAssert("text keeps growing up to the size limit", () =>
                ResizableLiveChatContainer.CalculateFontScale(new Vector2(800, 700)) > ResizableLiveChatContainer.CalculateFontScale(new Vector2(600, 500)));
        }

        [Test]
        public void TestTransparency()
        {
            ResizableLiveChatContainer chat = null!;
            AddStep("create chat panel", () =>
            {
                config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 0;
                Child = chat = new ResizableLiveChatContainer(new Container { RelativeSizeAxes = Axes.Both }, config);
            });
            AddAssert("chat starts opaque", () => chat.ContentOpacity == 1);
            AddStep("set transparency", () => config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 0.5f);
            AddAssert("content becomes translucent", () => chat.ContentOpacity == 0.5f);
            AddAssert("panel animation alpha is unchanged", () => chat.Alpha == 1);
            AddStep("set full transparency", () => config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 1);
            AddAssert("content becomes fully transparent", () => chat.ContentOpacity == 0);
            AddStep("exceed maximum transparency", () => config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 2);
            AddAssert("transparency is limited", () => chat.ContentOpacity == 0);
            AddStep("reset transparency", () => config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 0);
        }

        [Test]
        public void TestInWindowTransparencyBar()
        {
            ManualInputManager input = null!;
            ResizableLiveChatContainer chat = null!;
            AddStep("create chat with transparency bar", () =>
            {
                config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 0;
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = chat = new ResizableLiveChatContainer(new Container { RelativeSizeAxes = Axes.Both }, config),
                };
            });
            AddUntilStep("bar is loaded", () => chat.TransparencyControl.IsLoaded);
            AddStep("click the middle of the bar", () =>
            {
                input.MoveMouseTo(chat.TransparencyControl);
                input.Click(MouseButton.Left);
            });
            AddUntilStep("bar changes the saved transparency", () =>
                config.Get<float>(AXPlayerSetting.LiveChatOverlayTransparency) is > 0.4f and < 0.6f);
            AddAssert("content follows the bar", () =>
                System.Math.Abs(chat.ContentOpacity + config.Get<float>(AXPlayerSetting.LiveChatOverlayTransparency) - 1) < 0.001f);
            AddStep("change transparency in settings", () => config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 0.75f);
            AddAssert("bar follows settings", () => chat.TransparencyControl.Current.Value == 0.75f);
            AddStep("reset transparency", () => config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency).Value = 0);
        }
    }
}
