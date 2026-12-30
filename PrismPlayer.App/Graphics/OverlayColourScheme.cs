// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Localisation;
using PrismPlayer.App.Localisation;

namespace PrismPlayer.App.Graphics
{
    public enum OverlayColourScheme
    {
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourRed))]
        Red,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourOrange))]
        Orange,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourLime))]
        Lime,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourGreen))]
        Green,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourAquamarine))]
        Aquamarine,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourBlue))]
        Blue,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourPurple))]
        Purple,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourPlum))]
        Plum,
        [LocalisableDescription(typeof(AXPlayerStrings), nameof(AXPlayerStrings.OverlayColourPink))]
        Pink,
    }

    public static class OverlayColourSchemeExtensions
    {
        public static int GetHue(this OverlayColourScheme colourScheme)
        {
            // See https://github.com/ppy/osu-web/blob/5a536d217a21582aad999db50a981003d3ad5659/app/helpers.php#L1620-L1628
            switch (colourScheme)
            {
                default:
                    throw new ArgumentOutOfRangeException(nameof(colourScheme));

                case OverlayColourScheme.Red:
                    return 0;

                case OverlayColourScheme.Orange:
                    return 45;

                case OverlayColourScheme.Lime:
                    return 90;

                case OverlayColourScheme.Green:
                    return 125;

                case OverlayColourScheme.Aquamarine:
                    return 160;

                case OverlayColourScheme.Blue:
                    return 200;

                case OverlayColourScheme.Purple:
                    return 255;

                case OverlayColourScheme.Plum:
                    return 320;

                case OverlayColourScheme.Pink:
                    return 333;
            }
        }
    }
}
