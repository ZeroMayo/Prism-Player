// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Audio;
using osu.Framework.Graphics.Audio;
using osu.Framework.Bindables;

namespace PrismPlayer.App.Audio
{
    /// <summary>Combines playback rate and a semitone shift for an audio track.</summary>
    public sealed class PlaybackAudioAdjustments
    {
        public const int MIN_SEMITONES = -12;
        public const int MAX_SEMITONES = 12;

        private readonly BindableDouble frequency = new BindableDouble(1);
        private readonly BindableDouble tempo = new BindableDouble(1);

        public void Attach(DrawableTrack track)
        {
            track.AddAdjustment(AdjustableProperty.Frequency, frequency);
            track.AddAdjustment(AdjustableProperty.Tempo, tempo);
        }

        public void Update(double speed, bool pitchFollowsSpeed, int semitones)
        {
            (double frequencyRatio, double tempoRatio) = Calculate(speed, pitchFollowsSpeed, semitones);
            frequency.Value = frequencyRatio;
            tempo.Value = tempoRatio;
        }

        public static (double Frequency, double Tempo) Calculate(double speed, bool pitchFollowsSpeed, int semitones)
        {
            if (!double.IsFinite(speed) || speed <= 0)
                speed = 1;

            double shift = Math.Pow(2, Math.Clamp(semitones, MIN_SEMITONES, MAX_SEMITONES) / 12.0);
            double frequency = (pitchFollowsSpeed ? speed : 1) * shift;

            // Frequency also changes the rate. Compensate with tempo to keep the requested speed.
            return (frequency, speed / frequency);
        }
    }
}
