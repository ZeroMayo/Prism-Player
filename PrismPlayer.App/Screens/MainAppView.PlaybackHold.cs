// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using PrismPlayer.App.Graphics.Videos;
using PrismPlayer.App.Input;
using osu.Framework.Configuration;
using osu.Framework;

namespace PrismPlayer.App.Screens
{
    public partial class MainAppView
    {
        private readonly PlaybackHold playbackHold = new PlaybackHold();
        private YouTubeVideoPlayer holdPlayer;
        private YouTubeVideoPlayer boostedPlayer;
        private PlaybackHoldIndicator playbackHoldIndicator;
        private WindowMode windowModeBeforeFullscreen = WindowMode.Windowed;

        private void configurePlaybackHold(YouTubeVideoPlayer player)
        {
            var input = player.HoldInput;
            input.CanInteract = () => currentVideoSource == player && canInteractWithVideo();
            input.Pressed = () => beginPlaybackHold(PlaybackHoldSource.Video);
            input.Released = () => endPlaybackHold(PlaybackHoldSource.Video);
            input.Clicked = togglePlaybackFromHold;
            input.DesktopDoubleTapped = toggleVideoFullscreen;
            input.DoubleTapped = forward =>
            {
                if (forward)
                    player.FastForward10Sec();
                else
                    player.FastRewind10Sec();
            };
        }

        private void toggleVideoFullscreen()
        {
            if (!RuntimeInfo.IsDesktop)
                return;
             
            if (windowMode.Value == WindowMode.Fullscreen)
                windowMode.Value = windowModeBeforeFullscreen;
            else
            {
                windowModeBeforeFullscreen = windowMode.Value;
                windowMode.Value = WindowMode.Fullscreen;
            }
        }

        private bool canInteractWithVideo() =>
            currentVideoSource?.IsPlaybackAvailable == true && !isAnyOverlayOpen.Value && game.IsActive.Value;

        private bool beginPlaybackHold(PlaybackHoldSource source)
        {
            if (currentVideoSource?.IsPlaybackAvailable != true || !game.IsActive.Value)
                return false;

            if (!playbackHold.Begin(source, Time.Current, currentVideoSource.IsPlaying()))
                return false;

            holdPlayer = currentVideoSource;
            return true;
        }

        private bool endPlaybackHold(PlaybackHoldSource source)
        {
            bool shortPress = playbackHold.End(source, Time.Current);
            updateBoostedPlayer();
            return shortPress && holdPlayer == currentVideoSource && !playbackHold.IsBoosting;
        }

        private void updatePlaybackHold()
        {
            if (!game.IsActive.Value || holdPlayer != currentVideoSource ||
                (playbackHold.IsBoosting && holdPlayer?.IsPlaying() != true))
            {
                cancelPlaybackHold();
                return;
            }

            playbackHold.Update(Time.Current);
            updateBoostedPlayer();
        }

        private void updateBoostedPlayer()
        {
            YouTubeVideoPlayer desired = playbackHold.IsBoosting && holdPlayer?.IsPlaybackAvailable == true && holdPlayer.IsPlaying()
                ? holdPlayer
                : null;
            if (desired == boostedPlayer)
                return;

            if (boostedPlayer?.IsPlaybackAvailable == true)
                boostedPlayer.SetTemporaryPlaybackSpeed(null);

            boostedPlayer = desired;
            boostedPlayer?.SetTemporaryPlaybackSpeed(2);
            playbackHoldIndicator?.SetActive(boostedPlayer != null);
        }

        private void cancelPlaybackHold()
        {
            playbackHold.Cancel();
            updateBoostedPlayer();
            holdPlayer = null;
        }

        private void togglePlaybackFromHold()
        {
            if (currentVideoSource == null || holdPlayer != currentVideoSource)
                return;

            if (currentVideoSource.IsPlaying())
                currentVideoSource.Pause(true);
            else
                currentVideoSource.Play(true);

            showControls();
        }
    }
}
