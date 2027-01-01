// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using PrismPlayer.App.Online;
using NUnit.Framework;

namespace PrismPlayer.App.Tests.Online
{
    [TestFixture]
    public class TestVideoChapterNavigation
    {
        private static readonly VideoChapter[] chapters =
        {
            new VideoChapter { Start = 0 },
            new VideoChapter { Start = 30 },
            new VideoChapter { Start = 60 },
        };

        [TestCase(0, true, 30)]
        [TestCase(29, true, 30)]
        [TestCase(30, true, 60)]
        [TestCase(30.01, true, 60)]
        [TestCase(35, false, 30)]
        [TestCase(31, false, 0)]
        [TestCase(30, false, 0)]
        [TestCase(1, false, 0)]
        [TestCase(65, false, 60)]
        public void TestFindTarget(double position, bool forward, double expected)
        {
            Assert.That(VideoChapterNavigation.FindTarget(chapters, position, 90, forward), Is.EqualTo(expected));
        }

        [Test]
        public void TestBoundariesAndInvalidChapters()
        {
            Assert.That(VideoChapterNavigation.FindTarget(chapters, 60, 90, true), Is.Null);
            Assert.That(VideoChapterNavigation.FindTarget(chapters, 30, 30, true), Is.Null);
            Assert.That(VideoChapterNavigation.FindTarget(chapters, double.NaN, 90, true), Is.Null);
            Assert.That(VideoChapterNavigation.FindTarget(chapters, 0, 0, true), Is.Null);
            Assert.That(VideoChapterNavigation.FindTarget(System.Array.Empty<VideoChapter>(), 0, 90, false), Is.Null);

            var invalid = new[] { new VideoChapter { Start = -1 }, new VideoChapter { Start = double.NaN }, new VideoChapter { Start = 20 } };
            Assert.That(VideoChapterNavigation.FindTarget(invalid, 0, 90, true), Is.EqualTo(20));
        }
    }
}
