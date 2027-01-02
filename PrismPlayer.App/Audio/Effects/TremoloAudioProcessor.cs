using System;

namespace PrismPlayer.App.Audio.Effects
{
    /// <summary>Applies sinusoidal amplitude modulation to interleaved audio frames.</summary>
    internal sealed class TremoloAudioProcessor
    {
        private double phase;

        public void Reset() => phase = 0;

        public void Process(float[] samples, int count, int channels, int sampleRate, float rateHz, float depth)
        {
            if (channels <= 0 || sampleRate <= 0 || count < 0 || count > samples.Length)
                return;

            double increment = Math.Clamp(rateHz, 0.1f, 20f) / sampleRate;
            depth = Math.Clamp(depth, 0f, 1f);

            for (int frame = 0; frame + channels <= count; frame += channels)
            {
                float gain = 1f - depth * (1f - (float)Math.Cos(phase * 2 * Math.PI)) * 0.5f;

                for (int channel = 0; channel < channels; channel++)
                    samples[frame + channel] *= gain;

                phase += increment;
                phase -= Math.Floor(phase);
            }
        }
    }
}
