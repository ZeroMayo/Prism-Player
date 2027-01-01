// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;

namespace PrismPlayer.App.Input
{
    public enum PlaybackHoldSource
    {
        Space,
        Video,
    }

    /// <summary>
    /// Tracks independent presses so releasing one input does not cancel another held input.
    /// Times are in milliseconds.
    /// </summary>
    public class PlaybackHold
    {
        public const double Threshold = 500;

        private readonly Dictionary<PlaybackHoldSource, (double Start, bool CanBoost, bool Held)> presses = new();

        public bool IsBoosting
        {
            get
            {
                foreach (var press in presses.Values)
                {
                    if (press.Held && press.CanBoost)
                        return true;
                }

                return false;
            }
        }

        public bool Begin(PlaybackHoldSource source, double time, bool canBoost)
        {
            return presses.TryAdd(source, (time, canBoost, false));
        }

        public void Update(double time)
        {
            updatePress(PlaybackHoldSource.Space, time);
            updatePress(PlaybackHoldSource.Video, time);
        }

        private void updatePress(PlaybackHoldSource source, double time)
        {
            if (presses.TryGetValue(source, out var press) && !press.Held && time - press.Start >= Threshold)
                presses[source] = (press.Start, press.CanBoost, true);
        }

        /// <summary>
        /// Returns whether the release was a short press.
        /// </summary>
        public bool End(PlaybackHoldSource source, double time)
        {
            if (!presses.Remove(source, out var press))
                return false;

            return !press.Held && time - press.Start < Threshold;
        }

        public void Cancel() => presses.Clear();
    }
}
