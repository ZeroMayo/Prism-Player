// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Framework.Threading;
using osuTK;
using osuTK.Input;

namespace PrismPlayer.App.Graphics.Containers
{
    /// <summary>
    /// Receives presses on the video surface below the playback controls.
    /// </summary>
    public partial class VideoHoldInput : Container
    {
        public Func<bool>? CanInteract { get; set; }
        public Action? Pressed { get; set; }
        public Func<bool>? Released { get; set; }
        public Action? Clicked { get; set; }
        public Action<bool>? DoubleTapped { get; set; }
        public Action? DesktopDoubleTapped { get; set; }
        public Func<Vector2, bool>? IsInputBlockedAt { get; set; }
        public bool EnableDoubleTap { get; init; } = true;
        public bool IsDesktop { get; init; } = RuntimeInfo.IsDesktop;

        private bool pressed;
        private bool shortPress;
        private ScheduledDelegate? pendingClick;

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) =>
            base.ReceivePositionalInputAt(screenSpacePos) && IsInputBlockedAt?.Invoke(screenSpacePos) != true;

        /// <summary>
        /// Returns true for the right seek area, false for the left, and null for the centre.
        /// </summary>
        public static bool? GetSeekDirection(double x, double width)
        {
            if (width <= 0 || x < 0 || x > width)
                return null;

            double sideWidth = Math.Min(200, width / 3);
            if (x < sideWidth)
                return false;
            if (x > width - sideWidth)
                return true;
            return null;
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (e.Button != MouseButton.Left || CanInteract?.Invoke() != true)
                return false;

            // A second press may turn into a hold while the first tap is pending.
            pendingClick?.Cancel();
            pendingClick = null;
            pressed = true;
            shortPress = false;
            Pressed?.Invoke();
            return true;
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            if (e.Button == MouseButton.Left && pressed)
            {
                pressed = false;
                shortPress = Released?.Invoke() == true;
            }

            base.OnMouseUp(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (e.Button != MouseButton.Left)
                return false;

            if (shortPress && CanInteract?.Invoke() == true)
            {
                if (EnableDoubleTap)
                {
                    // Wait for a possible second tap before toggling playback.
                    pendingClick?.Cancel();
                    pendingClick = Scheduler.AddDelayed(() =>
                    {
                        pendingClick = null;
                        if (CanInteract?.Invoke() == true)
                            Clicked?.Invoke();
                    }, 350);
                }
                else
                    Clicked?.Invoke();
            }

            shortPress = false;
            return true;
        }

        protected override bool OnDoubleClick(DoubleClickEvent e)
        {
            if (!EnableDoubleTap || e.Button != MouseButton.Left || CanInteract?.Invoke() != true)
                return false;

            pendingClick?.Cancel();
            pendingClick = null;
            if (IsDesktop)
            {
                DesktopDoubleTapped?.Invoke();
                shortPress = false;
                return true;
            }

            bool? forward = GetSeekDirection(ToLocalSpace(e.ScreenSpaceMousePosition).X, DrawWidth);
            if (forward.HasValue)
                DoubleTapped?.Invoke(forward.Value);
            else
                Clicked?.Invoke();

            shortPress = false;
            return true;
        }
    }
}
