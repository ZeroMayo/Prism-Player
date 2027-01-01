// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using PrismPlayer.App.Localisation;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;
using PrismPlayer.App.Graphics.Sprites;

namespace PrismPlayer.App.Graphics.Videos
{
    /// <summary>
    /// Displays the temporary playback rate while the viewer holds a playback control.
    /// </summary>
    public partial class PlaybackHoldIndicator : Container
    {
        private bool active;

        public PlaybackHoldIndicator()
        {
            AutoSizeAxes = Axes.Both;
            Alpha = 0;
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colours)
        {
            Child = new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 18,
                BorderThickness = 1,
                BorderColour = Color4.White.Opacity(0.25f),
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourInfo.GradientVertical(colours.Background5.Opacity(0.95f), colours.Background4.Opacity(0.95f)),
                    },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Padding = new MarginPadding { Horizontal = 14, Vertical = 7 },
                        Children = new Drawable[]
                        {
                            new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(20),
                                Icon = MaterialSymbols.Filled.FastForward,
                                Colour = colours.Content2,
                            },
                            new ProjectYomiSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Font = PrismPlayerApp.DefaultFont.With(size: 16, weight: "SemiBold"),
                                Text = AXPlayerStrings.TemporaryPlaybackSpeed,
                                Colour = Color4.White,
                            },
                        },
                    },
                },
            };
        }

        public void SetActive(bool value)
        {
            if (active == value)
                return;

            active = value;
            if (value)
            {
                this.ScaleTo(0.94f).ScaleTo(1, 160, Easing.OutCubic);
                this.FadeIn(120, Easing.OutCubic);
            }
            else
                this.FadeOut(140, Easing.OutCubic);
        }
    }
}
