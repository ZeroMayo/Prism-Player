// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable enable

using System;
using System.Collections.Generic;

namespace PrismPlayer.App.Online
{
    public static class VideoChapterNavigation
    {
        private const double restart_threshold = 3;
        private const double seek_tolerance = 0.05;

        /// <summary>
        /// Finds a chapter start in seconds. Going backward restarts the current chapter if playback
        /// is more than three seconds into it, and otherwise selects the previous chapter.
        /// Chapters must be in playback order.
        /// </summary>
        public static double? FindTarget(IReadOnlyList<VideoChapter> chapters, double position, double duration, bool forward)
        {
            if (!double.IsFinite(position) || !double.IsFinite(duration) || duration <= 0)
                return null;

            double? current = null;
            double? previous = null;

            foreach (VideoChapter chapter in chapters)
            {
                double start = chapter.Start;
                if (!double.IsFinite(start) || start < 0 || start >= duration)
                    continue;

                if (start > position + seek_tolerance)
                    return forward ? start : current.HasValue && position - current.Value > restart_threshold ? current : previous ?? current;

                previous = current;
                current = start;
            }

            if (forward)
                return null;

            return current.HasValue && position - current.Value > restart_threshold ? current : previous ?? current;
        }
    }
}
