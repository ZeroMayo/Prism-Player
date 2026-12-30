// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using PrismPlayer.App.Localisation;
using PrismPlayer.App.Graphics;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace PrismPlayer.App.Overlays.OSD
{
    public partial class SpeedChangeToast : Toast
    {
        private readonly SpriteIcon speedIcon;
        private readonly CircularProgress speedProgress;
        private readonly Circle speedCentre;
        private readonly Circle speedTrack;

        public SpeedChangeToast(double newSpeed)
            : base(AXPlayerStrings.PlaybackSpeedWithoutValue, $@"{newSpeed:0.##}x")
        {
            Add(new BufferedContainer
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                Margin = new MarginPadding { Top = 12, Right = 12 },
                Size = new Vector2(42),
                Masking = true,
                Children = new Drawable[]
                {
                    speedTrack = new Circle
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    speedProgress = new CircularProgress
                    {
                        RelativeSizeAxes = Axes.Both,
                        Progress = getSpeedProgress(newSpeed),
                    },
                    speedCentre = new Circle
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.84f),
                    },
                    speedIcon = new SpriteIcon
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(20),
                        Icon = MaterialSymbols.Filled.TachometerAlt,
                    },
                },
            });
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            speedTrack.Colour = colourProvider.Background1;
            speedProgress.Colour = colourProvider.Content2;
            speedCentre.Colour = colourProvider.Background5;
            speedIcon.Colour = colourProvider.Content2;
            ValueSpriteTextContainer.Margin = new MarginPadding { Right = 45 };
        }

        // Give slow and fast playback equal space on either side of normal speed.
        internal static double getSpeedProgress(double speed)
        {
            if (!double.IsFinite(speed))
                return 0.5;

            speed = Math.Clamp(speed, 0.1, 8);
            return speed <= 1
                ? 0.5 * (1 + Math.Log10(speed))
                : 0.5 + 0.5 * Math.Log2(speed) / 3;
        }
    }
}
