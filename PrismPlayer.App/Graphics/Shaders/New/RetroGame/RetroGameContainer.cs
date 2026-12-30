// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics;

namespace PrismPlayer.App.Graphics.Shaders.New.RetroGame
{
    /// <summary>
    /// Recreates a pixelated 16-bit game display with ordered colour dithering.
    /// </summary>
    public partial class RetroGameContainer : VideoNewShaderContainer
    {
        protected override string FragmentShader => "RetroGame";
        public override ShaderType Type => ShaderType.RetroGame;
        protected override DrawNode CreateShaderDrawNode() => new RetroGameDrawNode(this, SharedData);

        public const int MinPixelSize = 1;
        public const int MaxPixelSize = 12;
        private int pixelSize = 4;

        /// <summary>
        /// Size of a virtual pixel in framebuffer pixels.
        /// </summary>
        public int PixelSize
        {
            get => pixelSize;
            set
            {
                int clamped = Math.Clamp(value, MinPixelSize, MaxPixelSize);
                if (pixelSize == clamped)
                    return;

                pixelSize = clamped;
                Invalidate(Invalidation.DrawNode);
            }
        }
    }
}
