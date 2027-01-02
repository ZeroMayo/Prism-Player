// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PrismPlayer.App.Online;

namespace PrismPlayer.App.Tests.Online
{
    [TestFixture]
    public class TestLiveChatTranslation
    {
        [TestCase(LiveChatReplayMessageKind.Text, true)]
        [TestCase(LiveChatReplayMessageKind.Paid, true)]
        [TestCase(LiveChatReplayMessageKind.Membership, true)]
        [TestCase(LiveChatReplayMessageKind.ViewerEngagement, false)]
        [TestCase(LiveChatReplayMessageKind.Sticker, false)]
        [TestCase(LiveChatReplayMessageKind.Unknown, false)]
        public void TestEligibleMessages(LiveChatReplayMessageKind kind, bool expected)
        {
            Assert.That(LiveChatTranslation.CanTranslate(new LiveChatReplayMessage { Kind = kind, Text = "Hello" }), Is.EqualTo(expected));
            Assert.That(LiveChatTranslation.CanTranslate(new LiveChatReplayMessage { Kind = kind, Text = " " }), Is.False);
        }

        [Test]
        public async Task TestTranslationAndFallback()
        {
            var message = new LiveChatReplayMessage { Kind = LiveChatReplayMessageKind.Text, Text = "Hello" };
            Assert.That(await LiveChatTranslation.TranslateAsync(message, (_, _) => Task.FromResult(" 안녕하세요 "), CancellationToken.None), Is.EqualTo("안녕하세요"));
            Assert.That(await LiveChatTranslation.TranslateAsync(message, (_, _) => Task.FromResult("Hello"), CancellationToken.None), Is.Null);
            Assert.That(await LiveChatTranslation.TranslateAsync(message, (_, _) => Task.FromResult(string.Empty), CancellationToken.None), Is.Null);
        }

        [Test]
        public void TestCanceledRequestDoesNotTranslate()
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            bool called = false;
            var message = new LiveChatReplayMessage { Kind = LiveChatReplayMessageKind.Text, Text = "Hello" };
            Assert.CatchAsync<System.OperationCanceledException>(async () => await LiveChatTranslation.TranslateAsync(message, (_, _) =>
            {
                called = true;
                return Task.FromResult("안녕하세요");
            }, cancellation.Token));
            Assert.That(called, Is.False);
        }
    }
}
