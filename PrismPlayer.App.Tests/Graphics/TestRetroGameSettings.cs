// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Testing;
using PrismPlayer.App.Config;

namespace PrismPlayer.App.Tests.Graphics
{
    [TestFixture]
    public class TestRetroGameSettings
    {
        [Test]
        public void TestPixelSizeIsAnIntegerSetting()
        {
            using var storage = new TemporaryNativeStorage(@"retro-game-settings-test");
            using var config = new AXPlayerConfigManager(storage);

            var pixelSize = config.GetBindable<int>(AXPlayerSetting.VideoRetroGamePixelSize);
            Assert.That(pixelSize.Value, Is.EqualTo(4));
            pixelSize.Value = 8;
            Assert.That(config.Get<int>(AXPlayerSetting.VideoRetroGamePixelSize), Is.EqualTo(8));
            pixelSize.Value = 20;
            Assert.That(pixelSize.Value, Is.EqualTo(12));
            Assert.That(config.GetBindable<bool>(AXPlayerSetting.VideoRetroGameEffectEnabled).Value, Is.False);
        }
    }
}
