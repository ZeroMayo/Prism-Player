// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace PrismPlayer.App.Graphics.UserInterface
{
    /// <summary>
    /// Draws expanding circles clipped by the ripple shader.
    /// </summary>
    public partial class RippleLayer : Container
    {
        private double lastMouseDownTime = double.NegativeInfinity;

        public RippleLayer()
        {
            RelativeSizeAxes = Axes.Both;
            BypassAutoSizeAxes = Axes.Both;
            Depth = float.MinValue;
        }

        public void Play(MouseDownEvent e)
        {
            if (e.Button != MouseButton.Left || lastMouseDownTime == Time.Current)
                return;

            lastMouseDownTime = Time.Current;
            Play(e.ScreenSpaceMousePosition);
        }

        public void Play(Vector2 screenSpacePosition)
        {
            Vector2 position = ToLocalSpace(screenSpacePosition);
            position = new Vector2(Math.Clamp(position.X, 0, DrawWidth), Math.Clamp(position.Y, 0, DrawHeight));
            float radius = new Vector2(Math.Max(position.X, DrawWidth - position.X),
                Math.Max(position.Y, DrawHeight - position.Y)).Length;

            if (radius <= 0)
                return;

            var circle = new RippleDrawable(position, radius) { Alpha = 0.22f, Colour = Color4.White };
            Add(circle);
            circle.TransformTo(nameof(RippleDrawable.Progress), 1f, 450, Easing.OutExpo);
            circle.FadeOut(500, Easing.OutExpo).Expire();
        }
    }
}
