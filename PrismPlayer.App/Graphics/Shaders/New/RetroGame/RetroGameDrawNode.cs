// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders.Types;
using osuTK.Graphics;

namespace PrismPlayer.App.Graphics.Shaders.New.RetroGame
{
    public partial class RetroGameContainer
    {
        private class RetroGameDrawNode : ShaderDrawNode<RetroGameContainer>
        {
            private float strength;
            private int pixelSize;
            private IUniformBuffer<RetroGameParameters>? parametersBuffer;

            public RetroGameDrawNode(RetroGameContainer source, BufferedDrawNodeSharedData sharedData)
                : base(source, sharedData)
            {
            }

            public override void ApplyState()
            {
                base.ApplyState();
                strength = Math.Clamp(Source.Strength, 0f, 1f);
                pixelSize = Source.PixelSize;
            }

            protected override void PopulateContents(IRenderer renderer)
            {
                base.PopulateContents(renderer);

                if (strength <= 0f)
                    return;

                parametersBuffer ??= renderer.CreateUniformBuffer<RetroGameParameters>();
                IFrameBuffer current = SharedData.CurrentEffectBuffer;
                IFrameBuffer target = SharedData.GetNextEffectBuffer();
                renderer.SetBlend(BlendingParameters.None);

                using (BindFrameBuffer(target))
                {
                    parametersBuffer.Data = new RetroGameParameters
                    {
                        TexSize = current.Size,
                        Strength = strength,
                        PixelSize = pixelSize,
                    };
                    Shader.BindUniformBlock("m_RetroGameParameters", parametersBuffer);
                    Shader.Bind();
                    renderer.DrawFrameBuffer(current, new RectangleF(0, 0, current.Texture.Width, current.Texture.Height), ColourInfo.SingleColour(Color4.White));
                    Shader.Unbind();
                }
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                parametersBuffer?.Dispose();
            }

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private record struct RetroGameParameters
            {
                public UniformVector2 TexSize;
                public UniformFloat Strength;
                public UniformFloat PixelSize;
            }
        }
    }
}
