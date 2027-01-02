// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using PrismPlayer.App.Audio;
using PrismPlayer.App.Config;
using osu.Framework.Testing;

namespace PrismPlayer.App.Tests.Graphics
{
    [TestFixture]
    public class TestPlaybackAudioAdjustments
    {
        [TestCase(1, false, 12, 2, 0.5)]
        [TestCase(2, false, 0, 1, 2)]
        [TestCase(2, false, -12, 0.5, 4)]
        [TestCase(2, true, 0, 2, 1)]
        [TestCase(2, true, 12, 4, 0.5)]
        public void TestSpeedAndPitchAreCombined(double speed, bool followsSpeed, int semitones, double frequency, double tempo)
        {
            var result = PlaybackAudioAdjustments.Calculate(speed, followsSpeed, semitones);
            Assert.That(result.Frequency, Is.EqualTo(frequency).Within(0.000001));
            Assert.That(result.Tempo, Is.EqualTo(tempo).Within(0.000001));
            Assert.That(result.Frequency * result.Tempo, Is.EqualTo(speed).Within(0.000001));
        }

        [Test]
        public void TestPitchSettingIsClamped()
        {
            using var storage = new TemporaryNativeStorage(@"pitch-shift-test");
            using var config = new AXPlayerConfigManager(storage);
            var pitch = config.GetBindable<int>(AXPlayerSetting.PitchShiftSemitones);
            Assert.That(pitch.Value, Is.Zero);
            pitch.Value = 30;
            Assert.That(pitch.Value, Is.EqualTo(12));
            pitch.Value = -30;
            Assert.That(pitch.Value, Is.EqualTo(-12));
        }

        [Test]
        public void TestInvalidInputs()
        {
            var result = PlaybackAudioAdjustments.Calculate(double.NaN, false, 99);
            Assert.That(result.Frequency, Is.EqualTo(2));
            Assert.That(result.Tempo, Is.EqualTo(0.5));
        }
    }
}
