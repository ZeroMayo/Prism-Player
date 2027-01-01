// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Runtime.InteropServices;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Rendering.Vertices;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shaders.Types;
using osuTK;

namespace PrismPlayer.App.Graphics.UserInterface
{
    /// <summary>
    /// Draws a ripple and the nearest ancestor's rounded mask in a single quad.
    /// </summary>
    internal partial class RippleDrawable : Drawable
    {
        public readonly Vector2 RippleOrigin;
        private readonly float radius;
        private float progress = 0.05f;
        private IShader shader = null!;

        public float Progress
        {
            get => progress;
            set
            {
                if (progress == value)
                    return;

                progress = value;
                Invalidate(Invalidation.DrawNode);
            }
        }

        public RippleDrawable(Vector2 origin, float radius)
        {
            RippleOrigin = origin;
            this.radius = radius;
            RelativeSizeAxes = Axes.Both;
            BypassAutoSizeAxes = Axes.Both;
            Blending = BlendingParameters.Additive;
        }

        [BackgroundDependencyLoader]
        private void load(ShaderManager shaders)
        {
            shader = shaders.Load(VertexShaderDescriptor.TEXTURE_2, "Ripple");
        }

        protected override void Update()
        {
            base.Update();

            // Ancestor size, corners and transforms can change while the ripple is visible.
            Invalidate(Invalidation.DrawNode);
        }

        protected override DrawNode CreateDrawNode() => new RippleDrawNode(this);

        private RippleParameters getParameters()
        {
            Vector2 size = DrawSize;
            var parameters = new RippleParameters
            {
                Geometry = new Vector4(size.X, size.Y, RippleOrigin.X, RippleOrigin.Y),
                MaskGeometry = new Vector4(size.X, size.Y, 0, 0),
                MaskTransform = new Vector4(1, 0, 0, 1),
                Shape = new Vector4(radius * Progress, 2, 0, 0),
            };

            for (CompositeDrawable? parent = Parent; parent != null; parent = parent.Parent)
            {
                if (!parent.Masking)
                    continue;

                // Map ripple-local coordinates into the mask's local space. This also handles
                // scaled or rotated ancestors and masks with a different origin.
                Vector2 offset = parent.ToLocalSpace(ToScreenSpace(Vector2.Zero));
                Vector2 dx = parent.ToLocalSpace(ToScreenSpace(new Vector2(size.X, 0))) - offset;
                Vector2 dy = parent.ToLocalSpace(ToScreenSpace(new Vector2(0, size.Y))) - offset;
                if (size.X > 0)
                    dx /= size.X;
                if (size.Y > 0)
                    dy /= size.Y;

                CornersInfo corners = parent.CornerRadius;
                parameters.MaskTransform = new Vector4(dx.X, dx.Y, dy.X, dy.Y);
                parameters.MaskGeometry = new Vector4(parent.DrawWidth, parent.DrawHeight, offset.X, offset.Y);
                parameters.Corners = new Vector4(corners.TopLeft, corners.TopRight, corners.BottomLeft, corners.BottomRight);
                parameters.Shape = new Vector4(radius * Progress, Math.Max(1, parent.CornerExponent), 0, 0);
                break;
            }

            return parameters;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private record struct RippleParameters
        {
            public UniformVector4 Geometry;
            public UniformVector4 MaskGeometry;
            public UniformVector4 MaskTransform;
            public UniformVector4 Corners;
            public UniformVector4 Shape;
        }

        private class RippleDrawNode : DrawNode
        {
            protected new RippleDrawable Source => (RippleDrawable)base.Source;

            private Quad quad;
            private RippleParameters parameters;
            private IShader shader = null!;
            private IUniformBuffer<RippleParameters>? buffer;
            private IVertexBatch<TexturedVertex2D>? batch;

            public RippleDrawNode(RippleDrawable source)
                : base(source)
            {
            }

            public override void ApplyState()
            {
                base.ApplyState();
                quad = Source.ScreenSpaceDrawQuad;
                parameters = Source.getParameters();
                shader = Source.shader;
            }

            protected override void Draw(IRenderer renderer)
            {
                base.Draw(renderer);

                if (!renderer.BindTexture(renderer.WhitePixel))
                    return;

                batch ??= renderer.CreateQuadBatch<TexturedVertex2D>(1, 2);
                buffer ??= renderer.CreateUniformBuffer<RippleParameters>();
                buffer.Data = parameters;
                shader.Bind();
                shader.BindUniformBlock("m_RippleParameters", buffer);

                var add = batch.AddAction;
                addVertex(quad.BottomLeft, new Vector2(0, 1), DrawColourInfo.Colour.BottomLeft.SRGB.ToPremultiplied());
                addVertex(quad.BottomRight, new Vector2(1, 1), DrawColourInfo.Colour.BottomRight.SRGB.ToPremultiplied());
                addVertex(quad.TopRight, new Vector2(1, 0), DrawColourInfo.Colour.TopRight.SRGB.ToPremultiplied());
                addVertex(quad.TopLeft, Vector2.Zero, DrawColourInfo.Colour.TopLeft.SRGB.ToPremultiplied());
                shader.Unbind();

                void addVertex(Vector2 position, Vector2 uv, PremultipliedColour colour)
                {
                    add(new TexturedVertex2D(renderer)
                    {
                        Position = position,
                        TexturePosition = uv,
                        TextureRect = new Vector4(0, 0, 1, 1),
                        BlendRange = Vector2.Zero,
                        Colour = colour,
                    });
                }
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                buffer?.Dispose();
                batch?.Dispose();
            }
        }
    }
}
