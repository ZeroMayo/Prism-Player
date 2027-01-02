// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Testing;
using PrismPlayer.App.Config;
using PrismPlayer.App.Graphics.UserInterface.LiveChat;
using PrismPlayer.App.Online;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneAutoTranslateLiveChats : AXPlayerTestScene
    {
        [Resolved]
        private AXPlayerConfigManager config { get; set; } = null!;

        [Test]
        public void TestToggleTranslation()
        {
            LiveChatMessageDisplay display = null!;
            int requests = 0;
            AddStep("create untranslated chat", () =>
            {
                config.GetBindable<bool>(AXPlayerSetting.AutoTranslateLiveChats).Value = false;
                Add(display = new LiveChatMessageDisplay(new LiveChatReplayMessage
                {
                    Kind = LiveChatReplayMessageKind.Text,
                    Text = "Hello",
                })
                {
                    Width = 400,
                    TranslationOverride = (_, _) =>
                    {
                        requests++;
                        return Task.FromResult("안녕하세요");
                    },
                });
            });
            AddUntilStep("chat is loaded", () => display.IsLoaded);
            AddAssert("no request while disabled", () => requests == 0);
            AddStep("enable automatic translation", () => config.GetBindable<bool>(AXPlayerSetting.AutoTranslateLiveChats).Value = true);
            AddUntilStep("translation appears", () => display.TranslatedMessage == "안녕하세요");
            AddAssert("original is preserved", () => display.Message.Text == "Hello");
            AddStep("disable automatic translation", () => config.GetBindable<bool>(AXPlayerSetting.AutoTranslateLiveChats).Value = false);
            AddUntilStep("translation is removed", () => display.TranslatedMessage == null);
        }
    }
}
