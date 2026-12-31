// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;

namespace PrismPlayer.App.Overlays.Volume
{
    public sealed class VolumeMuteController : IDisposable
    {
        private readonly Bindable<double> volume;
        private readonly Bindable<bool> isMuted;
        private double previousVolume = 1;

        public VolumeMuteController(Bindable<double> volume, Bindable<bool> isMuted)
        {
            this.volume = volume;
            this.isMuted = isMuted;
            onVolumeChanged(volume.Value);
            volume.ValueChanged += volumeChanged;
            isMuted.ValueChanged += muteChanged;
        }

        public void Toggle() => isMuted.Value = !isMuted.Value;

        private void volumeChanged(ValueChangedEvent<double> e) => onVolumeChanged(e.NewValue);

        private void onVolumeChanged(double value)
        {
            if (value > 0)
                previousVolume = value;

            isMuted.Value = value <= 0;
        }

        private void muteChanged(ValueChangedEvent<bool> e)
        {
            if (e.NewValue && volume.Value > 0)
                volume.Value = 0;
            else if (!e.NewValue && volume.Value <= 0)
                volume.Value = previousVolume;
        }

        public void Dispose()
        {
            volume.ValueChanged -= volumeChanged;
            isMuted.ValueChanged -= muteChanged;
        }
    }
}
