// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Primitives;

namespace PrismPlayer.App.Graphics.Shaders
{
    public interface IApplicableToCharacterSize
    {
        RectangleF ComputeCharacterDrawRectangle(RectangleF originalCharacterDrawRectangle);
    }
}
