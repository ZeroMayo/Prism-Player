// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable enable

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using osu.Framework.Logging;
using YoutubeExplode.Videos.Streams;

namespace PrismPlayer.App.Online
{
    /// <summary>Quality of the source stream used to produce a cached file.</summary>
    internal sealed record StreamCacheQuality(string Codec, string Container, double Bitrate, string? Language,
                                              string? Resolution, double Framerate)
    {
        internal static StreamCacheQuality FromAudio(IAudioStreamInfo stream) =>
            new StreamCacheQuality(stream.AudioCodec, stream.Container.ToString(), stream.Bitrate.BitsPerSecond,
                stream.AudioLanguage?.Code, null, 0);

        internal static StreamCacheQuality FromVideo(IVideoStreamInfo stream) =>
            new StreamCacheQuality(stream.VideoCodec, stream.Container.ToString(), stream.Bitrate.BitsPerSecond,
                null, stream.VideoQuality.Label, stream.VideoQuality.Framerate);

        // Bind the quality to the stored content hash so an interrupted or concurrent refresh cannot
        // make metadata for a different file appear valid.
        internal bool Matches(string mediaPath, StreamCacheQuality requested, string recordedMediaHash) =>
            string.Equals(Path.GetFileName(mediaPath), recordedMediaHash, StringComparison.Ordinal) && this == requested;
    }

    internal static class StreamCacheQualityStore
    {
        private sealed record Entry(string MediaHash, StreamCacheQuality Quality);

        internal static bool Matches(MediaCacheKind qualityKind, string id, string mediaPath, StreamCacheQuality requested)
        {
            if (string.IsNullOrEmpty(mediaPath) || !MediaCache.TryGetFile(qualityKind, id, out string metadataPath))
                return false;

            try
            {
                Entry? entry = JsonSerializer.Deserialize<Entry>(File.ReadAllText(metadataPath));
                return entry?.Quality != null && entry.Quality.Matches(mediaPath, requested, entry.MediaHash);
            }
            catch (Exception exception)
            {
                Logger.Error(exception, $"Failed to read stream quality metadata for [{id}].");
                return false;
            }
        }

        internal static async Task StoreAsync(MediaCacheKind qualityKind, string id, string mediaPath, StreamCacheQuality quality)
        {
            if (string.IsNullOrEmpty(mediaPath))
                return;

            byte[] content = JsonSerializer.SerializeToUtf8Bytes(new Entry(Path.GetFileName(mediaPath), quality));
            await MediaCache.StoreAsync(qualityKind, id, content).ConfigureAwait(false);
        }
    }
}
