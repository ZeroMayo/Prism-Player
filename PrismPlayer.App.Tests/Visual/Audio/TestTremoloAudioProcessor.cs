using NUnit.Framework;
using PrismPlayer.App.Audio.Effects;

namespace PrismPlayer.App.Tests.Visual.Audio
{
    [TestFixture]
    public class TestTremoloAudioProcessor
    {
        [Test]
        public void TestDepthAndStereoModulation()
        {
            float[] samples = { 1, -1, 1, -1, 1, -1, 1, -1 };
            new TremoloAudioProcessor().Process(samples, samples.Length, 2, 4, 1, 1);
            Assert.That(samples, Is.EqualTo(new[] { 1f, -1f, 0.5f, -0.5f, 0f, 0f, 0.5f, -0.5f }).Within(0.00001f));
        }

        [Test]
        public void TestPhaseContinuesAcrossBuffersAndResets()
        {
            var processor = new TremoloAudioProcessor();
            float[] first = { 1, 1 };
            float[] second = { 1, 1, 1, 1 };
            processor.Process(first, 2, 2, 4, 1, 1);
            processor.Process(second, 4, 2, 4, 1, 1);
            Assert.That(second, Is.EqualTo(new[] { 0.5f, 0.5f, 0f, 0f }).Within(0.00001f));
            processor.Reset();
            processor.Process(first, 2, 2, 4, 1, 1);
            Assert.That(first, Is.EqualTo(new[] { 1f, 1f }).Within(0.00001f));
        }

        [Test]
        public void TestZeroDepthIsTransparent()
        {
            float[] samples = { 0.3f, -0.7f, 1f };
            new TremoloAudioProcessor().Process(samples, 3, 1, 44100, 5, 0);
            Assert.That(samples, Is.EqualTo(new[] { 0.3f, -0.7f, 1f }));
        }
    }
}
