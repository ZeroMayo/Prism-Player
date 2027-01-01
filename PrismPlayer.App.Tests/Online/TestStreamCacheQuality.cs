// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable enable

using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NUnit.Framework;
using PrismPlayer.App.Online;
using osu.Framework.Testing;

namespace PrismPlayer.App.Tests.Online
{
    [TestFixture]
    public class TestStreamCacheQuality
    {
        [Test]
        public void TestMatchingQualityRequiresTheSameFile()
        {
            var quality = new StreamCacheQuality("avc1", "Mp4", 2_000_000, null, "1080p60", 60);
            string path = Path.Combine("files", "hash");

            Assert.That(quality.Matches(path, quality with { }, "hash"), Is.True);
            Assert.That(quality.Matches(path, quality, "other-hash"), Is.False);
            Assert.That(quality.Matches(path, quality with { Resolution = "720p" }, "hash"), Is.False);
            Assert.That(quality.Matches(path, quality with { Framerate = 30 }, "hash"), Is.False);
            Assert.That(quality.Matches(path, quality with { Codec = "vp9" }, "hash"), Is.False);
        }

        [Test]
        public void TestAudioQualitySurvivesSerializationAndDetectsChanges()
        {
            var quality = new StreamCacheQuality("opus", "WebM", 160_000, "ko", null, 0);
            var restored = JsonSerializer.Deserialize<StreamCacheQuality>(JsonSerializer.Serialize(quality))!;

            Assert.That(restored.Matches("hash", quality, "hash"), Is.True);
            Assert.That(restored.Matches("hash", quality with { Bitrate = 128_000 }, "hash"), Is.False);
            Assert.That(restored.Matches("hash", quality with { Language = "en" }, "hash"), Is.False);
            Assert.That(restored.Matches("hash", quality with { Codec = "mp4a" }, "hash"), Is.False);
        }

        [Test]
        [NonParallelizable]
        public async Task TestStoredQualityIsBoundToMedia()
        {
            using var storage = new TemporaryNativeStorage("stream-quality-test");
            MediaCache.Reset();
            try
            {
                MediaCache.Initialise(storage);
                var quality = new StreamCacheQuality("vp9", "WebM", 2_000_000, null, "1080p", 30);
                string source = storage.GetFullPath("video.webm");
                await File.WriteAllTextAsync(source, "video contents");
                string? mediaPath = await MediaCache.StoreAsync(MediaCacheKind.VideoStream, "video", source);
                Assert.That(mediaPath, Is.Not.Null);
                await StreamCacheQualityStore.StoreAsync(MediaCacheKind.VideoStreamQuality, "video", mediaPath!, quality);

                Assert.That(StreamCacheQualityStore.Matches(MediaCacheKind.VideoStreamQuality, "video", mediaPath!, quality), Is.True);
                Assert.That(StreamCacheQualityStore.Matches(MediaCacheKind.VideoStreamQuality, "video", mediaPath!, quality with { Resolution = "720p" }), Is.False);
                Assert.That(StreamCacheQualityStore.Matches(MediaCacheKind.VideoStreamQuality, "video", "another-hash", quality), Is.False);
                Assert.That(StreamCacheQualityStore.Matches(MediaCacheKind.AudioStreamQuality, "video", mediaPath!, quality), Is.False);
            }
            finally
            {
                MediaCache.Reset();
            }
        }
    }
}
