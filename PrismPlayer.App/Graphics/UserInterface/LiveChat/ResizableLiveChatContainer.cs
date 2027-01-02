// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using PrismPlayer.App.Config;
using PrismPlayer.App.Graphics.Sprites;
using PrismPlayer.App.Localisation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;
using osuTK.Graphics;
using osu.Framework.Allocation;

namespace PrismPlayer.App.Graphics.UserInterface.LiveChat
{
    /// <summary>A bottom-right anchored chat panel with a draggable top-left corner.</summary>
    internal partial class ResizableLiveChatContainer : Container
    {
        public static readonly Vector2 DefaultSize = new Vector2(320, 300);
        private static readonly Vector2 minimum_size = new Vector2(200, 160);
        private static readonly Vector2 maximum_size = new Vector2(800, 700);
        private const float footer_height = 36;

        private readonly AXPlayerConfigManager config;
        private readonly Container viewport;
        private readonly ResizeHandle handle;
        private readonly TransparencySlider transparencySlider;
        private readonly Bindable<float> transparency;
        private Vector2 requestedSize;
        private Vector2 lastAvailableSize;
        private Vector2 dragStartSize;
        private Vector2 dragStartPosition;

        internal Drawable Handle => handle;
        internal SliderBar<float> TransparencyControl => transparencySlider;
        internal float ContentOpacity => viewport.Alpha;

        private Box bg;
        private SpriteIcon icon;

        public ResizableLiveChatContainer(Drawable content, AXPlayerConfigManager config)
        {
            this.config = config;
            requestedSize = new Vector2(config.Get<int>(AXPlayerSetting.LiveChatOverlayWidth), config.Get<int>(AXPlayerSetting.LiveChatOverlayHeight));
            transparency = config.GetBindable<float>(AXPlayerSetting.LiveChatOverlayTransparency);

            Children = new Drawable[]
            {
                viewport = new Container
                {
                    Child = content,
                },
                new Container
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = footer_height,
                    Margin = new MarginPadding { Top = 8 },
                    Masking = true,
                    CornerRadius = footer_height / 2,
                    Children = new Drawable[]
                    {
                        bg = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                        },
                        new GridContainer
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            RelativeSizeAxes = Axes.X,
                            Height = footer_height,
                            Margin = new MarginPadding { Top = 4 },
                            ColumnDimensions = new[]
                            {
                                new Dimension(GridSizeMode.AutoSize),
                                new Dimension(),
                            },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    icon = new SpriteIcon
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        X = 7,
                                        Size = new Vector2(18),
                                        Icon = MaterialSymbols.Filled.Eye,
                                        Colour = Color4.White,
                                    },
                                    new Container
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Padding = new MarginPadding { Left = 12, Right = 6, Vertical = 8 },
                                        Child = transparencySlider = new TransparencySlider
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Current = transparency,
                                        },
                                    }
                                },
                            },
                        },
                    },
                },
                handle = new ResizeHandle(this)
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Size = new Vector2(20),
                    CornerRadius = 4,
                    Masking = true,
                },
            };

            transparency.BindValueChanged(value => viewport.Alpha = 1 - value.NewValue, true);
            applySize(requestedSize);
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider overlayColourProvider)
        {
            bg.Colour = overlayColourProvider.Background5;
            icon.Colour = overlayColourProvider.Content2;
            handle.Colour = overlayColourProvider.Content2;
        } 

        protected override void Dispose(bool isDisposing)
        {
            transparency.UnbindAll();
            base.Dispose(isDisposing);
        }

        protected override void Update()
        {
            base.Update();
            if (Parent == null)
                return;

            Vector2 available = new Vector2(Math.Max(1, Parent.DrawWidth - Margin.Right - 16),
                                            Math.Max(1, Parent.DrawHeight - Margin.Bottom - 16));
            if (available != lastAvailableSize)
            {
                lastAvailableSize = available;
                applySize(requestedSize);
            }
        }

        private void applySize(Vector2 size)
        {
            Vector2 available = lastAvailableSize == Vector2.Zero ? maximum_size : lastAvailableSize;
            Vector2 upper = Vector2.ComponentMin(maximum_size, available);
            Vector2 lower = Vector2.ComponentMin(minimum_size, upper);
            Size = Vector2.Clamp(size, lower, upper);

            // Scale the content uniformly, and give it the remaining logical space to reflow text.
            float scale = CalculateFontScale(Size);
            viewport.Size = new Vector2(Size.X, Math.Max(1, Size.Y - (footer_height + 3))) / scale;
            viewport.Scale = new Vector2(scale);
        }

        internal static float CalculateFontScale(Vector2 size)
            => Math.Clamp(MathF.Sqrt(Math.Max(0, size.X * size.Y / (DefaultSize.X * DefaultSize.Y))), 0.55f, 2.5f);

        private void beginResize(Vector2 screenPosition)
        {
            if (Parent == null)
                return;

            dragStartSize = Size;
            dragStartPosition = Parent.ToLocalSpace(screenPosition);
        }

        private void resize(Vector2 screenPosition)
        {
            if (Parent == null)
                return;

            Vector2 delta = dragStartPosition - Parent.ToLocalSpace(screenPosition);
            applySize(dragStartSize + delta);
        }

        private void finishResize()
        {
            requestedSize = Size;
            config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayWidth).Value = (int)MathF.Round(requestedSize.X);
            config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayHeight).Value = (int)MathF.Round(requestedSize.Y);
        }

        private void resetSize()
        {
            applySize(DefaultSize);
            requestedSize = DefaultSize;
            config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayWidth).Value = (int)DefaultSize.X;
            config.GetBindable<int>(AXPlayerSetting.LiveChatOverlayHeight).Value = (int)DefaultSize.Y;
        }

        private partial class TransparencySlider : RoundedSliderBar<float>
        {
            public override LocalisableString TooltipText => AXPlayerStrings.LiveChatTransparency;
        }

        private partial class ResizeHandle : Container, IHasTooltip
        {
            private readonly ResizableLiveChatContainer owner;
            public LocalisableString TooltipText => AXPlayerStrings.ResizeLiveChat;

            public ResizeHandle(ResizableLiveChatContainer owner)
            {
                this.owner = owner;
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Black, Alpha = 0.02f },
                    stroke(7, 11),
                    stroke(11, 7),
                };
            }

            private static Box stroke(float x, float y) => new Box
            {
                Position = new Vector2(x, y),
                Origin = Anchor.Centre,
                Size = new Vector2(10, 1.5f),
                Rotation = -45,
                Colour = Color4.White,
                Alpha = 0.8f,
            };

            protected override bool OnMouseDown(MouseDownEvent e) => true;

            protected override bool OnDragStart(DragStartEvent e)
            {
                owner.beginResize(e.ScreenSpaceMousePosition);
                return true;
            }

            protected override void OnDrag(DragEvent e) => owner.resize(e.ScreenSpaceMousePosition);
            protected override void OnDragEnd(DragEndEvent e) => owner.finishResize();

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                owner.resetSize();
                return true;
            }
        }
    }
}
