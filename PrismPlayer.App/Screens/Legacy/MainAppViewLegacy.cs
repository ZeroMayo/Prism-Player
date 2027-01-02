// Copyright (c) 2026 BoomboxRapsody <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using DiscordRPC;
using DiscordRPC.Message;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using Humanizer;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Bindables;
using osu.Framework.Configuration;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Graphics.Video;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Platform.Windows;
using osu.Framework.Statistics;
using osu.Framework.Threading;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;
using PaletteNet;
using PrismPlayer.App.Audio;
using PrismPlayer.App.Config;
using PrismPlayer.App.Extensions;
using PrismPlayer.App.Graphics;
using PrismPlayer.App.Graphics.Containers;
using PrismPlayer.App.Graphics.Shaders;
using PrismPlayer.App.Graphics.Sprites;
using PrismPlayer.App.Graphics.Sprites.Odometer;
using PrismPlayer.App.Graphics.UserInterface;
using PrismPlayer.App.Graphics.UserInterface.Legacy;
using PrismPlayer.App.Graphics.UserInterfaceV2;
using PrismPlayer.App.Graphics.UserInterfaceV3;
using PrismPlayer.App.Graphics.Videos;
using PrismPlayer.App.Input;
using PrismPlayer.App.Input.Binding;
using PrismPlayer.App.Localisation;
using PrismPlayer.App.Online;
using PrismPlayer.App.Overlays;
using PrismPlayer.App.Overlays.Containers;
using PrismPlayer.App.Overlays.OSD;
using PrismPlayer.App.Updater;
using PrismPlayer.App.Utils;
using SharpCompress.Archives.Zip;
using SharpCompress.Common;
using SharpCompress.Writers.Zip;
using SixLabors.ImageSharp.PixelFormats;
using YoutubeExplode.Converter;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.ClosedCaptions;
using YoutubeExplode.Videos.Streams;
using static Google.Apis.YouTube.v3.CommentThreadsResource.ListRequest;
using static PrismPlayer.App.Online.DiscordRPCClient;
using static PrismPlayer.App.PrismPlayerApp;
using Container = osu.Framework.Graphics.Containers.Container;
using IconButton = PrismPlayer.App.Graphics.UserInterface.Legacy.IconButton;
using IconButtonWithShadow = PrismPlayer.App.Graphics.UserInterface.Legacy.IconButtonWithShadow;
using Language = PrismPlayer.App.Localisation.Language;
using OverlayContainer = PrismPlayer.App.Graphics.Containers.OverlayContainer;
using VideoMetadataDisplayWithoutProfile = PrismPlayer.App.Graphics.UserInterface.Legacy.VideoMetadataDisplayWithoutProfile;

namespace PrismPlayer.App.Screens.Legacy
{
    public partial class MainAppViewLegacy : AXPlayerScreen, IKeyBindingHandler<GlobalAction>
    {
        private BufferedContainer videoContainer;
        private AdaptiveButton loadBtn, commentSendButton, searchButton, loadPlaylistBtn, loadPlaylistOpenButton, prevVideoButton, nextVideoButton, declineButton, acceptButton;
        private AdaptiveTextBox videoIdBox, commentTextBox, searchTextBox, playlistIdBox;
        private AXPlayerLoadingSpinner spinner;
        private ScheduledDelegate spinnerShow;
        private IdleTracker idleTracker;
        private Container uiContainer;
        private Container uiGradientContainer;
        private OverlayContainer loadVideoContainer, videoDescriptionContainer, commentsContainer, videoInfoExpertOverlay, searchContainer, reportAbuseOverlay, loadPlaylistContainer, unsubscribeDialog, myChannelDialog;
        private SideOverlayContainer playlistOverlay, audioEffectsOverlay;
        private AdaptiveButtonWithShadow loadBtnOverlayShow, settingsOverlayShowBtn, commentOpenButton, searchOpenButton, reportOpenButton, playlistOpenButton, audioEffectsOpenButton;
        private VideoMetadataDisplayWithoutProfile videoMetadataDisplay;
        private VideoMetadataDisplayLegacy videoMetadataDisplayDetails;

        private SettingsContainer settingsContainer;
        private RoundedButtonContainer commentOpenButtonDetails, likeButton;

        private LinkFlowContainer madeByText;

        private YouTubeChannelMetadataDisplay youtubeChannelMetadataDisplay, youtubeChannelMetadataDisplay2;

        private SettingsItemV2 audioLanguageItem, wasapiExperimentalItem;

        private Sample overlayShowSample;
        private Sample overlayHideSample;
        private ProjectYomiButtonV2 reportButton;
        private FormTextBox reportComment;

        private Container overlayFadeContainer;
        private RoundedButtonContainer dislikeButton;

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            // Be sure to dispose the track, otherwise memory will be leaked!
            // This is automatic for DrawableTrack.
            overlayShowSample.Dispose();
            overlayHideSample.Dispose();

            if (audio.IsNotNull())
            {
                audio.OnNewDevice -= onAudioDeviceChanged;
                audio.OnLostDevice -= onAudioDeviceChanged;
            }
        }

        private void onAudioDeviceChanged(string _)
        {
            updateAudioDeviceItems();
        }

        private void updateAudioDeviceItems()
        {
            var deviceItems = new List<string> { string.Empty };
            deviceItems.AddRange(audio.AudioDeviceNames.Select(d => d.Name));

            string preferredDeviceName = audio.AudioDevice.Value;
            if (deviceItems.All(kv => kv != preferredDeviceName))
                deviceItems.Add(preferredDeviceName);

            // The option dropdown for audio device selection lists all audio
            // device names. Dropdowns, however, may not have multiple identical
            // keys. Thus, we remove duplicate audio device names from
            // the dropdown. BASS does not give us a simple mechanism to select
            // specific audio devices in such a case anyways. Such
            // functionality would require involved OS-specific code.
            audioDeviceDropdown.Items = deviceItems
                             // Dropdown doesn't like null items. Somehow we are seeing some arrive here (see https://github.com/ppy/osu/issues/21271)
                             .Where(i => i.IsNotNull())
                             .Distinct()
                             .ToList();
        }

        [Resolved]
        private AudioManager audio { get; set; } = null!;

        private AudioDeviceDropdown audioDeviceDropdown = null!;

        private FormCheckBox? wasapiExperimental;

        private ProjectYomiSpriteText videoLoadingProgress, videoInfoDetails, likeCount, dislikeCount, commentCount, commentsContainerTitle, currentTime, totalTime, playlistName;
        private LinkFlowContainer videoDescription, gameVersion;
        private FillFlowContainer commentContainer, searchResultContainer, playlistItemsView;

        [Resolved]
        private GoogleOAuth2 googleOAuth2 { get; set; } = null!;

        private ReportDropdown reportReason, reportSubReason;

        private BindableNumber<double> videoProgress = new BindableNumber<double>()
        {
            MinValue = 0,
            MaxValue = 1,
        };

        private Bindable<double> windowedPositionX = null!;
        private Bindable<double> windowedPositionY = null!;
        private Bindable<WindowMode> windowMode = null!;
        private Bindable<List<InternalShader>> appliedEffects = new Bindable<List<InternalShader>>();

        private Bindable<bool> resetPlaybackSpeedWhenLoadingAVideo;

        private Bindable<ClosedCaptionLanguage> captionLanguage = null!;
        private bool isControlVisible = true;

        private Bindable<Config.VideoQuality> videoQuality;
        private Bindable<HardwareVideoDecoder> hardwareVideoDecoder;
        private Bindable<Localisation.Language> audioLanguage;
        private Bindable<bool> adjustPitch;
        private Bindable<string> localeBindable = new Bindable<string>();
        private FormButton checkForUpdatesButton, login;
        private ThumbnailContainerBackground thumbnailContainer;
        private ProjectYomiSliderBar<double> seekbar;
        private Bindable<LocalisableString> updateInfomationText;
        private Bindable<bool> updateButtonEnabled, fpsDisplay;
        private Bindable<AspectRatioMethod> aspectRatioMethod;
        private Bindable<DiscordRichPresenceMode> discordRichPresence;

        private UpdaterOverlay updaterOverlay;

        [Resolved]
        private AudioEffectsConfigManager audioEffectsConfig { get; set; } = null!;

        private ProjectYomiTextFlowContainer debugInfo;

        private FormEnumDropdown<GCLatencyMode> latencyModeDropdown;

        private BufferedContainer videoScalingContainer;

        private Box likeButtonBackground, dislikeButtonBackground, likeButtonBackgroundSelected, dislikeButtonBackgroundSelected;
        private FillFlowContainer likeButtonForeground, dislikeButtonForeground;

        private Container userInterfaceContainer;

        private RoundedButton viewChannelButton;
        private RoundedAltButton logoutButton;

        private Bindable<bool> alwaysUseOriginalAudio;

        [Resolved]
        private ProjectYomiColour colours { get; set; } = null!;

        private Bindable<SettingsNote.Data> videoQualityWarning = new Bindable<SettingsNote.Data>();
        private Bindable<SettingsNote.Data> hwAccelNote = new Bindable<SettingsNote.Data>();

        private Bindable<float> scalingBackgroundDim = null!;

        private BufferedContainer idleBackground;

        private SpriteIcon volumeIcon;

        private LinkFlowContainer dislikeCounterCredits, playlistAuthor;

        private Bindable<bool> signedIn;

        private ParallaxContainer thumbnailContainerBase;

        private FastCircle myChannelDialog_bgGradient;

        [Resolved]
        private ShaderManager shaderManager { get; set; } = null!;

        private Bindable<double> videoVolume;

        [Resolved(canBeNull: true)]
        private Online.DiscordRPCClient? discordRPC { get; set; }

        //effects
        private Bindable<bool> reverbEnabled, rotateEnabled, echoEnabled, distortionEnabled, captionEnabled, advancedCaptions, showVideoMetadataOnWindowTitle, smoothPlaybackSpeed;
        private FillFlowContainer reverbSettings, rotateSettings, echoSettings, distortionSettings;

        protected T GetShaderByType<T>() where T : InternalShader, new()
            => shaderManager.LocalInternalShader<T>();

        private Bindable<bool> discordRichPresenceEnabled;
        private Bindable<DiscordPresenceVisibility> discordPresenceVisibility;
        private Bindable<DiscordActivityType> discordPresenceActivityType;
        private Bindable<bool> discordPresenceShowTimestamps;
        private Bindable<bool> discordPresenceShowButtons;
        private Bindable<string> discordPresenceDetails;
        private Bindable<string> discordPresenceState;
        private Bindable<string> discordPresenceButtonLabel;

        private Bindable<SFXType> overlaySFXType;
        private Bindable<bool> playOverlaySFX;

        private Bindable<ProfileImageShape> profileImageShape;

        public void GetProfileImagePalette(Google.Apis.YouTube.v3.Data.Channel channel)
        {
            Task.Run(async () =>
            {
                try
                {
                    byte[] imageBytes = await ChannelThumbnailCache.GetThumbnailAsync(channel.Id, channel.Snippet.Thumbnails.High.Url).ConfigureAwait(false);

                    using SixLabors.ImageSharp.Image<Rgba32> bitmap = SixLabors.ImageSharp.Image.Load<Rgba32>(imageBytes);

                    IBitmapHelper bitmapHelper = new BitmapHelper(bitmap);
                    PaletteBuilder paletteBuilder = new PaletteBuilder();
                    Palette palette = paletteBuilder.Generate(bitmapHelper);
                    int? rgbColor = palette.MutedSwatch?.Rgb;
                    int? rgbTextColor = palette.MutedSwatch?.TitleTextColor;

                    if (rgbColor != null && rgbTextColor != null)
                    {
                        Color4 bgColor = System.Drawing.Color.FromArgb((int)rgbColor);
                        Color4 textColor = System.Drawing.Color.FromArgb((int)rgbTextColor);
                        Schedule(() =>
                        {
                            viewChannelButton.BackgroundColour = bgColor;
                            viewChannelButton.ForegroundColour = textColor;
                        });
                    }
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, $"Failed to generate a palette for channel '{channel.Id}'.");
                }
            }).FireAndForget();
        }

        private PlaybackSpeedContainer playbackSpeedContainer;

        private VideoVolumeControlContainer videoVolumeControlContainer;

        private OdometerTextTicker volumeText;
        private OdometerTextTicker speedText;

        private Bindable<Language> uiLanguage;

        private Bindable<double> masterVolume;

        [BackgroundDependencyLoader]
        private void load(ISampleStore sampleStore, FrameworkConfigManager config, AXPlayerConfigManager appConfig, GameHost host, Storage storage, OverlayColourProvider overlayColourProvider, TextureStore textures, FrameworkDebugConfigManager debugConfig)
        {
            appliedEffects.Value = new List<InternalShader>();
            window = host.Window;

            videoVolume = config.GetBindable<double>(FrameworkSetting.VolumeMusic);
            masterVolume = config.GetBindable<double>(FrameworkSetting.VolumeUniversal);

            uiVisible = screenshotManager.CursorVisibility.GetBoundCopy();
            signedIn = googleOAuth2.SignedIn.GetBoundCopy();

            isAnyOverlayOpen = sessionStatics.GetBindable<bool>(Static.IsAnyOverlayOpen);
            videoPlaying = sessionStatics.GetBindable<bool>(Static.IsVideoPlaying);

            showVideoMetadataOnWindowTitle = appConfig.GetBindable<bool>(AXPlayerSetting.ShowVideoMetadataOnWindowTitle);

            usernameDisplayMode = appConfig.GetBindable<UsernameDisplayMode>(AXPlayerSetting.UsernameDisplayMode);

            var renderer = config.GetBindable<RendererType>(FrameworkSetting.Renderer);
            automaticRendererInUse = renderer.Value == RendererType.Automatic;

            profileImageShape = appConfig.GetBindable<ProfileImageShape>(AXPlayerSetting.ProfileImageShape);

            reverbEnabled = audioEffectsConfig.GetBindable<bool>(AudioEffectsSetting.ReverbEnabled);
            rotateEnabled = audioEffectsConfig.GetBindable<bool>(AudioEffectsSetting.RotateEnabled);
            echoEnabled = audioEffectsConfig.GetBindable<bool>(AudioEffectsSetting.EchoEnabled);
            distortionEnabled = audioEffectsConfig.GetBindable<bool>(AudioEffectsSetting.DistortionEnabled);

            advancedCaptions = appConfig.GetBindable<bool>(AXPlayerSetting.UseNewSubtitlesFeature);

            playOverlaySFX = appConfig.GetBindable<bool>(AXPlayerSetting.PlayOverlaySFX);
            overlaySFXType = appConfig.GetBindable<SFXType>(AXPlayerSetting.OverlaySFXType);

            resetPlaybackSpeedWhenLoadingAVideo = appConfig.GetBindable<bool>(AXPlayerSetting.ResetPlaybackSpeedWhenLoadingAVideo);

            captionEnabled = appConfig.GetBindable<bool>(AXPlayerSetting.CaptionEnabled);

            scalingMode = appConfig.GetBindable<ScalingMode>(AXPlayerSetting.Scaling);
            scalingSizeX = appConfig.GetBindable<float>(AXPlayerSetting.ScalingSizeX);
            scalingSizeY = appConfig.GetBindable<float>(AXPlayerSetting.ScalingSizeY);
            scalingPositionX = appConfig.GetBindable<float>(AXPlayerSetting.ScalingPositionX);
            scalingPositionY = appConfig.GetBindable<float>(AXPlayerSetting.ScalingPositionY);
            scalingBackgroundDim = appConfig.GetBindable<float>(AXPlayerSetting.ScalingBackgroundDim);
            alwaysUseOriginalAudio = appConfig.GetBindable<bool>(AXPlayerSetting.AlwaysUseOriginalAudio);
            discordRichPresence = appConfig.GetBindable<DiscordRichPresenceMode>(AXPlayerSetting.DiscordRichPresence);

            smoothPlaybackSpeed = appConfig.GetBindable<bool>(AXPlayerSetting.SmoothPlaybackSpeed);

            discordRichPresenceEnabled = appConfig.GetBindable<bool>(AXPlayerSetting.DiscordRichPresenceEnabled);
            discordPresenceVisibility = appConfig.GetBindable<DiscordPresenceVisibility>(AXPlayerSetting.DiscordPresenceVisibility);
            discordPresenceActivityType = appConfig.GetBindable<DiscordActivityType>(AXPlayerSetting.DiscordPresenceActivityType);
            discordPresenceShowTimestamps = appConfig.GetBindable<bool>(AXPlayerSetting.DiscordPresenceShowTimestamps);
            discordPresenceShowButtons = appConfig.GetBindable<bool>(AXPlayerSetting.DiscordPresenceShowButtons);
            discordPresenceDetails = appConfig.GetBindable<string>(AXPlayerSetting.DiscordPresenceDetails);
            discordPresenceState = appConfig.GetBindable<string>(AXPlayerSetting.DiscordPresenceState);
            discordPresenceButtonLabel = appConfig.GetBindable<string>(AXPlayerSetting.DiscordPresenceButtonLabel);

            exportStorage = storage.GetStorageForDirectory(@"exports");

            localeBindable = config.GetBindable<string>(FrameworkSetting.Locale);
            fpsDisplay = appConfig.GetBindable<bool>(AXPlayerSetting.ShowFpsDisplay);
            adjustPitch = appConfig.GetBindable<bool>(AXPlayerSetting.AdjustPitchOnSpeedChange);
            audioQuality = appConfig.GetBindable<Config.AudioQuality>(AXPlayerSetting.AudioQuality);
            videoQuality = appConfig.GetBindable<Config.VideoQuality>(AXPlayerSetting.VideoQuality);
            audioLanguage = appConfig.GetBindable<Localisation.Language>(AXPlayerSetting.AudioLanguage);
            hardwareVideoDecoder = config.GetBindable<HardwareVideoDecoder>(FrameworkSetting.HardwareVideoDecoder);
            cursorInWindow = host.Window?.CursorInWindow.GetBoundCopy();
            windowMode = config.GetBindable<WindowMode>(FrameworkSetting.WindowMode);
            captionLanguage = appConfig.GetBindable<ClosedCaptionLanguage>(AXPlayerSetting.ClosedCaptionLanguage);
            sizeFullscreen = config.GetBindable<Size>(FrameworkSetting.SizeFullscreen);
            sizeWindowed = config.GetBindable<Size>(FrameworkSetting.WindowedSize);
            windowedPositionX = config.GetBindable<double>(FrameworkSetting.WindowedPositionX);
            windowedPositionY = config.GetBindable<double>(FrameworkSetting.WindowedPositionY);
            updateInfomationText = game.UpdateManagerVersionText.GetBoundCopy();
            updateButtonEnabled = game.UpdateButtonEnabled.GetBoundCopy();

            aspectRatioMethod = appConfig.GetBindable<AspectRatioMethod>(AXPlayerSetting.AspectRatioMethod);

            windowedResolution.Value = sizeWindowed.Value;

            overlaySFXType.BindValueChanged(sfx =>
            {
                refreshSFX();
            }, true);

            uiLanguage = app.CurrentLanguage.GetBoundCopy();

            if (window != null)
            {
                currentDisplay.BindTo(window.CurrentDisplayBindable);
            }

            if (host.Renderer is IWindowsRenderer windowsRenderer)
                fullscreenCapability.BindTo(windowsRenderer.FullscreenCapability);

            overlayShowSample = sampleStore.Get(@"overlay-pop-in");
            overlayHideSample = sampleStore.Get(@"overlay-pop-out");
            InternalChildren = new Drawable[]
            {
                idleTracker = new AppIdleTracker(3000),
                videoScalingContainer = new BufferedContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new ScalingContainerNew(ScalingMode.Video)
                    {
                        Children = new Drawable[] {
                            thumbnailContainerBase = new ParallaxContainer
                            {
                                Children = new Drawable[]
                                {
                                    new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Colour = Color4.Black,
                                    },
                                    thumbnailContainer = new ThumbnailContainerBackground
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                    },
                                    new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Colour = Color4.Black,
                                        Alpha = .5f,
                                    },
                                },
                            },
                        },
                    },
                },
                idleBackground = new BufferedContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    BlurSigma = new Vector2(256),
                    Alpha = 0.25f,
                    FrameBufferScale = new Vector2(.4f),
                    Child = new BubbleBackground()
                },
                videoContainer = new BufferedContainer
                {
                    RelativeSizeAxes = Axes.Both,
                },
                playbackHoldIndicator = new PrismPlayer.App.Graphics.Videos.PlaybackHoldIndicator
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Top = 64 },
                },
                userInterfaceContainer = new PopoverContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        spinner = new AXPlayerLoadingSpinner(true, true)
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Margin = new MarginPadding(40),
                        },
                        videoLoadingProgress = new ProjectYomiSpriteText
                        {
                            Anchor = Anchor.BottomCentre,
                            Origin = Anchor.BottomCentre,
                            Margin = new MarginPadding
                            {
                                Bottom = 110,
                            },
                        },
                        uiGradientContainer = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0.35f), Color4.Black.Opacity(0)),
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Height = 300,
                                },
                                new Box
                                {
                                    Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0), Color4.Black.Opacity(0.35f)),
                                    Origin = Anchor.BottomLeft,
                                    Anchor = Anchor.BottomLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Height = 300,
                                },
                            }
                        },
                        uiContainer = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding(8),
                            Children = new Drawable[]
                            {
                                videoMetadataDisplay = new VideoMetadataDisplayWithoutProfile
                                {
                                    Width = 500,
                                    Height = 60,
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Margin = new MarginPadding
                                    {
                                        Left = 8,
                                    },
                                    ClickEvent = _ => showOverlayContainer(videoDescriptionContainer),
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 8,
                                    },
                                    Children = new Drawable[]
                                    {
                                        loadBtnOverlayShow = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = true },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Regular.FolderOpen,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.LoadVideo,
                                        },
                                        settingsOverlayShowBtn = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = true },
                                            Margin = new MarginPadding
                                            {
                                                Right = 48,
                                            },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Solid.Cog,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.Settings,
                                        },
                                        commentOpenButton = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = false },
                                            Margin = new MarginPadding
                                            {
                                                Right = 96,
                                            },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Regular.CommentAlt,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.CommentsWithoutCount,
                                        },
                                        searchOpenButton = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = true },
                                            Margin = new MarginPadding
                                            {
                                                Right = 144,
                                            },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Solid.Search,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.Search,
                                        },
                                        reportOpenButton = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = false },
                                            Margin = new MarginPadding
                                            {
                                                Right = 192,
                                            },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Solid.Flag,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.Report,
                                        },
                                        playlistOpenButton = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = true },
                                            Margin = new MarginPadding
                                            {
                                                Right = 240,
                                            },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Solid.List,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.Playlists,
                                        },
                                        audioEffectsOpenButton = new IconButtonWithShadow
                                        {
                                            Enabled = { Value = true },
                                            Margin = new MarginPadding
                                            {
                                                Right = 288,
                                            },
                                            Origin = Anchor.TopRight,
                                            Anchor = Anchor.TopRight,
                                            Size = new Vector2(40, 40),
                                            Icon = FontAwesome.Solid.VolumeUp,
                                            IconScale = new Vector2(1.2f),
                                            Shear = new Vector2(-0.2f, 0),
                                            IconShear = new Vector2(0.2f, 0),
                                            TooltipText = AXPlayerStrings.AudioEffects,
                                        },
                                    }
                                },
                                new Container {
                                    Anchor = Anchor.BottomCentre,
                                    Origin = Anchor.BottomCentre,
                                    RelativeSizeAxes = Axes.X,
                                    Height = 100,
                                    Masking = true,
                                    CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                    EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                                    {
                                        Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                        Colour = Color4.Black.Opacity(0.25f),
                                        Offset = new Vector2(0, 2),
                                        Radius = 16,
                                    },
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Colour = overlayColourProvider.Background5,
                                            Alpha = 1f,
                                        },
                                        new FillFlowContainer {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding(16),
                                            Spacing = new Vector2(0, 8),
                                            Children = new Drawable[] {
                                                seekbar = new RoundedSliderBarWithoutTooltip
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    PlaySamplesOnAdjust = false,
                                                    DisplayAsPercentage = true,
                                                    AlwaysPresent = true,
                                                    Current = { BindTarget = videoProgress },
                                                },
                                                new Container
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Children = new Drawable[] {
                                                        currentTime = new ProjectYomiSpriteText
                                                        {
                                                            Anchor = Anchor.TopLeft,
                                                            Origin = Anchor.TopLeft,
                                                            Text = "0:00",
                                                            Colour = overlayColourProvider.Content2,
                                                        },
                                                        totalTime = new ProjectYomiSpriteText
                                                        {
                                                            Anchor = Anchor.TopRight,
                                                            Origin = Anchor.TopRight,
                                                            Text = "0:00",
                                                            Colour = overlayColourProvider.Content2,
                                                        }
                                                    },
                                                },
                                                new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Spacing = new Vector2(8, 0),
                                                    Children = new Drawable[]
                                                    {
                                                        prevVideoButton = new IconButton
                                                        {
                                                            Enabled = { Value = false },
                                                            Icon = FontAwesome.Solid.FastBackward,
                                                            TooltipText = AXPlayerStrings.PreviousVideo,
                                                            IconColour = overlayColourProvider.Content2,
                                                            ClickAction = async _ =>
                                                            {
                                                                if (playlists.Count > 0)
                                                                {
                                                                    if (playlistItemIndex != 0)
                                                                        playlistItemIndex--;

                                                                    SetVideoSourceNew(playlists[playlistItemIndex].Snippet.ResourceId.VideoId);
                                                                }
                                                            }
                                                        },
                                                        playPause = new IconButton
                                                        {
                                                            Enabled = { Value = true },
                                                            Icon = FontAwesome.Solid.Play,
                                                            TooltipText = AXPlayerStrings.Play,
                                                            IconColour = overlayColourProvider.Content2,
                                                            ClickAction = _ =>
                                                            {
                                                                if (currentVideoSource != null)
                                                                {
                                                                    if (currentVideoSource.IsPlaying())
                                                                        currentVideoSource.Pause();
                                                                    else
                                                                        currentVideoSource.Play();
                                                                }
                                                            }
                                                        },
                                                        nextVideoButton = new IconButton
                                                        {
                                                            Enabled = { Value = false },
                                                            Icon = FontAwesome.Solid.FastForward,
                                                            TooltipText = AXPlayerStrings.NextVideo,
                                                            IconColour = overlayColourProvider.Content2,
                                                            ClickAction = async _ =>
                                                            {
                                                                if (playlists.Count > 0)
                                                                {
                                                                    if (playlistItemIndex != playlists.Count - 1)
                                                                        playlistItemIndex++;

                                                                    SetVideoSourceNew(playlists[playlistItemIndex].Snippet.ResourceId.VideoId);
                                                                }
                                                            }
                                                        },
                                                        playbackSpeedContainer = new PlaybackSpeedContainer
                                                        {
                                                            AutoSizeAxes = Axes.X,
                                                            Height = 30,
                                                            Masking = true,
                                                            CornerRadius = 15,
                                                            Current = playbackSpeed,
                                                            Children = new Drawable[]
                                                            {
                                                                new Box
                                                                {
                                                                    RelativeSizeAxes = Axes.Both,
                                                                    Colour = overlayColourProvider.Background3,
                                                                    Alpha = 0.7f,
                                                                },
                                                                new FillFlowContainer
                                                                {
                                                                    AutoSizeAxes = Axes.Both,
                                                                    Spacing = new Vector2(8, 0),
                                                                    Direction = FillDirection.Horizontal,
                                                                    Padding = new MarginPadding
                                                                    {
                                                                        Horizontal = 8
                                                                    },
                                                                    Children = new Drawable[]
                                                                    {
                                                                        new SpriteIcon
                                                                        {
                                                                            Icon = FontAwesome.Solid.TachometerAlt,
                                                                            Width = 16,
                                                                            Height = 16,
                                                                            Margin = new MarginPadding
                                                                            {
                                                                                Top = 8,
                                                                            },
                                                                            Colour = overlayColourProvider.Content2,
                                                                        },
                                                                        speedText = new OdometerTextTicker
                                                                        {
                                                                            AlwaysPresent = true,
                                                                            Colour = overlayColourProvider.Content2,
                                                                        },
                                                                        new SpriteIcon
                                                                        {
                                                                            Icon = MaterialSymbols.Filled.ChevronUp,
                                                                            Width = 12,
                                                                            Height = 12,
                                                                            Margin = new MarginPadding
                                                                            {
                                                                                Top = 9,
                                                                            },
                                                                            Colour = overlayColourProvider.Content2,
                                                                        },
                                                                    }
                                                                }
                                                            }
                                                        },
                                                        videoVolumeControlContainer = new VideoVolumeControlContainer
                                                        {
                                                            AutoSizeAxes = Axes.X,
                                                            Height = 30,
                                                            Masking = true,
                                                            CornerRadius = 15,
                                                            Current = videoVolume.GetBoundCopy(),
                                                            /*
                                                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                                                            {
                                                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                                                Colour = Color4.Black.Opacity(0.25f),
                                                                Offset = new Vector2(0, 2),
                                                                Radius = 16,
                                                            },
                                                            */
                                                            Children = new Drawable[]
                                                            {
                                                                new Box
                                                                {
                                                                    RelativeSizeAxes = Axes.Both,
                                                                    Colour = overlayColourProvider.Background3,
                                                                    Alpha = 0.6f,
                                                                },
                                                                new FillFlowContainer
                                                                {
                                                                    AutoSizeAxes = Axes.Both,
                                                                    Spacing = new Vector2(8, 0),
                                                                    Direction = FillDirection.Horizontal,
                                                                    Padding = new MarginPadding
                                                                    {
                                                                        Horizontal = 8
                                                                    },
                                                                    Children = new Drawable[]
                                                                    {
                                                                        volumeIcon = new SpriteIcon
                                                                        {
                                                                            Icon = MaterialSymbols.Filled.VolumeUp,
                                                                            Width = 16,
                                                                            Height = 16,
                                                                            Margin = new MarginPadding
                                                                            {
                                                                                Top = 8,
                                                                            },
                                                                            Colour = overlayColourProvider.Content2,
                                                                        },
                                                                        volumeText = new OdometerTextTicker
                                                                        {
                                                                            Colour = overlayColourProvider.Content2,
                                                                        },
                                                                        new SpriteIcon
                                                                        {
                                                                            Icon = MaterialSymbols.Filled.ChevronUp,
                                                                            Width = 12,
                                                                            Height = 12,
                                                                            Margin = new MarginPadding
                                                                            {
                                                                                Top = 9,
                                                                            },
                                                                            Colour = overlayColourProvider.Content2,
                                                                        },
                                                                    }
                                                                }
                                                            }
                                                        },
                                                    }
                                                }
                                            }
                                        }
                                    },
                                }
                            }
                        },
                        overlayFadeContainer = new OverlayFadeContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            ClickAction = _ => hideOverlays(),
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.Black,
                            }
                        },
                        loadVideoContainer = new OverlayContainer
                        {
                            Width = 550,
                            Height = 200,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.LoadFromVideoId,
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                loadBtn = new AdaptiveButton
                                {
                                    Enabled = { Value = true },
                                    Origin = Anchor.BottomRight,
                                    Anchor = Anchor.BottomRight,
                                    Text = AXPlayerStrings.LoadVideo,
                                    Size = new Vector2(200, 60),
                                    Margin = new MarginPadding(8),
                                },
                                videoIdBox = new AdaptiveTextBox
                                {
                                    Origin = Anchor.Centre,
                                    Anchor = Anchor.Centre,
                                    Text = "",
                                    FontSize = 30,
                                    RelativeSizeAxes = Axes.X,
                                    Size = new Vector2(0.9f, 60),
                                    Margin = new MarginPadding(8),
                                },
                            }
                        },
                        settingsContainer = new SettingsContainer
                        {
                            OAuthSignInAction = () =>
                            {
                                if (!googleOAuth2.SignedIn.Value)
                                {
                                    Task.Run(() => googleOAuth2.SignIn());
                                }
                                else
                                {
                                    hideOverlays();
                                    showOverlayContainer(myChannelDialog);
                                }
                            },
                            CheckUpdateAction = () =>
                            {
                                /*
                                if (game.UpdateManager is NoActionUpdateManager)
                                {
                                    host.OpenUrlExternally(@"https://github.com/ZeroMayo/Prism-Player/releases");
                                }
                                else
                                {
                                    if (game.RestartRequired.Value != true)
                                        checkForUpdates().FireAndForget();
                                    else
                                        game.RestartAction.Invoke();
                                }
                                */
                                hideOverlays();
                                showOverlayContainer(updaterOverlay);
                            },
                            CloseOverlayAction = () =>
                            {
                                hideOverlayContainer(settingsContainer);
                            }
                        },
                        updaterOverlay = new UpdaterOverlay
                        {
                            CloseAction = () => hideOverlayContainer(updaterOverlay),
                            CheckUpdateAction = () =>
                            {
                                Schedule(() =>
                                {
                                    if (game.UpdateManager is NoActionUpdateManager)
                                    {
                                        host.OpenUrlExternally(@"https://github.com/ZeroMayo/Prism-Player/releases");
                                    }
                                    else
                                    {
                                        checkForUpdates().FireAndForget();
                                    }
                                });
                            },
                        },
                        videoDescriptionContainer = new OverlayContainer
                        {
                            Size = new Vector2(0.7f),
                            RelativeSizeAxes = Axes.Both,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding(6),
                                    Spacing = new Vector2(0, 5),
                                    Direction = FillDirection.Vertical,
                                    Children = new Drawable[]
                                    {
                                        videoMetadataDisplayDetails = new VideoMetadataDisplayLegacy
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Height = 60,
                                            Origin = Anchor.TopLeft,
                                            Anchor = Anchor.TopLeft,
                                            AlwaysPresent = true,
                                        },
                                        new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(4, 0),
                                            Children = new Drawable[]
                                            {
                                                likeButton = new RoundedButtonContainer
                                                {
                                                    AutoSizeAxes = Axes.X,
                                                    Height = 32,
                                                    CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                    Masking = true,
                                                    AlwaysPresent = true,
                                                    Children = new Drawable[]
                                                    {
                                                        new Container
                                                        {
                                                            RelativeSizeAxes = Axes.Both,
                                                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                            Children = new Drawable[] {
                                                                likeButtonBackground = new Box
                                                                {
                                                                    RelativeSizeAxes = Axes.Both,
                                                                    Colour = overlayColourProvider.Background4,
                                                                    Alpha = 0.7f,
                                                                },
                                                                likeButtonBackgroundSelected = new Box
                                                                {
                                                                    RelativeSizeAxes = Axes.Both,
                                                                    Colour = overlayColourProvider.Content2,
                                                                    Alpha = 0f,
                                                                },
                                                            },
                                                        },
                                                        likeButtonForeground = new FillFlowContainer
                                                        {
                                                            AutoSizeAxes = Axes.X,
                                                            RelativeSizeAxes = Axes.Y,
                                                            Direction = FillDirection.Horizontal,
                                                            Spacing = new Vector2(4, 0),
                                                            Padding = new MarginPadding(8),
                                                            Colour = overlayColourProvider.Content2,
                                                            Children = new Drawable[]
                                                            {
                                                                new SpriteIcon
                                                                {
                                                                    Width = 15,
                                                                    Height = 15,
                                                                    Icon = FontAwesome.Solid.ThumbsUp,
                                                                },
                                                                likeCount = new ProjectYomiSpriteText
                                                                {
                                                                    Text = "[no metadata]",
                                                                },
                                                            }
                                                        }
                                                    }
                                                },
                                                dislikeButton = new RoundedButtonContainer
                                                {
                                                    AutoSizeAxes = Axes.X,
                                                    Height = 32,
                                                    CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                    Masking = true,
                                                    AlwaysPresent = true,
                                                    Children = new Drawable[]
                                                    {
                                                        new Container
                                                        {
                                                            RelativeSizeAxes = Axes.Both,
                                                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                            Children = new Drawable[] {
                                                                dislikeButtonBackground = new Box
                                                                {
                                                                    RelativeSizeAxes = Axes.Both,
                                                                    Colour = overlayColourProvider.Background4,
                                                                    Alpha = 0.7f,
                                                                },
                                                                dislikeButtonBackgroundSelected = new Box
                                                                {
                                                                    RelativeSizeAxes = Axes.Both,
                                                                    Colour = overlayColourProvider.Content2,
                                                                    Alpha = 0f,
                                                                },
                                                            },
                                                        },
                                                        dislikeButtonForeground = new FillFlowContainer
                                                        {
                                                            AutoSizeAxes = Axes.X,
                                                            RelativeSizeAxes = Axes.Y,
                                                            Direction = FillDirection.Horizontal,
                                                            Spacing = new Vector2(4, 0),
                                                            Padding = new MarginPadding(8),
                                                            Colour = overlayColourProvider.Content2,
                                                            Children = new Drawable[]
                                                            {
                                                                new SpriteIcon
                                                                {
                                                                    Width = 15,
                                                                    Height = 15,
                                                                    Icon = FontAwesome.Solid.ThumbsDown,
                                                                },
                                                                dislikeCount = new ProjectYomiSpriteText
                                                                {
                                                                    Text = "[no metadata]",
                                                                },
                                                            }
                                                        }
                                                    }
                                                },
                                                commentOpenButtonDetails = new RoundedButtonContainer
                                                {
                                                    AutoSizeAxes = Axes.X,
                                                    Height = 32,
                                                    CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                    Masking = true,
                                                    AlwaysPresent = true,
                                                    ClickAction = f =>
                                                    {
                                                        if (!commentsDisabled) {
                                                            hideOverlays();
                                                            showOverlayContainer(commentsContainer);
                                                        }
                                                    },
                                                    Children = new Drawable[]
                                                    {
                                                        new Container
                                                        {
                                                            RelativeSizeAxes = Axes.Both,
                                                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                            Child = new Box
                                                            {
                                                                RelativeSizeAxes = Axes.Both,
                                                                Colour = overlayColourProvider.Background4,
                                                                Alpha = 0.7f,
                                                            },
                                                        },
                                                        new FillFlowContainer
                                                        {
                                                            AutoSizeAxes = Axes.X,
                                                            RelativeSizeAxes = Axes.Y,
                                                            Direction = FillDirection.Horizontal,
                                                            Spacing = new Vector2(4, 0),
                                                            Padding = new MarginPadding(8),
                                                            Children = new Drawable[]
                                                            {
                                                                new SpriteIcon
                                                                {
                                                                    Width = 15,
                                                                    Height = 15,
                                                                    Icon = FontAwesome.Regular.CommentAlt,
                                                                    Colour = overlayColourProvider.Content2,
                                                                },
                                                                commentCount = new ProjectYomiSpriteText
                                                                {
                                                                    Text = "[no metadata]",
                                                                    Colour = overlayColourProvider.Content2,
                                                                },
                                                            }
                                                        }
                                                    }
                                                },
                                            }
                                        },
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Child = new ProjectYomiScrollContainer
                                            {
                                                Padding = new MarginPadding()
                                                {
                                                    Bottom = 102,
                                                },
                                                RelativeSizeAxes = Axes.Both,
                                                CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                Masking = true,
                                                ScrollbarVisible = false,
                                                ProgressiveBlurEnabled = false,
                                                Children = new Drawable[]
                                                {
                                                    new Container
                                                    {
                                                        RelativeSizeAxes = Axes.Both,
                                                        CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                        Masking = true,
                                                        Child = new Box
                                                        {
                                                            RelativeSizeAxes = Axes.Both,
                                                            Colour = overlayColourProvider.Background4,
                                                            Alpha = 0.7f,
                                                        },
                                                    },
                                                    new FillFlowContainer
                                                    {
                                                        RelativeSizeAxes = Axes.X,
                                                        AutoSizeAxes = Axes.Y,
                                                        CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                                                        Spacing = new Vector2(0, 8),
                                                        Padding = new MarginPadding(12),
                                                        Masking = true,
                                                        Children = new Drawable[]
                                                        {
                                                            videoInfoDetails = new ProjectYomiSpriteText
                                                            {
                                                                RelativeSizeAxes = Axes.X,
                                                                Font = PrismPlayerApp.DefaultFont.With(weight: "Black"),
                                                                Colour = overlayColourProvider.Content2,
                                                                AlwaysPresent = true,
                                                            },
                                                            videoDescription = new LinkFlowContainer(f =>
                                                            {
                                                                f.Font = PrismPlayerApp.DefaultFont;
                                                                f.Colour = overlayColourProvider.Content2;
                                                            })
                                                            {
                                                                RelativeSizeAxes = Axes.X,
                                                                AutoSizeAxes = Axes.Y,
                                                                AlwaysPresent = true,
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                },
                            }
                        },
                        commentsContainer = new OverlayContainer
                        {
                            Size = new Vector2(0.7f),
                            RelativeSizeAxes = Axes.Both,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                commentsContainerTitle = new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.Comments("0"),
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                new GridContainer
                                {
                                    Margin = new MarginPadding
                                    {
                                        Top = 56,
                                    },
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                    },
                                    RelativeSizeAxes = Axes.X,
                                    Height = 45,
                                    ColumnDimensions = new[]
                                    {
                                        new Dimension(),
                                        new Dimension(GridSizeMode.AutoSize),
                                    },
                                    Content = new []
                                    {
                                        new Drawable[]
                                        {
                                            commentTextBox = new AdaptiveTextBox
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                Size = new Vector2(0.97f, 1f),
                                                Text = "",
                                                FontSize = 20,
                                                Height = 45,
                                            },
                                            commentSendButton = new IconButton
                                            {
                                                Origin = Anchor.Centre,
                                                Anchor = Anchor.Centre,
                                                Icon = FontAwesome.Solid.PaperPlane,
                                                Width = 50,
                                                Height = 45,
                                                AlwaysPresent = true,
                                                Enabled = { Value = true },
                                                BackgroundColour = overlayColourProvider.Background3,
                                            },
                                        },
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                        Bottom = 16,
                                        Top = (56 * 2),
                                    },
                                    Children = new Drawable[] {
                                        new ProjectYomiScrollContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            ScrollbarVisible = false,
                                            ProgressiveBlurEnabled = false,
                                            Children = new Drawable[]
                                            {
                                                commentContainer = new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Spacing = new Vector2(0, 4),
                                                    AlwaysPresent = true,
                                                }
                                            }
                                        },
                                        commentsEmpty = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Children = new Drawable[]
                                            {
                                                new FillFlowContainer
                                                {
                                                    Direction = FillDirection.Vertical,
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    Width = 300,
                                                    AutoSizeAxes = Axes.Y,
                                                    Children = new Drawable[]
                                                    {
                                                        new Container
                                                        {
                                                            Anchor = Anchor.TopCentre,
                                                            Origin = Anchor.TopCentre,
                                                            Margin = new MarginPadding(10),
                                                            Size = new Vector2(50),
                                                            Child = ghostIcon = new GhostIcon
                                                            {
                                                                RelativeSizeAxes = Axes.Both,
                                                            },
                                                            Colour = overlayColourProvider.Content2,
                                                        },
                                                        new ProjectYomiSpriteText
                                                        {
                                                            Anchor = Anchor.TopCentre,
                                                            Origin = Anchor.TopCentre,
                                                            Font = PrismPlayerApp.DefaultFont.With(size: 32, weight: "Bold"),
                                                            Text = AXPlayerStrings.NoComments,
                                                            Colour = overlayColourProvider.Content2,
                                                        },
                                                        new LinkFlowContainer
                                                        {
                                                            Alpha = 1,
                                                            AlwaysPresent = true,
                                                            Anchor = Anchor.TopCentre,
                                                            Origin = Anchor.TopCentre,
                                                            Padding = new MarginPadding { Top = 8 },
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            TextAnchor = Anchor.Centre,
                                                            Text = AXPlayerStrings.NoCommentsDesc,
                                                            Colour = overlayColourProvider.Foreground2,
                                                        }
                                                    }
                                                },
                                                new Sprite
                                                {
                                                    Size = new Vector2(120),
                                                    Texture = textures.Get(@"usagi"),
                                                    Anchor = Anchor.BottomLeft,
                                                    Origin = Anchor.BottomLeft,
                                                    Margin = new MarginPadding { Left = 35, Bottom = 45 },
                                                },
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        videoInfoExpertOverlay = new OverlayContainer
                        {
                            Size = new Vector2(0.7f),
                            RelativeSizeAxes = Axes.Both,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = "Video info (Expert)",
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                        Bottom = 16,
                                        Top = 56,
                                    },
                                    Children = new Drawable[] {
                                        new ProjectYomiScrollContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            ScrollbarVisible = false,
                                            ProgressiveBlurEnabled = false,
                                            Children = new Drawable[]
                                            {
                                                infoForNerds = new ProjectYomiTextFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Colour = overlayColourProvider.Content2,
                                                    AlwaysPresent = true,
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        searchContainer = new OverlayContainer
                        {
                            Size = new Vector2(0.7f),
                            RelativeSizeAxes = Axes.Both,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.Search,
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                new GridContainer
                                {
                                    Margin = new MarginPadding
                                    {
                                        Top = 56,
                                    },
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                    },
                                    RelativeSizeAxes = Axes.X,
                                    Height = 45,
                                    ColumnDimensions = new[]
                                    {
                                        new Dimension(),
                                        new Dimension(GridSizeMode.AutoSize),
                                    },
                                    Content = new []
                                    {
                                        new Drawable[]
                                        {
                                            searchTextBox = new AdaptiveTextBox
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                Size = new Vector2(0.97f, 1f),
                                                Text = "",
                                                PlaceholderText = AXPlayerStrings.SearchPlaceholder,
                                                FontSize = 20,
                                                Height = 45,
                                            },
                                            searchButton = new IconButton
                                            {
                                                Origin = Anchor.Centre,
                                                Anchor = Anchor.Centre,
                                                Icon = FontAwesome.Solid.Search,
                                                Width = 50,
                                                Height = 45,
                                                AlwaysPresent = true,
                                                Enabled = { Value = true },
                                            },
                                        },
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                        Bottom = 16,
                                        Top = (56 * 2),
                                    },
                                    Children = new Drawable[] {
                                        new ProjectYomiScrollContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            ScrollbarVisible = false,
                                            ProgressiveBlurEnabled = false,
                                            Children = new Drawable[]
                                            {
                                                searchResultContainer = new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Spacing = new Vector2(0, 4),
                                                    AlwaysPresent = true,
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        reportAbuseOverlay = new OverlayContainer
                        {
                            Size = new Vector2(0.7f, 1f),
                            Height = 276,
                            RelativeSizeAxes = Axes.X,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.Report,
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                        Bottom = 16,
                                        Top = 56,
                                    },
                                    Children = new Drawable[] {
                                        new ProjectYomiScrollContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            ScrollbarVisible = false,
                                            ProgressiveBlurEnabled = false,
                                            Children = new Drawable[]
                                            {
                                                new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Direction = FillDirection.Vertical,
                                                    Spacing = new Vector2(4),
                                                    Children = new Drawable[]
                                                    {
                                                        new TruncatingSpriteText
                                                        {
                                                            Text = AXPlayerStrings.WhatsGoingOn,
                                                            Font = PrismPlayerApp.DefaultFont.With(size: 27, weight: "Bold"),
                                                            Colour = overlayColourProvider.Content2,
                                                        },
                                                        new ProjectYomiTextFlowContainer(f => f.Font = PrismPlayerApp.DefaultFont.With(size: 17, weight: "Regular"))
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Text = AXPlayerStrings.ReportDesc,
                                                            Colour = overlayColourProvider.Background1,
                                                        },
                                                        reportReason = new ReportDropdown
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            Caption = AXPlayerStrings.ReportReason,
                                                        },
                                                        reportSubReason = new ReportDropdown
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            Caption = AXPlayerStrings.ReportSubReason,
                                                        },
                                                        reportComment = new FormTextBox
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            Height = 50,
                                                            Caption = AXPlayerStrings.Description,
                                                        },
                                                        reportButton = new ProjectYomiButtonV2
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            Height = 40,
                                                            Text = AXPlayerStrings.Submit,
                                                            BackgroundColour = colours.Yellow,
                                                        },
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        playlistOverlay = new SideOverlayContainer
                        {
                            Size = new Vector2(1f, .95f),
                            Width = 400,
                            RelativeSizeAxes = Axes.Y,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.CentreRight,
                            Anchor = Anchor.CentreRight,
                            Margin = new MarginPadding
                            {
                                Right = 16,
                            },
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.Playlists,
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                loadPlaylistOpenButton = new IconButton
                                {
                                    Enabled = { Value = false },
                                    Origin = Anchor.TopRight,
                                    Anchor = Anchor.TopRight,
                                    Size = new Vector2(40, 40),
                                    Icon = FontAwesome.Regular.FolderOpen,
                                    Margin = new MarginPadding(16),
                                    IconScale = new Vector2(1.2f),
                                    TooltipText = AXPlayerStrings.LoadFromPlaylistId,
                                    Alpha = 0,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                        Bottom = 16,
                                        Top = 56,
                                    },
                                    Children = new Drawable[] {
                                        new ProjectYomiScrollContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            ScrollbarVisible = false,
                                            ProgressiveBlurEnabled = false,
                                            Children = new Drawable[]
                                            {
                                                new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Direction = FillDirection.Vertical,
                                                    Spacing = new Vector2(4),
                                                    Children = new Drawable[]
                                                    {
                                                        playlistName = new TruncatingSpriteText
                                                        {
                                                            Origin = Anchor.TopLeft,
                                                            Anchor = Anchor.TopLeft,
                                                            Text = "[playlist name]",
                                                            RelativeSizeAxes = Axes.X,
                                                            Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                                            Colour = overlayColourProvider.Content2,
                                                        },
                                                        playlistAuthor = new LinkFlowContainer(f =>
                                                        {
                                                            f.Font = PrismPlayerApp.DefaultFont.With(size: 16, weight: "SemiBold");
                                                            f.Colour = overlayColourProvider.Background1;
                                                        })
                                                        {
                                                            Origin = Anchor.TopLeft,
                                                            Anchor = Anchor.TopLeft,
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Text = "[channel name]",
                                                        },
                                                        playlistItemsView = new FillFlowContainer
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Direction = FillDirection.Vertical,
                                                            Spacing = new Vector2(4),
                                                            Children = new Drawable[]
                                                            {
                                                            }
                                                        },
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        loadPlaylistContainer = new OverlayContainer
                        {
                            Width = 400,
                            Height = 200,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.LoadFromPlaylistId,
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                loadPlaylistBtn = new AdaptiveButton
                                {
                                    Enabled = { Value = true },
                                    Origin = Anchor.BottomRight,
                                    Anchor = Anchor.BottomRight,
                                    Text = AXPlayerStrings.LoadPlaylist,
                                    Size = new Vector2(200, 60),
                                    Margin = new MarginPadding(8),
                                },
                                playlistIdBox = new AdaptiveTextBox
                                {
                                    Origin = Anchor.CentreRight,
                                    Anchor = Anchor.CentreRight,
                                    Text = "",
                                    FontSize = 30,
                                    Size = new Vector2(385, 60),
                                    Margin = new MarginPadding(8),
                                },
                            }
                        },
                        audioEffectsOverlay = new SideOverlayContainer
                        {
                            Size = new Vector2(1f, .95f),
                            Width = 400,
                            RelativeSizeAxes = Axes.Y,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.CentreRight,
                            Anchor = Anchor.CentreRight,
                            Margin = new MarginPadding
                            {
                                Right = 16,
                            },
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                new ProjectYomiSpriteText
                                {
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    Text = AXPlayerStrings.AudioEffects,
                                    Margin = new MarginPadding(16),
                                    Font = PrismPlayerApp.DefaultFont.With(size: 30, weight: "Bold"),
                                    Colour = overlayColourProvider.Content2,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding
                                    {
                                        Horizontal = 16,
                                        Bottom = 16,
                                        Top = 56,
                                    },
                                    Children = new Drawable[] {
                                        new ProjectYomiScrollContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            ScrollbarVisible = false,
                                            ProgressiveBlurEnabled = false,
                                            Children = new Drawable[]
                                            {
                                                new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Direction = FillDirection.Vertical,
                                                    Spacing = new Vector2(4),
                                                    Children = new Drawable[]
                                                    {
                                                        new SettingsItemV2(new FormCheckBox
                                                        {
                                                            Caption = AXPlayerStrings.ReverbEffect,
                                                            Current = reverbEnabled,
                                                        }),
                                                        reverbSettings = new FillFlowContainer
                                                        {
                                                            Direction = FillDirection.Vertical,
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Masking = true,
                                                            Spacing = new Vector2(0, 4),
                                                            Children = new Drawable[]
                                                            {
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.WetMix,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.ReverbWetMix),
                                                                }),
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.StereoWidth,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.ReverbStereoWidth),
                                                                    DisplayAsPercentage = true,
                                                                }),
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.HighFreqDamp,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.ReverbDamp),
                                                                }),
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.RoomSize,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.ReverbRoomSize),
                                                                    DisplayAsPercentage = true,
                                                                }),
                                                            }
                                                        },
                                                        new SettingsItemV2(new FormCheckBox
                                                        {
                                                            Caption = AXPlayerStrings.RotateParameters_Enabled,
                                                            Current = rotateEnabled,
                                                        }),
                                                        rotateSettings = new FillFlowContainer
                                                        {
                                                            Direction = FillDirection.Vertical,
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Masking = true,
                                                            Spacing = new Vector2(0, 4),
                                                            Children = new Drawable[]
                                                            {
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.RotateParameters_fRate,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.RotateRate),
                                                                    DisplayAsPercentage = true,
                                                                }),
                                                            }
                                                        },
                                                        new SettingsItemV2(new FormCheckBox
                                                        {
                                                            Caption = AXPlayerStrings.EchoEffect,
                                                            Current = echoEnabled,
                                                        }),
                                                        echoSettings = new FillFlowContainer
                                                        {
                                                            Direction = FillDirection.Vertical,
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Masking = true,
                                                            Spacing = new Vector2(0, 4),
                                                            Children = new Drawable[]
                                                            {
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.DryMix,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.EchoDryMix),
                                                                    LabelFormat = f => $"{f - 2}",
                                                                }),
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.EchoWetMix,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.EchoWetMix),
                                                                    LabelFormat = f => $"{f - 2}",
                                                                }),
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.EchoFeedback,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.EchoFeedback),
                                                                    LabelFormat = f => $"{f - 1}",
                                                                }),
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.EchoDelay,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.EchoDelay),
                                                                }),
                                                            }
                                                        },
                                                        new SettingsItemV2(new FormCheckBox
                                                        {
                                                            Caption = AXPlayerStrings.DistortionEffect,
                                                            Current = distortionEnabled,
                                                        }),
                                                        distortionSettings = new FillFlowContainer
                                                        {
                                                            Direction = FillDirection.Vertical,
                                                            RelativeSizeAxes = Axes.X,
                                                            AutoSizeAxes = Axes.Y,
                                                            Masking = true,
                                                            Spacing = new Vector2(0, 4),
                                                            Children = new Drawable[]
                                                            {
                                                                new SettingsItemV2(new FormSliderBar<float>
                                                                {
                                                                    Caption = AXPlayerStrings.DistortionVolume,
                                                                    Current = audioEffectsConfig.GetBindable<float>(AudioEffectsSetting.DistortionVolume),
                                                                    DisplayAsPercentage = true,
                                                                }),
                                                            }
                                                        },
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        unsubscribeDialog = new OverlayContainer
                        {
                            Width = 450,
                            Height = 200,
                            CornerRadius = PrismPlayerApp.UI_CORNER_RADIUS,
                            Masking = true,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            EdgeEffect = new osu.Framework.Graphics.Effects.EdgeEffectParameters
                            {
                                Type = osu.Framework.Graphics.Effects.EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.25f),
                                Offset = new Vector2(0, 2),
                                Radius = 16,
                            },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = overlayColourProvider.Background5,
                                },
                                youtubeChannelMetadataDisplay = new YouTubeChannelMetadataDisplay
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Margin = new MarginPadding(8),
                                    Size = new Vector2(0.965f, 1f),
                                    Height = 60,
                                    Origin = Anchor.TopLeft,
                                    Anchor = Anchor.TopLeft,
                                    AlwaysPresent = true,
                                },
                                new ProjectYomiTextFlowContainer(f => f.Font = PrismPlayerApp.DefaultFont)
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Origin = Anchor.Centre,
                                    Anchor = Anchor.Centre,
                                    TextAnchor = Anchor.Centre,
                                    AlwaysPresent = true,
                                    Text = AXPlayerStrings.UnsubscribeDesc,
                                    Colour = overlayColourProvider.Content2,
                                },
                                declineButton = new AdaptiveButton
                                {
                                    Enabled = { Value = true },
                                    Origin = Anchor.BottomLeft,
                                    Anchor = Anchor.BottomLeft,
                                    Text = AXPlayerStrings.Cancel,
                                    Size = new Vector2(200, 60),
                                    Margin = new MarginPadding(8),
                                },
                                acceptButton = new AdaptiveButton
                                {
                                    Enabled = { Value = true },
                                    Origin = Anchor.BottomRight,
                                    Anchor = Anchor.BottomRight,
                                    Text = AXPlayerStrings.Yes,
                                    Size = new Vector2(200, 60),
                                    Margin = new MarginPadding(8),
                                },
                            }
                        },
                        myChannelDialog = new BottomOverlayContainer
                        {
                            Width = 450,
                            Height = 132,
                            CornerRadius = new CornersInfo(PrismPlayerApp.UI_CORNER_RADIUS, 0, PrismPlayerApp.UI_CORNER_RADIUS, 0),
                            Masking = true,
                            Origin = Anchor.BottomCentre,
                            Anchor = Anchor.BottomCentre,
                            Children = new Drawable[]
                            {
                                new OverlayBackground
                                {
                                    RelativeSizeAxes = Axes.Both,
                                },
                                new BufferedContainer
                                {
                                    BlurSigma = new Vector2(75),
                                    RelativeSizeAxes = Axes.Both,
                                    Alpha = 0.4f,
                                    Child = new Container
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Children = new Drawable[]
                                        {
                                            myChannelDialog_bgGradient = new FastCircle
                                            {
                                                Size = new Vector2(450),
                                                Origin = Anchor.Centre,
                                            }
                                        }
                                    }
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Padding = new MarginPadding(8),
                                    Children = new Drawable[]
                                    {
                                        youtubeChannelMetadataDisplay2 = new YouTubeChannelMetadataDisplay
                                        {
                                            Origin = Anchor.TopCentre,
                                            Anchor = Anchor.TopCentre,
                                            RelativeSizeAxes = Axes.X,
                                            Margin = new MarginPadding(4),
                                            Size = new Vector2(0.95f, 1f),
                                            Height = 60,
                                            AlwaysPresent = true,
                                            OnBGColourChanged = colour =>
                                            {
                                                myChannelDialog_bgGradient.Colour = colour;
                                            }
                                        },
                                        new FillFlowContainer
                                        {
                                            Origin = Anchor.TopCentre,
                                            Anchor = Anchor.TopCentre,
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Horizontal,
                                            Children = new Drawable[]
                                            {
                                                viewChannelButton = new RoundedButton
                                                {
                                                    Origin = Anchor.TopCentre,
                                                    Anchor = Anchor.TopCentre,
                                                    Enabled = { Value = true },
                                                    Text = AXPlayerStrings.ViewChannel,
                                                    Size = new Vector2(200, 40),
                                                    Margin = new MarginPadding(4),
                                                },
                                                logoutButton = new RoundedAltButton
                                                {
                                                    Origin = Anchor.TopCentre,
                                                    Anchor = Anchor.TopCentre,
                                                    Enabled = { Value = true },
                                                    Text = AXPlayerStrings.Logout,
                                                    Size = new Vector2(200, 40),
                                                    Margin = new MarginPadding(4),
                                                    Action = () =>
                                                    {
                                                        if (googleOAuth2.SignedIn.Value)
                                                        {
                                                            hideOverlays();
                                                            Task.Run(() => googleOAuth2.SignOut());
                                                        }
                                                    },
                                                },
                                            }
                                        },
                                    }
                                },
                                new IconButton
                                {
                                    Enabled = { Value = true },
                                    Origin = Anchor.TopRight,
                                    Anchor = Anchor.TopRight,
                                    Size = new Vector2(35, 35),
                                    IconScale = new Vector2(0.8f),
                                    Margin = new MarginPadding(14),
                                    Icon = MaterialSymbols.Filled.Times,
                                    BackgroundColour = overlayColourProvider.Background4,
                                    Action = () =>
                                    {
                                        hideOverlayContainer(myChannelDialog);
                                    }
                                },
                            }
                        },
                    }
                }
            };

            thumbnailContainer.BlurTo(Vector2.Divide(new Vector2(10, 10), 1));
            loadVideoContainer.Hide();
            overlayFadeContainer.Hide();
            settingsContainer.Hide();
            videoDescriptionContainer.Hide();
            commentsContainer.Hide();
            searchContainer.Hide();
            videoInfoExpertOverlay.Hide();
            reportAbuseOverlay.Hide();
            playlistOverlay.Hide();
            loadPlaylistContainer.Hide();
            audioEffectsOverlay.Hide();
            unsubscribeDialog.Hide();
            updaterOverlay.Hide();
            myChannelDialog.Hide();

            discordRichPresenceEnabled.BindValueChanged(_ => updatePresence());
            discordPresenceVisibility.BindValueChanged(_ => updatePresence());
            discordPresenceActivityType.BindValueChanged(_ => updatePresence());
            discordPresenceShowTimestamps.BindValueChanged(_ => updatePresence());
            discordPresenceShowButtons.BindValueChanged(_ => updatePresence());
            discordPresenceDetails.BindValueChanged(_ => updatePresence());
            discordPresenceState.BindValueChanged(_ => updatePresence());
            discordPresenceButtonLabel.BindValueChanged(_ => updatePresence());

            updatePresence();
            usernameDisplayMode.BindValueChanged(_ => updatePresence(), true);
            localeBindable.BindValueChanged(_ => updatePresence(), true);

            signedIn.BindValueChanged(loginBool =>
            {
                if (loginBool.NewValue)
                {
                    GetReportReasons();

                    localeBindable.BindValueChanged(locale =>
                    {
                        Task.Run(async () =>
                        {
                            GetReportReasons();
                        });
                    });

                    if (!string.IsNullOrEmpty(videoId))
                        Task.Run(async () => updateVideoMetadata(videoId));

                    Schedule(() => commentSendButton.Enabled.Value = true);
                    Channel wth = api.GetMineChannel();
                    //login.Text = AXPlayerStrings.SignedIn(api.GetLocalizedChannelTitle(wth, true));
                    settingsContainer.UpdateLoginStateText(AXPlayerStrings.SignedIn(api.GetLocalizedChannelTitle(wth, true)));

                    if (api.TryToGetMineChannel() != null)
                        commentTextBox.PlaceholderText = AXPlayerStrings.CommentWith;

                    youtubeChannelMetadataDisplay2.UpdateUser(wth);

                    viewChannelButton.Action = () =>
                    {
                        if (googleOAuth2.SignedIn.Value)
                        {
                            hideOverlays();

                            if (wth != null)
                                app.Host.OpenUrlExternally($"https://www.youtube.com/channel/{wth.Id}");
                        }
                    };

                    Schedule(() => settingsContainer.UpdateLoginState());

                    GetProfileImagePalette(api.GetMineChannel());
                }
                else
                {
                    Schedule(() => commentSendButton.Enabled.Value = false);
                    settingsContainer.UpdateLoginStateText(AXPlayerStrings.SignedOut);

                    commentTextBox.PlaceholderText = string.Empty;
                }
            }, true);
            /*
            if (googleOAuth2.SignedIn.Value)
            {
                login.Text = "Signed in";
            }
            else
            {
                login.Text = "Not logged in";
            }
            */

            uiLanguage.BindValueChanged(_ =>
            {
                Schedule(() =>
                {
                    speedText.SetText(PlaybackSpeedDisplay.Format(playbackSpeed.Value));
                });
            }, true);

            reportReason.Current.BindValueChanged(value =>
            {
                try
                {
                    if (value.NewValue.ContainsSecondaryReasons == true)
                    {
                        reportSubReason.Show();
                        reportSubReason.Items = value.NewValue.SecondaryReasons;
                        reportSubReason.Current.Value = value.NewValue.SecondaryReasons[0];
                    }
                    else
                    {
                        reportSubReason.Hide();
                    }
                }
                catch
                {
                    reportSubReason.Hide();
                }
            });

            commentsDisabled = true;

            playPause.BackgroundColour = searchButton.BackgroundColour = commentSendButton.BackgroundColour = nextVideoButton.BackgroundColour = prevVideoButton.BackgroundColour = loadPlaylistOpenButton.BackgroundColour = overlayColourProvider.Background3;

            overlayContainers.Add(loadVideoContainer);
            overlayContainers.Add(settingsContainer);
            overlayContainers.Add(videoDescriptionContainer);
            overlayContainers.Add(commentsContainer);
            overlayContainers.Add(videoInfoExpertOverlay);
            overlayContainers.Add(searchContainer);
            overlayContainers.Add(reportAbuseOverlay);
            overlayContainers.Add(playlistOverlay);
            overlayContainers.Add(loadPlaylistContainer);
            overlayContainers.Add(audioEffectsOverlay);
            overlayContainers.Add(unsubscribeDialog);
            overlayContainers.Add(updaterOverlay);
            overlayContainers.Add(myChannelDialog);

            playlistName.Text = "please choose a playlist!";
            playlistAuthor.Text = "[no metadata available]";

            settingsContainer.CaptionLangDropdown.Current.BindValueChanged(lang =>
            {
                if (currentVideoSource != null)
                {
                    if (captionEnabled.Value)
                    {
                        Task.Run(async () =>
                        {
                            srv3Contents = string.Empty;
                            var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                            var trackLists = trackManifest.Tracks;

                            var trackInfo = trackLists.Where(track => track.Language.Code == lang.NewValue.Hl).First();

                            ClosedCaptionTrack captionTrack = null;

                            if (trackInfo != null)
                            {
                                captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);

                                Schedule(() =>
                                {
                                    ToastBase toast = new Toast(AXPlayerStrings.CaptionLanguage, lang.NewValue.Name);

                                    onScreenDisplay.Display(toast);
                                });

                                if (MediaCache.TryGetSubtitle(videoId, trackInfo.Language.Code, out string srv3Path))
                                    srv3Contents = File.ReadAllText(srv3Path);
                            }

                            currentVideoSource.UpdateCaptionTrack(captionTrack, srv3Contents);
                        });
                    }
                    else
                    {
                        srv3Contents = string.Empty;
                        currentVideoSource.UpdateCaptionTrack(null, srv3Contents);
                    }
                }
            });

            advancedCaptions.BindValueChanged(enabled =>
            {
                if (currentVideoSource != null)
                {
                    if (captionEnabled.Value)
                    {
                        Task.Run(async () =>
                        {
                            srv3Contents = string.Empty;
                            var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                            string preferedLang = string.Empty;

                            if (settingsContainer.CaptionLangDropdown.Current.Value != null)
                            {
                                preferedLang = settingsContainer.CaptionLangDropdown.Current.Value.Hl.ToString();
                            }
                            else
                            {
                                preferedLang = CultureInfo.CurrentCulture.Name;
                            }

                            settingsContainer.CaptionLangDropdown.Current.Value = settingsContainer.CaptionLangDropdown.Items.Where(lang => lang.Hl.Contains(preferedLang)).First();

                            var trackLists = trackManifest.Tracks;

                            var trackInfo = trackLists.Where(track => track.Language.Code.Contains(preferedLang)).First();

                            ClosedCaptionTrack captionTrack = null;

                            if (captionEnabled.Value)
                            {
                                captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);

                                Schedule(() =>
                                {
                                    try
                                    {
                                        ToastBase toast = new Toast(AXPlayerStrings.CaptionLanguage, settingsContainer.CaptionLangDropdown.Current.Value.Name);
                                        onScreenDisplay.Display(toast);
                                    }
                                    catch (Exception e)
                                    {
                                        Logger.Error(e, e.GetDescription());
                                    }
                                });

                                if (MediaCache.TryGetSubtitle(videoId, trackInfo.Language.Code, out string srv3Path))
                                    srv3Contents = File.ReadAllText(srv3Path);
                            }

                            currentVideoSource.UpdateCaptionTrack(captionTrack, srv3Contents);
                        });
                    }
                    else
                    {
                        srv3Contents = string.Empty;
                        currentVideoSource.UpdateCaptionTrack(null, srv3Contents);
                    }
                }
            });

            captionEnabled.BindValueChanged(enabled =>
            {
                if (currentVideoSource != null)
                {
                    if (captionEnabled.Value)
                    {
                        Task.Run(async () =>
                        {
                            srv3Contents = string.Empty;
                            var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                            string preferedLang = string.Empty;

                            if (settingsContainer.CaptionLangDropdown.Current.Value != null)
                            {
                                preferedLang = settingsContainer.CaptionLangDropdown.Current.Value.Hl.ToString();
                            }
                            else
                            {
                                preferedLang = CultureInfo.CurrentCulture.Name;
                            }

                            settingsContainer.CaptionLangDropdown.Current.Value = settingsContainer.CaptionLangDropdown.Items.Where(lang => lang.Hl.Contains(preferedLang)).First();

                            var trackLists = trackManifest.Tracks;

                            var trackInfo = trackLists.Where(track => track.Language.Code.Contains(preferedLang)).First();

                            ClosedCaptionTrack captionTrack = null;

                            if (enabled.NewValue)
                            {
                                captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);

                                Schedule(() =>
                                {
                                    try
                                    {
                                        ToastBase toast = new Toast(AXPlayerStrings.CaptionLanguage, settingsContainer.CaptionLangDropdown.Current.Value.Name);
                                        onScreenDisplay.Display(toast);
                                    }
                                    catch (Exception e)
                                    {
                                        Logger.Error(e, e.GetDescription());
                                    }
                                });

                                if (MediaCache.TryGetSubtitle(videoId, trackInfo.Language.Code, out string srv3Path))
                                    srv3Contents = File.ReadAllText(srv3Path);
                            }

                            currentVideoSource.UpdateCaptionTrack(captionTrack, srv3Contents);
                        });
                    }
                    else
                    {
                        srv3Contents = string.Empty;
                        currentVideoSource.UpdateCaptionTrack(null, srv3Contents);
                    }
                }
            });

            showVideoMetadataOnWindowTitle.BindValueChanged(_ =>
            {
                Schedule(() =>
                {
                    updateWindowTitle();
                });
            }, true);

            settingsContainer.VideoQualitySettings.Current.BindValueChanged(quality =>
            {
                if (currentVideoSource != null && isVideoLoading == false)
                {
                    Task.Run(async () =>
                    {
                        Schedule(async () =>
                        {
                            SetVideoSourceNew(videoId, false, LoadType.VideoOnly);
                        });
                    });
                }
            });

            settingsContainer.AudioQualitySettings.Current.BindValueChanged(quality =>
            {
                if (currentVideoSource != null && isVideoLoading == false)
                {
                    Task.Run(async () =>
                    {
                        Schedule(async () =>
                        {
                            SetVideoSourceNew(videoId, false, LoadType.AudioOnly, quality.NewValue);
                        });
                    });
                }
            });

            videoVolume.BindValueChanged(volume =>
            {
                //this.TransformBindableTo(volumeTextRolling, (volume.NewValue * masterVolume.Value), 400, Easing.OutQuint);
                volumeText.SetText($"{(int)Math.Round((volume.NewValue * masterVolume.Value) * 100)}%");
                if (volume.NewValue > 0.5)
                {
                    volumeIcon.Icon = MaterialSymbols.Filled.VolumeUp;
                }
                else if (volume.NewValue >= 0.01)
                {
                    volumeIcon.Icon = MaterialSymbols.Filled.VolumeDown;
                }
                else
                {
                    volumeIcon.Icon = MaterialSymbols.Filled.VolumeMute;
                }
            }, true);

            masterVolume.BindValueChanged(volume =>
            {
                //this.TransformBindableTo(volumeTextRolling, (volume.NewValue * videoVolume.Value), 400, Easing.OutQuint);
                volumeText.SetText($"{(int)Math.Round((volume.NewValue * videoVolume.Value) * 100)}%");
                if (volume.NewValue > 0.5)
                {
                    volumeIcon.Icon = MaterialSymbols.Filled.VolumeUp;
                }
                else if (volume.NewValue >= 0.01)
                {
                    volumeIcon.Icon = MaterialSymbols.Filled.VolumeDown;
                }
                else
                {
                    volumeIcon.Icon = MaterialSymbols.Filled.VolumeMute;
                }
            }, true);

            alwaysUseOriginalAudio.BindValueChanged(enabled =>
            {
                if (currentVideoSource != null)
                {
                    Task.Run(async () =>
                    {
                        SetVideoSourceNew(videoId, true, LoadType.AudioOnly);
                    });
                }
            }, true);

            adjustPitch.BindValueChanged(value =>
            {
                currentVideoSource?.UpdatePreservePitch(value.NewValue);
            });

            audioLanguage.BindValueChanged(_ =>
            {
                if (currentVideoSource != null)
                {
                    Task.Run(async () =>
                    {
                        SetVideoSourceNew(videoId, true, LoadType.AudioOnly);
                    });
                }
            });

            captionLanguage.BindValueChanged(lang =>
            {
                if (currentVideoSource != null)
                {
                    Task.Run(async () =>
                    {
                        var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                        var trackInfo = trackManifest.TryGetByLanguage(api.ParseCaptionLanguage(lang.NewValue));

                        ClosedCaptionTrack captionTrack = null;

                        if (trackInfo != null)
                        {
                            Schedule(() =>
                            {
                                Toast toast = new TrackedSettingToast(new osu.Framework.Configuration.Tracking.SettingDescription(captionLanguage.Value, AXPlayerStrings.CaptionLanguage, (trackInfo.IsAutoGenerated ? AXPlayerStrings.CaptionAutoGen(captionLanguage.Value.GetLocalisableDescription()) : captionLanguage.Value.GetLocalisableDescription()), "Shift+C"), false);

                                onScreenDisplay.Display(toast);
                            });

                            captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);
                        }

                        currentVideoSource.UpdateCaptionTrack(captionTrack, string.Empty);
                    });
                }
            });

            idleTracker.IsIdle.BindValueChanged(idle =>
            {
                if (idle.NewValue == true)
                {
                    hideControls();
                }
                else
                {
                    showControls();
                }
            }, true);

            reverbEnabled.BindValueChanged(_ =>
            {
                reverbSettings.ClearTransforms();
                reverbSettings.AutoSizeDuration = 400;
                reverbSettings.AutoSizeEasing = Easing.OutQuint;

                updateAudioEffectsVisibility();
            });

            rotateEnabled.BindValueChanged(_ =>
            {
                rotateSettings.ClearTransforms();
                rotateSettings.AutoSizeDuration = 400;
                rotateSettings.AutoSizeEasing = Easing.OutQuint;

                updateAudioEffectsVisibility();
            });

            echoEnabled.BindValueChanged(_ =>
            {
                echoSettings.ClearTransforms();
                echoSettings.AutoSizeDuration = 400;
                echoSettings.AutoSizeEasing = Easing.OutQuint;

                updateAudioEffectsVisibility();
            });

            distortionEnabled.BindValueChanged(_ =>
            {
                distortionSettings.ClearTransforms();
                distortionSettings.AutoSizeDuration = 400;
                distortionSettings.AutoSizeEasing = Easing.OutQuint;

                updateAudioEffectsVisibility();
            });
            updateAudioEffectsVisibility();

            videoProgress.BindValueChanged(seek =>
            {
                if (seekbar.IsDragged)
                {
                    currentVideoSource?.SeekTo(seek.NewValue * 1000);
                }
            });

            uiVisible.BindValueChanged(visible =>
            {
                Schedule(() =>
                {
                    if (visible.NewValue)
                    {
                        userInterfaceContainer.Show();
                    }
                    else
                    {
                        userInterfaceContainer.Hide();
                    }
                });
            }, true);

            void updateAudioEffectsVisibility()
            {
                try
                {
                    //reverb
                    if (reverbEnabled.Value == false)
                        reverbSettings.ResizeHeightTo(0, 400, Easing.OutQuint);

                    reverbSettings.AutoSizeAxes = reverbEnabled.Value != false ? Axes.Y : Axes.None;

                    //rotate
                    if (rotateEnabled.Value == false)
                        rotateSettings.ResizeHeightTo(0, 400, Easing.OutQuint);

                    rotateSettings.AutoSizeAxes = rotateEnabled.Value != false ? Axes.Y : Axes.None;

                    //echo
                    if (echoEnabled.Value == false)
                        echoSettings.ResizeHeightTo(0, 400, Easing.OutQuint);

                    echoSettings.AutoSizeAxes = echoEnabled.Value != false ? Axes.Y : Axes.None;

                    //distortion
                    if (distortionEnabled.Value == false)
                        distortionSettings.ResizeHeightTo(0, 400, Easing.OutQuint);

                    distortionSettings.AutoSizeAxes = distortionEnabled.Value != false ? Axes.Y : Axes.None;
                }
                catch
                {
                }
            }
        }

        public void GetReportReasons()
        {
            if (googleOAuth2.SignedIn.Value == false)
                return;

            IList<VideoAbuseReportReasonItem> wth2 = api.GetVideoAbuseReportReasons();

            Schedule(() =>
            {
                reportReason.Items = wth2;
                reportReason.Current.Value = wth2[0];
            });
        }

        [Resolved]
        private ScreenshotManager screenshotManager { get; set; }

        private ProjectYomiTextFlowContainer infoForNerds;

        private Bindable<float> scalingPositionX = null!;
        private Bindable<float> scalingPositionY = null!;
        private Bindable<float> scalingSizeX = null!;
        private Bindable<float> scalingSizeY = null!;

        private FormSliderBar<float> dimSlider = null!;
        private FillFlowContainer<SettingsItemV2> scalingSettings = null!;
        private Bindable<ScalingMode> scalingMode = null!;

        private bool automaticRendererInUse;

        private IBindable<bool> uiVisible;

        private void updatePlaybackSpeedDisplay()
        {
            Schedule(() =>
            {
                YouTubeVideoPlayer source = currentVideoSource;

                // Once a source has been disposed it no longer reflects the configured playback speed,
                // so fall back to the view's own bindable instead of showing a stale value.
                double? sourceSpeed = source != null && source.IsPlaybackAvailable && source.PlaybackSpeed != null
                    ? source.PlaybackSpeed.Value
                    : null;

                speedText.SetText(PlaybackSpeedDisplay.Format(PlaybackSpeedDisplay.ResolveSpeed(playbackSpeed.Value, sourceSpeed)));
            });
        }

        private void hideControls()
        {
            if (isControlVisible == true)
            {
                playbackSpeedContainer.HidePopover();
                videoVolumeControlContainer.HidePopover();
                isControlVisible = false;
                uiContainer.FadeOutFromOne(250);
                uiGradientContainer.FadeOutFromOne(250);
                sessionStatics.GetBindable<bool>(Static.IsControlVisible).Value = false;
            }
        }

        [Resolved]
        private SessionStatics sessionStatics { get; set; }

        private async Task checkForUpdates()
        {
            if (updateManager == null || game == null)
                return;

            // ------------------------------
            //                              |
            //                              v      bro what
            CancellationTokenSource nanahiraSingsHope = new CancellationTokenSource();

            //game.UpdateManagerVersionText.Value = AXPlayerStrings.CheckingUpdate;

            game.UpdateButtonEnabled.Value = false;

            try
            {
                bool foundUpdate = await updateManager.CheckForUpdateAsync(nanahiraSingsHope.Token).ConfigureAwait(true);

                if (!foundUpdate)
                {
                    /*
                    alert.Text = NekoPlayerStrings.RunningLatestRelease(game.Version);
                    alert.Show();
                    */
                    if (settingsContainer.IsVisible || updaterOverlay.IsVisible)
                    {
                        Schedule(() =>
                        {
                            //notificationOverlay.Push(new PushNotificationContainer(MaterialSymbols.Filled.CheckCircle, Color4.Green, AXPlayerStrings.RunningLatestRelease(game.Version), AXPlayerStrings.Updates));
                            newToastOverlay.ShowToast(AXPlayerStrings.RunningLatestRelease(game.Version));
                        });
                        /*
                        ToastBase toast = new ToastWithIcon(NekoPlayerStrings.Updates, NekoPlayerStrings.RunningLatestRelease(game.Version), MaterialSymbols.Filled.CheckCircle);

                        onScreenDisplay.Display(toast);
                        */
                    }

                    game.UpdateStatus.Value = Updater.UpdaterStatus.NoUpdates;
                    //game.UpdateManagerVersionText.Value = game.Version;
                    game.UpdateButtonEnabled.Value = true;
                }
            }
            catch
            {
                game.UpdateStatus.Value = Updater.UpdaterStatus.Error;
                //game.UpdateManagerVersionText.Value = game.Version;
                game.UpdateButtonEnabled.Value = true;
            }
            finally
            {
            }
        }

        public override bool CursorVisible => (isControlVisible || isAnyOverlayOpen.Value);

        private SettingsItemV2 resolutionFullscreenDropdownCore, resolutionWindowedDropdownCore, displayDropdownCore, minimiseOnFocusLossCheckboxCore, checkForUpdatesButtonCore;

        private FormCheckBox hwAccelCheckbox;

        private void showControls()
        {
            if (isControlVisible == false)
            {
                isControlVisible = true;
                uiContainer.FadeInFromZero(125);
                uiGradientContainer.FadeInFromZero(125);
                sessionStatics.GetBindable<bool>(Static.IsControlVisible).Value = true;
            }
        }

        private IBindable<bool> cursorInWindow;
        private IWindow? window;
        private SettingsItemV2 windowModeDropdownSettings;

        private partial class RoundedSliderBarWithoutTooltip : Graphics.UserInterface.Legacy.RoundedSliderBar<double>
        {
            public override LocalisableString TooltipText => "";
        }

        private void updateDisplaySettingsVisibility()
        {
            if (windowModeDropdown.Current.Value == WindowMode.Fullscreen && resolutionsFullscreen.Count > 1)
            {
                resolutionFullscreenDropdownCore.Show();
            }
            else
            {
                resolutionFullscreenDropdownCore.Hide();
            }

            if (windowModeDropdown.Current.Value == WindowMode.Windowed && resolutionsFullscreen.Count > 1)
            {
                resolutionWindowedDropdownCore.Show();
            }
            else
            {
                resolutionWindowedDropdownCore.Hide();
            }

            if (displayDropdown.Items.Count() > 1)
            {
                displayDropdownCore.Show();
            }
            else
            {
                displayDropdownCore.Hide();
            }

            if (RuntimeInfo.IsDesktop && windowModeDropdown.Current.Value == WindowMode.Fullscreen)
            {
                minimiseOnFocusLossCheckboxCore.Show();
            }
            else
            {
                minimiseOnFocusLossCheckboxCore.Hide();
            }

            if (host.Window?.SafeAreaPadding.Value.Total != Vector2.Zero)
            {
                safeAreaConsiderationsCanBeShown.Show();
            }
            else
            {
                safeAreaConsiderationsCanBeShown.Hide();
            }

            /*
        resolutionFullscreenCanBeShown.Value = windowModeDropdown.Current.Value == WindowMode.Fullscreen && resolutionsFullscreen.Count > 1;
        displayDropdownCanBeShown.Value = windowModeDropdown.Current.Value == WindowMode.Windowed && resolutionsWindowed.Count > 1;
        minimiseOnFocusLossCanBeShown.Value = RuntimeInfo.IsDesktop && windowModeDropdown.Current.Value == WindowMode.Fullscreen;
            */
        }

        private readonly BindableList<Size> resolutionsFullscreen = new BindableList<Size>(new[] { new Size(9999, 9999) });
        private readonly BindableList<Size> resolutionsWindowed = new BindableList<Size>();
        private readonly Bindable<Size> windowedResolution = new Bindable<Size>();
        private readonly IBindable<FullscreenCapability> fullscreenCapability = new Bindable<FullscreenCapability>(FullscreenCapability.Capable);

        private Bindable<Size> sizeFullscreen = null!;
        private Bindable<Size> sizeWindowed = null!;

        private readonly BindableBool resolutionFullscreenCanBeShown = new BindableBool(true);
        private readonly BindableBool resolutionWindowedCanBeShown = new BindableBool(true);
        private readonly BindableBool displayDropdownCanBeShown = new BindableBool(true);
        private readonly BindableBool minimiseOnFocusLossCanBeShown = new BindableBool(true);
        private SettingsItemV2 safeAreaConsiderationsCanBeShown;

        private FormDropdown<Size> resolutionFullscreenDropdown = null!;
        private FormDropdown<Size> resolutionWindowedDropdown = null!;
        private FormDropdown<Display> displayDropdown = null!;
        private FormDropdown<WindowMode> windowModeDropdown = null!;

        private readonly Bindable<SettingsNote.Data?> windowModeDropdownNote = new Bindable<SettingsNote.Data?>();

        private BindableNumber<double> playbackSpeed = new BindableNumber<double>(1)
        {
            MinValue = 0.1,
            MaxValue = 4,
            Precision = 0.01,
        };

        private void updateWindowTitle()
        {
            Task.Run(async () =>
            {
                string channelTitle = string.Empty;
                string videoTitle = string.Empty;

                channelTitle = TruncateWithEllipsis(api.GetLocalizedChannelTitle(channelData), 40);
                videoTitle = TruncateWithEllipsis(api.GetLocalizedVideoTitle(videoData), 50);

                if ((showVideoMetadataOnWindowTitle.Value) && (videoData != null))
                {
                    Schedule(() => game.RequestUpdateWindowTitle($"{channelTitle} - {videoTitle}"));
                }
                else
                {
                    Schedule(() => game.RequestUpdateWindowTitle(string.Empty));
                }
            });
        }

        public string TruncateWithEllipsis(string? value, int maxLength) => DiscordPresenceContent.TruncateWithEllipsis(value, maxLength);

        private partial class DisplaySettingsDropdown : FormDropdown<Display>
        {
            protected override LocalisableString GenerateItemText(Display item)
            {
                return $"{item.Index}: {item.Name} ({item.Bounds.Width}x{item.Bounds.Height})";
            }
        }

        private partial class ResolutionSettingsDropdown : FormDropdown<Size>
        {
            protected override LocalisableString GenerateItemText(Size item)
            {
                if (item == new Size(9999, 9999))
                    return AXPlayerStrings.Default;

                return $"{item.Width}x{item.Height}";
            }
        }

        private IDisposable? duckOperation;

        private void showOverlayContainer(OverlayContainer overlayContent)
        {
            if (playOverlaySFX.Value)
                overlayShowSample.Play();

            if (overlayContent is BottomOverlayContainer)
            {
                isAnyOverlayOpen.Value = true;
                overlayContent.IsVisible = true;
                //videoContainer.ScaleTo(1.03f, 250, Easing.OutQuart);
                videoScalingContainer?.BlurTo(new Vector2(4), 250, Easing.OutQuart);
                videoContainer?.BlurTo(new Vector2(4), 250, Easing.OutQuart);
                overlayFadeContainer.FadeTo(0.5f, 250, Easing.OutQuart);
                overlayContent.BlurTo(new Vector2(15));
                overlayContent.BlurTo(Vector2.Zero, 500, Easing.OutExpo);
                overlayContent.Show();
                overlayContent.MoveToY(200);
                overlayContent.MoveToY(0, 500, Easing.OutExpo);
                overlayContent.FadeInFromZero(250, Easing.OutQuart);
                //overlayShowSample.Play();
            }
            else if (overlayContent is SideOverlayContainer)
            {
                isAnyOverlayOpen.Value = true;
                overlayContent.IsVisible = true;
                videoScalingContainer?.BlurTo(new Vector2(4), 250, Easing.OutQuart);
                videoContainer?.BlurTo(new Vector2(4), 250, Easing.OutQuart);
                overlayFadeContainer.FadeTo(0.5f, 250, Easing.OutQuart);
                overlayContent.Show();
                overlayContent.MoveToX(500);
                overlayContent.MoveToX(0, 500, Easing.OutQuint);
                overlayContent.FadeInFromZero(250, Easing.OutQuart);
            }
            else
            {
                isAnyOverlayOpen.Value = true;
                overlayContent.IsVisible = true;
                videoScalingContainer?.BlurTo(new Vector2(4), 250, Easing.OutQuart);
                videoContainer?.BlurTo(new Vector2(4), 250, Easing.OutQuart);
                overlayFadeContainer.FadeTo(0.5f, 250, Easing.OutQuart);
                overlayContent.Show();
                overlayContent.ScaleTo(0.8f);
                overlayContent.ScaleTo(1f, 750, Easing.OutElastic);
                overlayContent.FadeInFromZero(250, Easing.OutQuart);
            }
        }

        private void hideOverlayContainer(OverlayContainer overlayContent)
        {
            if (playOverlaySFX.Value)
                overlayHideSample.Play();

            if (overlayContent is BottomOverlayContainer)
            {
                overlayContent.IsVisible = false;
                isAnyOverlayOpen.Value = false;
                //overlayHideSample.Play();
                videoScalingContainer?.BlurTo(new Vector2(0), 250, Easing.OutQuart);
                videoContainer?.BlurTo(new Vector2(0), 250, Easing.OutQuart);
                overlayFadeContainer.FadeTo(0f, 250, Easing.OutQuart);
                overlayContent.BlurTo(new Vector2(15), 500, Easing.OutExpo);
                overlayContent.MoveToY(200, 500, Easing.OutQuart);
                overlayContent.FadeOutFromOne(250, Easing.OutQuart);
            }
            else if (overlayContent is SideOverlayContainer)
            {
                overlayContent.IsVisible = false;
                isAnyOverlayOpen.Value = false;
                videoScalingContainer?.BlurTo(new Vector2(0), 250, Easing.OutQuart);
                videoContainer?.BlurTo(new Vector2(0), 250, Easing.OutQuart);
                overlayFadeContainer.FadeTo(0f, 250, Easing.OutQuart);
                overlayContent.MoveToX(500, 500, Easing.OutQuart);
                overlayContent.FadeOutFromOne(250, Easing.OutQuart);
            }
            else
            {
                overlayContent.IsVisible = false;
                isAnyOverlayOpen.Value = false;
                videoScalingContainer?.BlurTo(new Vector2(0), 250, Easing.OutQuart);
                videoContainer?.BlurTo(new Vector2(0), 250, Easing.OutQuart);
                overlayFadeContainer.FadeTo(0f, 250, Easing.OutQuart);
                overlayContent.ScaleTo(0.8f, 250, Easing.OutQuart);
                overlayContent.FadeOutFromOne(250, Easing.OutQuart);
            }
        }

        private bool isLoadVideoContainerVisible = false;

        private Bindable<bool> isAnyOverlayOpen;

        private readonly Bindable<Display> currentDisplay = new Bindable<Display>();

        private GhostIcon ghostIcon;

        [Resolved]
        private PrismPlayerAppBase app { get; set; }

        [Resolved(canBeNull: true)]
        private UpdateManager updateManager { get; set; }

        private YouTubeVideoPlayer currentVideoSource;

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private YouTubeAPI api { get; set; }

        public void Search()
        {
            foreach (var item in searchResultContainer.Children)
            {
                item.Expire();
            }

            IList<SearchResult> searchResults = api.GetSearchResult(searchTextBox.Text, orderEnum: SearchResource.ListRequest.OrderEnum.Relevance);
            foreach (SearchResult item in searchResults)
            {
                if (item.Id.Kind == "youtube#video")
                {
                    YouTubeSearchResultView wth = new YouTubeSearchResultView()
                    {
                        RelativeSizeAxes = Axes.X,
                    };

                    searchResultContainer.Add(wth);

                    wth.ClickAction = async _ =>
                    {
                        ClearPlaylistItems();
                        SetVideoSourceNew(item.Id.VideoId);
                    };

                    wth.Enabled.Value = true;

                    wth.Data = item;

                    wth.UpdateData();
                }
                else if (item.Id.Kind == "youtube#playlist")
                {
                    YouTubeSearchResultView wth = new YouTubeSearchResultView()
                    {
                        RelativeSizeAxes = Axes.X,
                    };

                    searchResultContainer.Add(wth);

                    wth.ClickAction = async _ =>
                    {
                        SetPlaylist(item.Id.PlaylistId).FireAndForget();
                    };

                    wth.Enabled.Value = true;

                    wth.Data = item;

                    wth.UpdateData();
                }
            }
        }

        private Random random;

        /// <summary>
        /// Everything a presence update needs, snapshotted on the update thread so the build never
        /// touches bindables, the video source or the config from a background thread.
        /// </summary>
        private readonly record struct PresenceRequest(
            bool Enabled,
            DiscordPresenceVisibility Visibility,
            DiscordActivityType ActivityType,
            bool ShowTimestamps,
            bool ShowButtons,
            string DetailsTemplate,
            string StateTemplate,
            string ButtonLabelTemplate,
            Google.Apis.YouTube.v3.Data.Video? Video,
            bool IsPlaying,
            double ProgressSeconds,
            double PlaybackSpeed,
            DateTime CapturedAtUtc,
            string ContentKey);

        /// <summary>
        /// The presence strings of the current video, resolved once per video and settings change.
        /// </summary>
        /// <remarks>
        /// Resolving them costs a channel request and possibly a translation, so they are never
        /// recomputed for updates that only change the playback position or the play state.
        /// </remarks>
        private sealed class PresenceContent
        {
            public string VideoTitle = string.Empty;
            public string ChannelTitle = string.Empty;
            public string VideoUrl = string.Empty;
            public string ChannelUrl = string.Empty;
            public string ThumbnailUrl = string.Empty;
            public double DurationSeconds;

            /// <summary>
            /// The text of the activity the current video is announced through, resolved per activity type.
            /// </summary>
            public PresenceStrings Strings = PresenceStrings.EMPTY;
        }

        /// <summary>
        /// The localised texts which depend on the configured activity name.
        /// </summary>
        private readonly record struct PresenceStrings(string ActivityName, string FallbackDetails, string FallbackButtonLabel)
        {
            public static readonly PresenceStrings EMPTY = new PresenceStrings(string.Empty, string.Empty, string.Empty);
        }

        private readonly object presenceRequestLock = new object();

        private PresenceRequest? pendingPresenceRequest;
        private bool presenceBuildRunning;

        // Only touched by the single background presence worker.
        private PresenceContent? cachedPresenceContent;
        private string? cachedPresenceContentKey;
        private DiscordActivityType? cachedPresenceStringsActivityType;

        private void updatePresence()
        {
            if (discordRPC == null)
                return;

            // Callers may run on other threads, so the snapshot is taken on the update thread.
            Schedule(() =>
            {
                queuePresenceRequest(new PresenceRequest(
                    discordRichPresenceEnabled.Value,
                    discordPresenceVisibility.Value,
                    discordPresenceActivityType.Value,
                    discordPresenceShowTimestamps.Value,
                    discordPresenceShowButtons.Value,
                    discordPresenceDetails.Value,
                    discordPresenceState.Value,
                    discordPresenceButtonLabel.Value,
                    videoData,
                    videoPlaying.Value,
                    currentVideoSource != null ? currentVideoSource.VideoProgress.Value : 0,
                    playbackSpeed.Value,
                    DateTime.UtcNow,
                    buildPresenceContentKey()));
            });
        }

        /// <summary>
        /// The key the resolved presence content is cached under. It covers everything the resolved
        /// titles depend on, so changing a related setting rebuilds them exactly once.
        /// </summary>
        private string buildPresenceContentKey()
        {
            if (videoData == null)
                return string.Empty;

            return $"{videoData.Id}|{localeBindable.Value}|{usernameDisplayMode.Value}|{appGlobalConfig.Get<VideoMetadataTranslateSource>(AXPlayerSetting.VideoMetadataTranslateSource)}";
        }

        private void queuePresenceRequest(PresenceRequest request)
        {
            lock (presenceRequestLock)
            {
                // Only the newest state matters: a request that arrived while the worker was busy is
                // replaced instead of being built and sent one after another.
                pendingPresenceRequest = request;

                if (presenceBuildRunning)
                    return;

                presenceBuildRunning = true;
            }

            Task.Run(processPresenceRequests).FireAndForget();
        }

        /// <summary>
        /// Drains the queued presence requests on a background thread until nothing is left, so a
        /// burst of calls (seeking, skipping, settings) costs a single worker.
        /// </summary>
        private void processPresenceRequests()
        {
            while (true)
            {
                PresenceRequest request;

                lock (presenceRequestLock)
                {
                    if (pendingPresenceRequest == null)
                    {
                        presenceBuildRunning = false;
                        return;
                    }

                    request = pendingPresenceRequest.Value;
                    pendingPresenceRequest = null;
                }

                try
                {
                    applyPresence(request);
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"[Discord] Failed to build the rich presence: {e.GetDescription()}");
                }
            }
        }

        private void applyPresence(PresenceRequest request)
        {
            DiscordRPCClient? rpc = discordRPC;

            if (rpc == null)
                return;

            Google.Apis.YouTube.v3.Data.Video? video = request.Video;

            if (!request.Enabled || !request.IsPlaying || video == null)
            {
                rpc.ClearPresence();
                return;
            }

            string videoUrl = $"https://youtu.be/{video.Id}";

            // An empty label template falls back to the label which matched the configured activity's name.
            string fallbackButtonLabel = getFallbackButtonLabel();

            DiscordRPC.Button? watchButton = request.ShowButtons
                ? new DiscordRPC.Button
                {
                    Label = DiscordPresenceContent.ResolveButtonLabel(request.ButtonLabelTemplate, fallbackButtonLabel),
                    Url = videoUrl,
                }
                : null;

            if (request.Visibility == DiscordPresenceVisibility.Limited)
            {
                rpc.UpdatePresence(new RichPresence
                {
                    Type = ActivityType.Watching,
                    State = getFallbackDetails(),
                    Timestamps = request.ShowTimestamps ? new Timestamps { Start = request.CapturedAtUtc } : null,
                    Assets = new Assets { LargeImageKey = "prismplayericon" },
                    Buttons = watchButton != null ? [watchButton] : null,
                });

                return;
            }

            PresenceContent content = getOrCreatePresenceContent(request);
            PresenceStrings strings = content.Strings;

            // Discord mirrors the activity name in its own UI, where an empty one is not allowed.
            string activityName = string.IsNullOrWhiteSpace(strings.ActivityName) ? "Prism Player" : strings.ActivityName;

            // A template which renders to nothing is omitted instead of being sent as an empty string.
            string? details = DiscordPresenceContent.ResolveTemplate(request.DetailsTemplate, content.VideoTitle, content.ChannelTitle, request.PlaybackSpeed);

            if (details == null)
                details = DiscordPresenceContent.TruncateWithEllipsis(strings.FallbackDetails, DiscordPresenceContent.MaximumLength);

            string? state = DiscordPresenceContent.ResolveTemplate(request.StateTemplate, content.VideoTitle, content.ChannelTitle, request.PlaybackSpeed);

            Assets assets = new Assets
            {
                LargeImageUrl = content.VideoUrl,
                SmallImageText = "Prism Player",
                SmallImageKey = "prismplayericon",
            };

            if (!string.IsNullOrEmpty(content.ThumbnailUrl))
                assets.LargeImageKey = content.ThumbnailUrl;

            RichPresence presence = new RichPresence
            {
                Name = activityName,
                Type = ActivityType.Watching,

                // Discord rejects a status display and its target for an activity when the corresponding text is missing.
                Details = details,
                State = state,
                DetailsUrl = string.IsNullOrEmpty(details) ? null : content.VideoUrl,
                StateUrl = string.IsNullOrEmpty(state) || string.IsNullOrEmpty(content.ChannelUrl) ? null : content.ChannelUrl,
                Assets = assets,
                Buttons = watchButton != null ? [watchButton] : null,
            };

            if (!string.IsNullOrEmpty(details))
                presence.StatusDisplay = StatusDisplayType.Details;

            if (request.ShowTimestamps && DiscordPresenceContent.TryResolveTimestamps(request.ProgressSeconds, content.DurationSeconds, request.PlaybackSpeed, request.CapturedAtUtc, out DateTime start, out DateTime end))
                presence.Timestamps = new Timestamps { Start = start, End = end };

            rpc.UpdatePresence(presence);
        }

        private PresenceContent getOrCreatePresenceContent(PresenceRequest request)
        {
            PresenceContent? cached = cachedPresenceContent;

            if (cached != null && string.Equals(cachedPresenceContentKey, request.ContentKey, StringComparison.Ordinal))
            {
                if (cachedPresenceStringsActivityType != request.ActivityType)
                {
                    cached.Strings = resolvePresenceStrings(request.ActivityType);
                    cachedPresenceStringsActivityType = request.ActivityType;
                }

                return cached;
            }

            Google.Apis.YouTube.v3.Data.Video video = request.Video!;

            PresenceContent content = new PresenceContent
            {
                VideoTitle = api.GetLocalizedVideoTitle(video),
                VideoUrl = $"https://youtu.be/{video.Id}",
                ThumbnailUrl = video.Snippet?.Thumbnails?.High?.Url ?? string.Empty,
                Strings = resolvePresenceStrings(request.ActivityType),
            };

            if (DiscordPresenceContent.TryParseDurationSeconds(video.ContentDetails?.Duration, out double durationSeconds))
                content.DurationSeconds = durationSeconds;

            string? channelId = video.Snippet?.ChannelId;

            if (!string.IsNullOrWhiteSpace(channelId))
            {
                // A single lookup instead of the three the previous version performed per update.
                Channel? channel = api.TryGetChannel(channelId);

                if (channel != null)
                {
                    content.ChannelTitle = api.GetLocalizedChannelTitle(channel) ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(channel.Id))
                        content.ChannelUrl = $"https://www.youtube.com/channel/{channel.Id}";
                }
            }

            cachedPresenceContentKey = request.ContentKey;
            cachedPresenceContent = content;
            cachedPresenceStringsActivityType = request.ActivityType;

            return content;
        }

        /// <summary>
        /// Resolves the localised texts of the activity the presence is announced through.
        /// </summary>
        private PresenceStrings resolvePresenceStrings(DiscordActivityType activityType) => activityType switch
        {
            DiscordActivityType.PrismPlayer => new PresenceStrings("Prism Player", getFallbackDetails(), getFallbackButtonLabel()),
            _ => new PresenceStrings("YouTube", getFallbackDetails(), getFallbackButtonLabel()),
        };

        /// <summary>
        /// The text shown when the configured details template renders to nothing.
        /// </summary>
        private string getFallbackDetails() => resolveLocalisableString(AXPlayer_DiscordRPCStrings.WatchingVideo);

        /// <summary>
        /// The button label used when the configured label template renders to nothing.
        /// </summary>
        private string getFallbackButtonLabel() => resolveLocalisableString(AXPlayer_DiscordRPCStrings.WatchOnYouTube);

        /// <summary>
        /// Resolves a <see cref="LocalisableString"/> in the current locale.
        /// </summary>
        /// <remarks>Called from the background presence worker, so the localisation manager is only read here.</remarks>
        private string resolveLocalisableString(LocalisableString value) => localisationManager?.GetLocalisedString(value) ?? value.ToString();

        /// <summary>
        /// Used to resolve the presence texts in the user's locale from the background presence worker.
        /// </summary>
        [Resolved(canBeNull: true)]
        private LocalisationManager localisationManager { get; set; }

        private int partySize = 1;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            ghostIcon.Loop(t =>
                t.MoveToY(-10, 2000, Easing.InOutSine)
                 .Then()
                 .MoveToY(0, 2000, Easing.InOutSine)
            );

            random = new Random();

            videoPlaying.BindValueChanged(value =>
            {
                updatePresence();
            });

            playbackSpeed.BindValueChanged(speed =>
            {
                // Update the display before touching the video source. Forwarding the speed to a
                // disposed source must never be able to abort this handler.
                updatePlaybackSpeedDisplay();
                setPlaybackSpeed(speed.NewValue);
                updatePresence();
                //this.TransformBindableTo(speedTextRolling, speed.NewValue, 400, Easing.OutQuint);
            }, true);

            //check updates for LoadComplete
            if (appGlobalConfig.Get<bool>(AXPlayerSetting.CheckUpdatesOnAppOpen) == true)
            {
                if (game.IsDeployedBuild)
                    checkForUpdates().FireAndForget();
            }

            // Silently restores the persisted Google session (and imports a legacy one) without
            // ever opening the consent screen.
            Task.Run(async () => await googleOAuth2.RestoreSessionAsync());

            sessionStatics.GetBindable<bool>(Static.IsControlVisible).Value = true;

            cursorInWindow?.BindValueChanged(active =>
            {
                if (active.NewValue == false)
                {
                    Schedule(() => hideControls());
                }
                else
                {
                    Schedule(() => showControls());
                }
            });

            loadBtn.Action = async () =>
            {
                ClearPlaylistItems();
                Schedule(async () =>
                {
                    YoutubeExplode.Playlists.PlaylistId? playlistId = YoutubeExplode.Playlists.PlaylistId.TryParse(videoIdBox.Text);
                    YoutubeExplode.Videos.VideoId? videoId = YoutubeExplode.Videos.VideoId.TryParse(videoIdBox.Text);

                    if (videoId != null && !string.IsNullOrEmpty(videoId.Value))
                    {
                        SetVideoSourceNew(videoIdBox.Text);
                    }
                    else
                    {
                        SetPlaylist(videoIdBox.Text).FireAndForget();
                    }
                });
            };

            loadPlaylistBtn.ClickAction = async _ =>
            {
                SetPlaylist(playlistIdBox.Text).FireAndForget();
            };

            searchButton.ClickAction = _ =>
            {
                Search();
            };

            searchOpenButton.ClickAction = _ =>
            {
                showOverlayContainer(searchContainer);
            };

            reportOpenButton.ClickAction = _ =>
            {
                showOverlayContainer(reportAbuseOverlay);
            };

            playlistOpenButton.ClickAction = _ =>
            {
                showOverlayContainer(playlistOverlay);
            };

            audioEffectsOpenButton.ClickAction = _ =>
            {
                showOverlayContainer(audioEffectsOverlay);
            };

            loadPlaylistOpenButton.ClickAction = _ =>
            {
                hideOverlays();
                showOverlayContainer(loadPlaylistContainer);
            };

            commentOpenButton.ClickAction = _ =>
            {
                if (!commentsDisabled)
                {
                    showOverlayContainer(commentsContainer);
                }
            };

            loadBtnOverlayShow.ClickAction = _ => showOverlayContainer(loadVideoContainer);
            settingsOverlayShowBtn.ClickAction = _ => showOverlayContainer(settingsContainer);
        }

        private void hideOverlays()
        {
            foreach (var item in overlayContainers)
            {
                if (item.IsVisible == true)
                {
                    hideOverlayContainer(item);
                }
            }
        }

        public void GetLocalizedVideoDescriptionRemake(Google.Apis.YouTube.v3.Data.Video videoData)
        {
            string str = api.GetLocalizedVideoDescription(videoData);

            videoDescription.Text = string.Empty;

            List<YouTubeDescriptionTextToken> list = AXPlayerDescriptionParser.Parse(str);

            foreach (YouTubeDescriptionTextToken item in list)
            {
                switch (item.Type)
                {
                    case YouTubeDescriptionTokenType.Text:
                        videoDescription.AddText(item.Value);
                        break;
                    case YouTubeDescriptionTokenType.Url:
                        videoDescription.AddArbitraryDrawable(new UrlRedirectDisplay(item.Value));
                        break;
                    case YouTubeDescriptionTokenType.Mention:
                        videoDescription.AddLink(item.Value, $"https://www.youtube.com/{item.Value}", AXPlayerStrings.YouTubeHandleViewProfile(item.Value), s => s.Font = s.Font.With(weight: "Bold"));
                        break;
                    case YouTubeDescriptionTokenType.Hashtag:
                        videoDescription.AddLink(item.Value, $"https://www.youtube.com/hashtag/{item.Value.Replace("#", string.Empty)}", AXPlayerStrings.Hashtag(item.Value), s => s.Font = s.Font.With(weight: "Bold"));
                        break;
                    case YouTubeDescriptionTokenType.Timestamp:
                        videoDescription.AddArbitraryDrawable(new TimestampButton(item.Value)
                        {
                            TimestampClicked = second =>
                            {
                                Logger.Log(second.ToString());
                                hideOverlays();
                                seekTo((second / 60) * 1000);
                            },
                        });
                        break;
                }
            }
        }

        public async Task SetPlaylist(string playlistId)
        {
            Schedule(async () =>
            {
                Playlist playlist = api.GetPlaylistInfo(playlistId);
                IList<PlaylistItem> playlistItems = await api.GetPlaylistItems(playlistId);

                SetPlaylistInfo(playlist);
                await SetPlaylistItems(playlistItems);

                playlistIdBox.Text = string.Empty;
            });
        }

        private List<OverlayContainer> overlayContainers = new List<OverlayContainer>();

        [Resolved]
        private VolumeOverlay volume { get; set; }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            // ignore seek shortcuts on focused to text box
            if (currentVideoSource == null || ((e.Target.GetType() == typeof(ProjectYomiTextBox)) || (e.Target.GetType() == typeof(FormTextBox)) || (e.Target.GetType() == typeof(FormNumberBox)) || (e.Target.GetType() == typeof(FormNumberBox.InnerNumberBox)) || (e.Target.GetType() == typeof(FormNumberBox.InnerTextBox))))
                return true;

            if (!e.ControlPressed && e.Key >= Key.Number0 && e.Key <= Key.Number9)
            {
                int digit = e.Key - Key.Number0;
                double target = currentVideoSource.VideoProgress.MaxValue * (digit / 10.0);

                currentVideoSource?.SeekTo(target * 1000);
                //updatePresence();
                showControls();
            }

            if (!e.ControlPressed && e.Key >= Key.Keypad0 && e.Key <= Key.Keypad9)
            {
                int digit = e.Key - Key.Keypad0;
                double target = currentVideoSource.VideoProgress.MaxValue * (digit / 10.0);

                currentVideoSource?.SeekTo(target * 1000);
                //updatePresence();
                showControls();
            }

            return true;
        }

        private readonly PlaybackHold playbackHold = new PlaybackHold();
        private YouTubeVideoPlayer holdPlayer;
        private YouTubeVideoPlayer boostedPlayer;
        private PlaybackHoldIndicator playbackHoldIndicator;
        private WindowMode windowModeBeforeFullscreen = WindowMode.Windowed;

        private void configurePlaybackHold(YouTubeVideoPlayer player)
        {
            var input = player.HoldInput;
            input.CanInteract = () => currentVideoSource == player && canInteractWithVideo();
            input.Pressed = () => beginPlaybackHold(PlaybackHoldSource.Video);
            input.Released = () => endPlaybackHold(PlaybackHoldSource.Video);
            input.Clicked = togglePlaybackFromHold;
            input.DesktopDoubleTapped = toggleVideoFullscreen;
            input.DoubleTapped = forward =>
            {
                if (forward)
                    player.FastForward10Sec();
                else
                    player.FastRewind10Sec();
            };
        }

        private void toggleVideoFullscreen()
        {
            if (!RuntimeInfo.IsDesktop)
                return;

            if (windowMode.Value == WindowMode.Fullscreen)
                windowMode.Value = windowModeBeforeFullscreen;
            else
            {
                windowModeBeforeFullscreen = windowMode.Value;
                windowMode.Value = WindowMode.Fullscreen;
            }
        }

        private bool canInteractWithVideo() =>
            currentVideoSource?.IsPlaybackAvailable == true && !isAnyOverlayOpen.Value && game.IsActive.Value;

        private bool beginPlaybackHold(PlaybackHoldSource source)
        {
            if (currentVideoSource?.IsPlaybackAvailable != true || !game.IsActive.Value)
                return false;

            if (!playbackHold.Begin(source, Time.Current, currentVideoSource.IsPlaying()))
                return false;

            holdPlayer = currentVideoSource;
            return true;
        }

        private bool endPlaybackHold(PlaybackHoldSource source)
        {
            bool shortPress = playbackHold.End(source, Time.Current);
            updateBoostedPlayer();
            return shortPress && holdPlayer == currentVideoSource && !playbackHold.IsBoosting;
        }

        private void updatePlaybackHold()
        {
            if (!game.IsActive.Value || holdPlayer != currentVideoSource ||
                (playbackHold.IsBoosting && holdPlayer?.IsPlaying() != true))
            {
                cancelPlaybackHold();
                return;
            }

            playbackHold.Update(Time.Current);
            updateBoostedPlayer();
        }

        private void updateBoostedPlayer()
        {
            YouTubeVideoPlayer desired = playbackHold.IsBoosting && holdPlayer?.IsPlaybackAvailable == true && holdPlayer.IsPlaying()
                ? holdPlayer
                : null;
            if (desired == boostedPlayer)
                return;

            if (boostedPlayer?.IsPlaybackAvailable == true)
                boostedPlayer.SetTemporaryPlaybackSpeed(null);

            boostedPlayer = desired;
            boostedPlayer?.SetTemporaryPlaybackSpeed(2);
            playbackHoldIndicator?.SetActive(boostedPlayer != null);
        }

        private void cancelPlaybackHold()
        {
            playbackHold.Cancel();
            updateBoostedPlayer();
            holdPlayer = null;
        }

        private void togglePlaybackFromHold()
        {
            if (currentVideoSource == null || holdPlayer != currentVideoSource)
                return;

            if (currentVideoSource.IsPlaying())
                currentVideoSource.Pause(true);
            else
                currentVideoSource.Play(true);

            showControls();
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
            if (e.Action == GlobalAction.PlayPause && endPlaybackHold(PlaybackHoldSource.Space))
                togglePlaybackFromHold();
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Target is TextBox)
                return false;

            if (e.Action == GlobalAction.PlayPause && e.CurrentState.Keyboard.Keys.IsPressed(Key.Space)
                && currentVideoSource?.IsPlaybackAvailable == true)
            {
                if (!e.Repeat)
                    beginPlaybackHold(PlaybackHoldSource.Space);
                return true;
            }

            switch (e.Action)
            {
                case GlobalAction.DecreaseVolume:
                case GlobalAction.IncreaseVolume:
                    return volume.Adjust(e.Action);

                case GlobalAction.FastForward_10sec:
                    currentVideoSource?.FastForward10Sec();
                    //updatePresence();
                    return true;

                case GlobalAction.FastRewind_10sec:
                    currentVideoSource?.FastRewind10Sec();
                    //updatePresence();
                    return true;

                case GlobalAction.PreviousChapter:
                    currentVideoSource?.SeekToChapter(false);
                    return true;

                case GlobalAction.NextChapter:
                    currentVideoSource?.SeekToChapter(true);
                    return true;

                case GlobalAction.DecreasePlaybackSpeed:
                    playbackSpeed.Value -= 0.05;
                    osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    //newToastOverlay.ShowToast(AXPlayerStrings.PlaybackSpeed(playbackSpeed.Value));
                    return true;

                case GlobalAction.ResetPlaybackSpeed:
                    playbackSpeed.Value = 1;
                    osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    //newToastOverlay.ShowToast(AXPlayerStrings.PlaybackSpeed(playbackSpeed.Value));
                    return true;

                case GlobalAction.IncreasePlaybackSpeed:
                    playbackSpeed.Value += 0.05;
                    osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    //newToastOverlay.ShowToast(AXPlayerStrings.PlaybackSpeed(playbackSpeed.Value));
                    return true;

                case GlobalAction.DecreaseVideoVolume:
                    videoVolume.Value -= 0.05;
                    return true;

                case GlobalAction.IncreaseVideoVolume:
                    videoVolume.Value += 0.05;
                    return true;

                case GlobalAction.DecreasePlaybackSpeed2:
                    playbackSpeed.Value -= 0.01;
                    osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    //newToastOverlay.ShowToast(AXPlayerStrings.PlaybackSpeed(playbackSpeed.Value));
                    return true;

                case GlobalAction.IncreasePlaybackSpeed2:
                    playbackSpeed.Value += 0.01;
                    osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    //newToastOverlay.ShowToast(AXPlayerStrings.PlaybackSpeed(playbackSpeed.Value));
                    return true;
            }

            if (e.Repeat)
                return false;

            if (GlobalActionContainer.TryGetCustomPlaybackSpeedPresetIndex(e.Action, out int presetIndex))
            {
                List<double> customPresets = PlaybackSpeedPresets.Parse(appGlobalConfig.Get<string>(AXPlayerSetting.CustomPlaybackSpeedPresets));

                if (presetIndex < customPresets.Count)
                {
                    playbackSpeed.Value = customPresets[presetIndex];
                    osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    //newToastOverlay.ShowToast(AXPlayerStrings.PlaybackSpeed(playbackSpeed.Value));
                }

                return true;
            }

            switch (e.Action)
            {
                case GlobalAction.ToggleFullscreen:
                    toggleVideoFullscreen();
                    return true;

                case GlobalAction.ToggleMute:
                    return volume.Adjust(e.Action);

                case GlobalAction.RestartApp:
                    if (game?.RestartAppWhenExited() == true)
                    {
                        game.AttemptExit();
                    }
                    return true;

                case GlobalAction.QuitApp:
                    game.AttemptExit();
                    return true;

                case GlobalAction.Back:
                    hideOverlays();
                    return true;

                case GlobalAction.OpenLoadVideo:
                    if (!loadBtnOverlayShow.Enabled.Value)
                        return true;

                    if (!loadVideoContainer.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(loadVideoContainer);
                    }
                    else
                        hideOverlayContainer(loadVideoContainer);

                    return true;

                case GlobalAction.OpenSearch:
                    if (!searchContainer.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(searchContainer);
                    }
                    else
                        hideOverlayContainer(searchContainer);

                    return true;

                case GlobalAction.OpenSettings:
                    if (!settingsContainer.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(settingsContainer);
                    }
                    else
                        hideOverlayContainer(settingsContainer);

                    return true;

                case GlobalAction.OpenDescription:
                    if (!videoDescriptionContainer.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(videoDescriptionContainer);
                    }
                    else
                        hideOverlayContainer(videoDescriptionContainer);

                    return true;

                case GlobalAction.ReportAbuse:
                    if (videoData == null)
                        return true;

                    if (signedIn.Value == false)
                        return true;

                    if (!reportAbuseOverlay.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(reportAbuseOverlay);
                    }
                    else
                        hideOverlayContainer(reportAbuseOverlay);

                    return true;

                /*
            case GlobalAction.DownloadVideo:
                if (videoData == null)
                    return true;

                if (!downloadReadyContainer.IsVisible)
                {
                    currentVideoSource?.Pause();
                    hideOverlays();
                    showOverlayContainer(downloadReadyContainer);
                }
                else
                    hideOverlayContainer(downloadReadyContainer);

                return true;
                */

                case GlobalAction.OpenComments:
                    if (videoData == null)
                        return true;

                    if (commentsDisabled)
                        return true;

                    if (!commentsContainer.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(commentsContainer);
                    }
                    else
                        hideOverlayContainer(commentsContainer);

                    return true;

                case GlobalAction.OpenPlaylist:
                    if (!playlistOverlay.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(playlistOverlay);
                    }
                    else
                        hideOverlayContainer(playlistOverlay);

                    return true;

                case GlobalAction.OpenAudioEffects:
                    if (!audioEffectsOverlay.IsVisible)
                    {
                        hideOverlays();
                        showOverlayContainer(audioEffectsOverlay);
                    }
                    else
                        hideOverlayContainer(audioEffectsOverlay);

                    return true;

                case GlobalAction.PlayPause:
                    if (currentVideoSource != null)
                    {
                        if (currentVideoSource.IsPlaying())
                            currentVideoSource.Pause(true);
                        else
                            currentVideoSource.Play(true);
                    }
                    //updatePresence();
                    showControls();
                    return true;

                case GlobalAction.PrevVideo:
                    if (currentVideoSource != null)
                    {
                        if (playlists.Count > 0)
                        {
                            if (playlistItemIndex != 0)
                                playlistItemIndex--;

                            Task.Run(async () =>
                            {
                                Schedule(async () =>
                                {
                                    SetVideoSource(playlists[playlistItemIndex].Snippet.ResourceId.VideoId);
                                });
                            });
                        }
                    }
                    return true;

                case GlobalAction.NextVideo:
                    if (currentVideoSource != null)
                    {
                        if (playlists.Count > 0)
                        {
                            if (playlistItemIndex != playlists.Count - 1)
                                playlistItemIndex++;

                            Task.Run(async () =>
                            {
                                Schedule(async () =>
                                {
                                    SetVideoSource(playlists[playlistItemIndex].Snippet.ResourceId.VideoId);
                                });
                            });
                        }
                    }
                    return true;

                case GlobalAction.ToggleAdjustPitchOnSpeedChange:
                    adjustPitch.Value = !adjustPitch.Value;
                    return true;

                case GlobalAction.ToggleSmoothPlaybackSpeed:
                    smoothPlaybackSpeed.Value = !smoothPlaybackSpeed.Value;
                    return true;

                case GlobalAction.ToggleFPSDisplay:
                    fpsDisplay.Value = !fpsDisplay.Value;
                    return true;

                case GlobalAction.CycleCaptionLanguage:
                    CycleCaptionLanguage();
                    return true;

                case GlobalAction.CycleAspectRatio:
                    CycleAspectRatio();
                    return true;

                case GlobalAction.CycleProfileShape:
                    CycleProfileShape();
                    return true;

                case GlobalAction.CycleScalingMode:
                    CycleScalingMode();
                    return true;

                case GlobalAction.ToggleReverbEffect:
                    reverbEnabled.Value = !reverbEnabled.Value;
                    return true;

                case GlobalAction.ToggleRotateEffect:
                    rotateEnabled.Value = !rotateEnabled.Value;
                    return true;

                case GlobalAction.ToggleEchoEffect:
                    echoEnabled.Value = !echoEnabled.Value;
                    return true;

                case GlobalAction.ToggleDistortionEffect:
                    distortionEnabled.Value = !distortionEnabled.Value;
                    return true;
            }

            return false;
        }

        protected void CycleProfileShape()
        {
            switch (profileImageShape.Value)
            {
                case ProfileImageShape.Circle:
                    profileImageShape.Value = ProfileImageShape.Square;
                    break;

                case ProfileImageShape.Square:
                    profileImageShape.Value = ProfileImageShape.Circle;
                    break;
            }
        }

        [Resolved]
        private OnScreenDisplay osd { get; set; } = null!;

        private int playlistItemIndex = 0;

        protected void CycleCaptionLanguage()
        {
            if (captionEnabled.Disabled)
                return;

            captionEnabled.Value = !captionEnabled.Value;
        }

        private IList<PlaylistItem> playlists = new List<PlaylistItem>();
        private List<PlaylistItemView> playlistItemViews = new List<PlaylistItemView>();

        public void ClearPlaylistItems()
        {
            playlists.Clear();
            playlistItemViews.Clear();

            foreach (var item in playlistItemsView.Children)
            {
                Schedule(() => item.Expire());
            }

            playlistName.Text = "please choose a playlist!";
            playlistAuthor.Text = "[no metadata available]";

            if (playlists.Count == 0)
            {
                Schedule(() => prevVideoButton.Enabled.Value = false);
                Schedule(() => nextVideoButton.Enabled.Value = false);
            }
        }

        private Google.Apis.YouTube.v3.Data.Video videoData;

        public async Task SetPlaylistItems(IList<PlaylistItem> playlists)
        {
            this.playlists = playlists;

            playlistItemViews.Clear();

            foreach (var item in playlistItemsView.Children)
            {
                Schedule(() => item.Expire());
            }

            foreach (var item in playlists)
            {
                Google.Apis.YouTube.v3.Data.Video videoData = api.GetVideo(item.Snippet.ResourceId.VideoId);

                PlaylistItemView playlistItemView = new PlaylistItemView(playlists.IndexOf(item))
                {
                    RelativeSizeAxes = Axes.X,
                    Enabled = { Value = true },
                    ClickAction = async v =>
                    {
                        Schedule(async () =>
                        {
                            playlistItemIndex = playlists.IndexOf(item);
                            SetVideoSourceNew(item.Snippet.ResourceId.VideoId);
                        });
                    },
                };

                playlistItemViews.Add(playlistItemView);

                Schedule(() =>
                {
                    playlistItemView.Data = videoData;
                    playlistItemsView.Add(playlistItemView);
                    playlistItemView.UpdateData();
                });
            }

            SetVideoSourceNew(playlists[0].Snippet.ResourceId.VideoId);
        }

        public void SetPlaylistInfo(Playlist playlist)
        {
            Schedule(() =>
            {
                playlistName.Text = playlist.Snippet.Title;
                playlistAuthor.Text = string.Empty;
                playlistAuthor.AddLink(playlist.Snippet.ChannelTitle, $"https://www.youtube.com/channel/{playlist.Snippet.ChannelId}");
            });
        }

        private void refreshSFX()
        {
            if (appGlobalConfig.Get<SFXType>(AXPlayerSetting.OverlaySFXType) == SFXType.Legacy)
            {
                overlayShowSample = sampleStoreGlobal.Get(@"overlay-pop-in");
                overlayHideSample = sampleStoreGlobal.Get(@"overlay-pop-out");
            }
            else
            {
                overlayShowSample = sampleStoreGlobal.Get(@"New_Fix/overlay-pop-in");
                overlayHideSample = sampleStoreGlobal.Get(@"New_Fix/overlay-pop-out");
            }
        }

        [Resolved]
        private ISampleStore sampleStoreGlobal { get; set; }

        [Resolved]
        private PopupDialogOverlay popupDialogOverlay { get; set; }

        protected void CycleScalingMode()
        {
            switch (scalingMode.Value)
            {
                case ScalingMode.Off:
                    scalingMode.Value = ScalingMode.Everything;
                    break;

                case ScalingMode.Everything:
                    scalingMode.Value = ScalingMode.Video;
                    break;

                case ScalingMode.Video:
                    scalingMode.Value = ScalingMode.Off;
                    break;
            }
        }

        protected void CycleAspectRatio()
        {
            switch (aspectRatioMethod.Value)
            {
                case AspectRatioMethod.Letterbox:
                    aspectRatioMethod.Value = AspectRatioMethod.Fill;
                    break;

                case AspectRatioMethod.Fill:
                    aspectRatioMethod.Value = AspectRatioMethod.Letterbox;
                    break;
            }
        }

        private Bindable<bool> videoPlaying;

        protected override void Update()
        {
            base.Update();

            updatePlaybackHold();

            if (game.UseSystemCursor.Value == true)
            {
                game.SetCursorVisibility(CursorVisible);
            }

            if (currentVideoSource != null)
            {
                playPause.Icon = (currentVideoSource.IsPlaying() ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play);
                playPause.TooltipText = (currentVideoSource.IsPlaying() ? AXPlayerStrings.Pause : AXPlayerStrings.Play);
                videoProgress.MaxValue = currentVideoSource.VideoProgress.MaxValue;

                videoPlaying.Value = currentVideoSource.IsPlaying();

                TimeSpan duration = TimeSpan.FromSeconds(currentVideoSource.VideoProgress.Value);
                if (duration.Hours > 0)
                {
                    currentTime.Text = $"{duration.Hours.ToString("00")}:{duration.Minutes.ToString("00")}:{duration.Seconds.ToString("00")}";
                }
                else
                {
                    currentTime.Text = $"{duration.Minutes.ToString("0")}:{duration.Seconds.ToString("00")}";
                }

                if (seekbar.IsDragged == false)
                    videoProgress.Value = currentVideoSource.VideoProgress.Value;
            }
        }

        private IconButton playPause;

        private bool commentsDisabled = false;

        /*
        public void GetLocalizedVideoDescriptionRemake(Google.Apis.YouTube.v3.Data.Video videoData)
        {
            string[] splitArg = new string[] { " " };

            string str = api.GetLocalizedVideoDescription(videoData);
            string pattern = @"https?://[^\s/$.?#].[^\s]*"; // Basic URL pattern

            videoDescription.Text = "";

            MatchCollection matches = Regex.Matches(str, pattern);
            foreach (Match match in matches)
            {
                Logger.Log($"Found URL: {match.Value}");
                // To get the end part of a specific match:
                string url = match.Value;
                string lastSegment = url.Split('/').Last();
                if (url.Contains("https://"))
                {
                    videoDescription.AddText(str[..str.IndexOf(url)]);
                    videoDescription.AddLink(str[str.IndexOf("https://")..(url.Length + str.IndexOf("https://"))], str[str.IndexOf("https://")..(url.Length + str.IndexOf("https://"))]);
                    videoDescription.AddText(str[(url.Length + str.IndexOf("https://"))..]);
                }
                else
                {
                    videoDescription.AddText(str[..str.IndexOf("http://")]);
                    videoDescription.AddLink(str[str.IndexOf("http://")..(url.Length + str.IndexOf("https://"))], str[str.IndexOf("http://")..(url.Length + str.IndexOf("https://"))]);
                    videoDescription.AddText(str[(url.Length + str.IndexOf("https://"))..]);
                }
            }
        }
        */

        private partial class PlaybackSpeedSliderBar : Graphics.UserInterface.Legacy.RoundedSliderBar<double>
        {
            public override LocalisableString TooltipText => AXPlayerStrings.PlaybackSpeed(Current.Value);
        }

        private void updateRatingButtons(string videoId, bool ratingButtonsEnabled)
        {
            if (!googleOAuth2.SignedIn.Value)
                return;

            Task.Run(async () =>
            {
                VideosResource.RateRequest.RatingEnum things = await api.GetVideoRating(videoId);

                switch (things)
                {
                    case VideosResource.RateRequest.RatingEnum.None:
                    {
                        Schedule(() =>
                        {
                            dislikeButtonBackgroundSelected.Hide();
                            likeButtonBackgroundSelected.Hide();
                            likeButtonForeground.Colour = dislikeButtonForeground.Colour = overlayColourProvider1.Content2;

                            if (ratingButtonsEnabled)
                            {
                                likeButton.ClickAction = async _ =>
                                {
                                    await api.RateVideo(videoId, VideosResource.RateRequest.RatingEnum.Like);
                                    Schedule(() =>
                                    {
                                        dislikeButtonBackgroundSelected.Hide();
                                        likeButtonBackgroundSelected.Show();
                                        likeButtonForeground.Colour = overlayColourProvider1.Background4;
                                        dislikeButtonForeground.Colour = overlayColourProvider1.Content2;
                                    });
                                };

                                dislikeButton.ClickAction = async _ =>
                                {
                                    await api.RateVideo(videoId, VideosResource.RateRequest.RatingEnum.Dislike);
                                    Schedule(() =>
                                    {
                                        dislikeButtonBackgroundSelected.Show();
                                        likeButtonBackgroundSelected.Hide();
                                        likeButtonForeground.Colour = overlayColourProvider1.Content2;
                                        dislikeButtonForeground.Colour = overlayColourProvider1.Background4;
                                    });
                                };
                            }
                            else
                            {
                                likeButton.ClickAction = async _ =>
                                {

                                };

                                dislikeButton.ClickAction = async _ =>
                                {

                                };
                            }
                        });
                        break;
                    }
                    case VideosResource.RateRequest.RatingEnum.Like:
                    {
                        Schedule(() =>
                        {
                            dislikeButtonBackgroundSelected.Hide();
                            likeButtonBackgroundSelected.Show();
                            likeButtonForeground.Colour = overlayColourProvider1.Background4;
                            dislikeButtonForeground.Colour = overlayColourProvider1.Content2;

                            if (ratingButtonsEnabled)
                            {
                                likeButton.ClickAction = async _ =>
                                {
                                    await api.RateVideo(videoId, VideosResource.RateRequest.RatingEnum.None);
                                    Schedule(() =>
                                    {
                                        dislikeButtonBackgroundSelected.Hide();
                                        likeButtonBackgroundSelected.Hide();
                                        likeButtonForeground.Colour = dislikeButtonForeground.Colour = overlayColourProvider1.Content2;
                                    });
                                };

                                dislikeButton.ClickAction = async _ =>
                                {
                                    await api.RateVideo(videoId, VideosResource.RateRequest.RatingEnum.Dislike);
                                    Schedule(() =>
                                    {
                                        dislikeButtonBackgroundSelected.Show();
                                        likeButtonBackgroundSelected.Hide();
                                        likeButtonForeground.Colour = overlayColourProvider1.Content2;
                                        dislikeButtonForeground.Colour = overlayColourProvider1.Background4;
                                    });
                                };
                            }
                            else
                            {
                                likeButton.ClickAction = async _ =>
                                {

                                };

                                dislikeButton.ClickAction = async _ =>
                                {

                                };
                            }
                        });
                        break;
                    }
                    case VideosResource.RateRequest.RatingEnum.Dislike:
                    {
                        Schedule(() =>
                        {
                            dislikeButtonBackgroundSelected.Show();
                            likeButtonBackgroundSelected.Hide();
                            likeButtonForeground.Colour = overlayColourProvider1.Content2;
                            dislikeButtonForeground.Colour = overlayColourProvider1.Background4;

                            if (ratingButtonsEnabled)
                            {
                                likeButton.ClickAction = async _ =>
                                {
                                    await api.RateVideo(videoId, VideosResource.RateRequest.RatingEnum.Like);
                                    Schedule(() =>
                                    {
                                        dislikeButtonBackgroundSelected.Hide();
                                        likeButtonBackgroundSelected.Show();
                                        likeButtonForeground.Colour = overlayColourProvider1.Background4;
                                        dislikeButtonForeground.Colour = overlayColourProvider1.Content2;
                                    });
                                };

                                dislikeButton.ClickAction = async _ =>
                                {
                                    await api.RateVideo(videoId, VideosResource.RateRequest.RatingEnum.None);
                                    Schedule(() =>
                                    {
                                        dislikeButtonBackgroundSelected.Hide();
                                        likeButtonBackgroundSelected.Hide();
                                        likeButtonForeground.Colour = dislikeButtonForeground.Colour = overlayColourProvider1.Content2;
                                    });
                                };
                            }
                            else
                            {
                                likeButton.ClickAction = async _ =>
                                {

                                };

                                dislikeButton.ClickAction = async _ =>
                                {

                                };
                            }
                        });
                        break;
                    }
                }
            });
        }

        [Resolved]
        private OverlayColourProvider overlayColourProvider1 { get; set; }

        private Channel? channelData;

        private void updateVideoMetadata(string videoId)
        {
            Task.Run(() =>
            {
                // metadata area
                videoData = api.GetVideo(videoId);
                channelData = api.GetChannel(videoData.Snippet.ChannelId);

                videoMetadataDisplay.UpdateVideo(videoData);
                videoMetadataDisplayDetails.UpdateVideo(videoData);

                updateRatingButtons(videoId, videoData.Statistics.LikeCount != null);

                Schedule(() => commentOpenButton.Enabled.Value = videoData.Statistics.CommentCount != null);

                if (googleOAuth2.SignedIn.Value)
                    Schedule(() => reportOpenButton.Enabled.Value = true);

                commentsDisabled = videoData.Statistics.CommentCount == null;

                if (videoData.Statistics.CommentCount != null)
                    Schedule(() => commentOpenButtonDetails.Show());
                else
                    Schedule(() => commentOpenButtonDetails.Hide());

                updateWindowTitle();

                DateTimeOffset? dateTime = videoData.Snippet.PublishedAtDateTimeOffset;
                DateTime now = DateTime.Now;
                if (!string.IsNullOrEmpty(api.GetLocalizedVideoDescription(videoData)))
                {
                    //Schedule(() => videoDescription.Text = api.GetLocalizedVideoDescription(videoData));
                    Schedule(() => GetLocalizedVideoDescriptionRemake(videoData));
                }
                else
                {
                    Schedule(() => videoDescription.AddText(AXPlayerStrings.NoDescription, text =>
                    {
                        text.Font = PrismPlayerApp.DefaultFont.With(weight: "SemiBold");
                        text.Colour = overlayColourProvider1.Background1;
                    }));
                }
                sessionStatics.GetBindable<string>(Static.CurrentThumbnailUrl).Value = videoData.Snippet.Thumbnails.High.Url;
                commentCount.Text = videoData.Statistics.CommentCount != null ? Convert.ToInt32(videoData.Statistics.CommentCount).ToStandardFormattedString(0) : AXPlayerStrings.DisabledByUploader;
                try
                {
                    dislikeCount.Text = ReturnYouTubeDislike.GetDislikes(videoId).Dislikes > 0 ? ReturnYouTubeDislike.GetDislikes(videoId).Dislikes.ToStandardFormattedString(0) : ReturnYouTubeDislike.GetDislikes(videoId).RawDislikes.ToStandardFormattedString(0);
                    dislikeButton.TooltipText = AXPlayerStrings.DislikeCountTooltip(ReturnYouTubeDislike.GetDislikes(videoId).Dislikes.ToStandardFormattedString(0), ReturnYouTubeDislike.GetDislikes(videoId).RawDislikes.ToStandardFormattedString(0));
                }
                catch
                {
                    dislikeCount.Text = "0";
                }

                likeCount.Text = videoData.Statistics.LikeCount != null ? Convert.ToInt32(videoData.Statistics.LikeCount).ToStandardFormattedString(0) : ReturnYouTubeDislike.GetDislikes(videoId).RawLikes.ToStandardFormattedString(0);
                commentsContainerTitle.Text = AXPlayerStrings.Comments(videoData.Statistics.CommentCount != null ? Convert.ToInt32(videoData.Statistics.CommentCount).ToStandardFormattedString(0) : AXPlayerStrings.Disabled);
                //videoInfoDetails.Text = AXPlayerStrings.VideoMetadataDescWithoutChannelName(Convert.ToInt32(videoData.Statistics.ViewCount).ToStandardFormattedString(0), uploadDate.ToString());

                // The raw timestamp of a watch page is written with a numeric offset
                // ("2026-09-27T05:27:05-07:00"), which a DateTime cannot hold and which the format
                // "yyyy-MM-dd\THH:mm:ss\Z" never matched ("\Z" is a literal 'Z', not the offset), so
                // the timestamp the parser already resolved is used instead.
                DateTimeOffset uploadDate = videoData.Snippet.PublishedAtDateTimeOffset ?? default;

                // The offset is lost by a DateTime, so the local time is rendered instead.
                string uploadDateText = uploadDate == default ? string.Empty : uploadDate.LocalDateTime.ToString(CultureInfo.CurrentCulture);

                //likeCount.Text = videoData.Statistics.LikeCount != null ? Convert.ToDouble(videoData.Statistics.LikeCount).ToMetric(decimals: 2) : Convert.ToDouble(ReturnYouTubeDislike.GetDislikes(videoId).RawLikes).ToMetric(decimals: 2);
                //commentsContainerTitle.Text = NekoPlayerStrings.Comments(videoData.Statistics.CommentCount != null ? Convert.ToInt32(videoData.Statistics.CommentCount).ToStandardFormattedString(0) : NekoPlayerStrings.Disabled);
                videoInfoDetails.Text = AXPlayerStrings.VideoMetadataDescWithoutChannelName(videoData.Statistics.ViewCount.toFormattedCount(), uploadDateText);

                Schedule(() =>
                {
                    updatePresence();

                    videoMetadataDisplayDetails.SubscribeClickAction = () =>
                    {
                        Task.Run(async () =>
                        {
                            bool result = await api.IsChannelSubscribed(videoData.Snippet.ChannelId);
                            string subscriptionId = await api.GetSubscriptionId(videoData.Snippet.ChannelId);

                            Logger.Log("SubscribeClickAction clicked");

                            if (result)
                            {
                                Schedule(() => youtubeChannelMetadataDisplay.UpdateUser(api.GetChannel(videoData.Snippet.ChannelId)));

                                declineButton.ClickAction = async _ =>
                                {
                                    hideOverlayContainer(unsubscribeDialog);
                                };
                                acceptButton.ClickAction = async _ =>
                                {
                                    hideOverlayContainer(unsubscribeDialog);
                                    await api.UnsubscribeChannel(subscriptionId);

                                    Logger.Log("UnsubscribeChannel()");

                                    Toast toast = new Toast(AXPlayerStrings.General, AXPlayerStrings.SubscriptionRemoved);

                                    Schedule(() => onScreenDisplay.Display(toast));
                                    Schedule(() => videoMetadataDisplayDetails.UpdateChannelSubscribeState(videoData.Snippet.ChannelId));
                                };

                                Schedule(() =>
                                {
                                    hideOverlays();
                                    showOverlayContainer(unsubscribeDialog);
                                });
                            }
                            else
                            {
                                await api.SubscribeChannel(videoData.Snippet.ChannelId);

                                Logger.Log("SubscribeChannel()");

                                Toast toast = new Toast(AXPlayerStrings.General, AXPlayerStrings.SubscriptionAdded);

                                Schedule(() => onScreenDisplay.Display(toast));
                                Schedule(() => videoMetadataDisplayDetails.UpdateChannelSubscribeState(videoData.Snippet.ChannelId));
                            }
                        });
                    };

                    reportButton.Action = () =>
                    {
                        if (!googleOAuth2.SignedIn.Value)
                            return;

                        Toast toast = new Toast(AXPlayerStrings.Report, AXPlayerStrings.ReportSuccess);
                        api.ReportAbuse(videoId, reportReason.Current.Value.Id, (reportReason.Current.Value.ContainsSecondaryReasons ? reportSubReason.Current.Value.Id : null), (!string.IsNullOrEmpty(reportComment.Current.Value) ? reportComment.Current.Value : null));
                        Schedule(() => onScreenDisplay.Display(toast));
                        reportComment.Current.Value = string.Empty;
                        reportReason.Current.Value = reportReason.Items.ToArray()[0];
                        reportSubReason.Current.Value = reportSubReason.Items.ToArray()[0];
                        hideOverlayContainer(reportAbuseOverlay);
                    };

                    commentSendButton.ClickAction = _ =>
                    {
                        if (!googleOAuth2.SignedIn.Value)
                            return;

                        Toast toast = new Toast(AXPlayerStrings.General, AXPlayerStrings.CommentAdded);
                        api.SendComment(videoId, commentTextBox.Text);

                        Scheduler.AddDelayed(() =>
                        {
                            updateComments(videoId).FireAndForget();
                        }, 2000);

                        Schedule(() => onScreenDisplay.Display(toast));

                        commentTextBox.Text = string.Empty;
                    };
                });

                updateComments(videoId).FireAndForget();

                usernameDisplayMode.BindValueChanged(locale =>
                {
                    Schedule(() =>
                    {
                        if (api.TryToGetMineChannel() != null)
                            commentTextBox.PlaceholderText = AXPlayerStrings.CommentWith;
                    });
                }, true);

                localeBindable.BindValueChanged(locale =>
                {
                    Task.Run(async () =>
                    {
                        //Schedule(() => videoDescription.Text = api.GetLocalizedVideoDescription(videoData));
                        Schedule(() => GetLocalizedVideoDescriptionRemake(videoData));
                        videoInfoDetails.Text = AXPlayerStrings.VideoMetadataDescWithoutChannelName(Convert.ToInt32(videoData.Statistics.ViewCount).ToStandardFormattedString(0), uploadDate.ToString());
                    });
                });

                TimeSpan duration = XmlConvert.ToTimeSpan(videoData.ContentDetails.Duration);
                if (duration.Hours > 0)
                {
                    totalTime.Text = $"{duration.Hours.ToString("0")}:{duration.Minutes.ToString("00")}:{duration.Seconds.ToString("00")}";
                }
                else
                {
                    totalTime.Text = $"{duration.Minutes.ToString("0")}:{duration.Seconds.ToString("00")}";
                }
            });
        }

        private string currentCommentsNextPageToken;

        private RoundedIconButton viewMoreComments;
        private Container viewMoreCommentsContainer;

        private Container commentsEmpty;

        private async Task updateComments(string videoId, string pageToken = "")
        {
            if (commentsDisabled)
            {
                Schedule(() =>
                {
                    //quickCommentOpenButton.TooltipText = AXPlayerStrings.Comments(AXPlayerStrings.DisabledByUploader);
                    commentCount.Text = AXPlayerStrings.DisabledByUploader;
                    commentsContainerTitle.Text = AXPlayerStrings.Comments(AXPlayerStrings.DisabledByUploader);
                    commentsEmpty.Show();
                });
                return;
            }

            OrderEnum orderEnum = OrderEnum.Relevance;
            CommentThreadListResponse commentThreadListResponse;

            try
            {
                commentThreadListResponse = await api.GetCommentThreadAsync(videoId, pageToken, orderEnum);
            }
            catch (Exception e)
            {
                Logger.Error(e, e.GetDescription());
                Schedule(() => commentsEmpty.Show());
                return;
            }

            Schedule(() =>
            {
                if (string.IsNullOrEmpty(pageToken))
                {
                    foreach (var item in commentContainer.Children)
                        item.Expire();
                }

                //quickCommentOpenButton.TooltipText = AXPlayerStrings.Comments(videoData.Statistics.CommentCount != null ? Convert.ToInt32(videoData.Statistics.CommentCount).ToStandardFormattedString(0) : AXPlayerStrings.DisabledByUploader);
                commentCount.Text = videoData.Statistics.CommentCount != null ? Convert.ToDouble(videoData.Statistics.CommentCount).ToMetric(decimals: 2) : AXPlayerStrings.DisabledByUploader;
                commentsContainerTitle.Text = AXPlayerStrings.Comments(videoData.Statistics.CommentCount != null ? Convert.ToInt32(videoData.Statistics.CommentCount).ToStandardFormattedString(0) : AXPlayerStrings.DisabledByUploader);
                currentCommentsNextPageToken = commentThreadListResponse.NextPageToken;

                if (!string.IsNullOrEmpty(commentThreadListResponse.NextPageToken))
                {
                    viewMoreComments = new RoundedIconButton(MaterialSymbols.Filled.ArrowDown)
                    {
                        Width = 250,
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = AXPlayerStrings.ViewMoreComments,
                        Action = () =>
                        {
                            viewMoreCommentsContainer.Expire();
                            updateComments(videoId, currentCommentsNextPageToken).FireAndForget();
                        }
                    };

                    viewMoreCommentsContainer = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new Drawable[]
                        {
                            viewMoreComments,
                        }
                    };
                }

                if (string.IsNullOrEmpty(pageToken))
                {
                    commentContainer.Add(new CircularContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Masking = true,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = overlayColourProvider1.Background4,
                                Alpha = 0.7f,
                            },
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Padding = new MarginPadding(8),
                                Child = new ProjectYomiTextFlowContainer(font => font.Font = PrismPlayerApp.DefaultFont.With(size: 16))
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    TextAnchor = Anchor.Centre,
                                    Text = AXPlayerStrings.RepliesLimited,
                                    Colour = overlayColourProvider1.Content2,
                                }
                            }
                        }
                    });
                }

                foreach (CommentThread item in commentThreadListResponse.Items)
                {
                    commentContainer.Add(new CommentDisplay(item)
                    {
                        RelativeSizeAxes = Axes.X,
                        TimestampClicked = second =>
                        {
                            Logger.Log(second.ToString());
                            hideOverlays();
                            seekTo(second * 1000);
                        }
                    });

                    if (item.Replies?.Comments == null)
                        continue;

                    foreach (Comment item2 in item.Replies.Comments)
                    {
                        commentContainer.Add(new CommentDisplay(item, item2)
                        {
                            RelativeSizeAxes = Axes.X,
                            TimestampClicked = second =>
                            {
                                Logger.Log(second.ToString());
                                hideOverlays();
                                seekTo(second * 1000);
                            }
                        });
                    }
                }

                if (!string.IsNullOrEmpty(commentThreadListResponse.NextPageToken))
                    commentContainer.Add(viewMoreCommentsContainer);

                if (commentThreadListResponse.Items.Count > 0)
                    commentsEmpty.Hide();
                else
                    commentsEmpty.Show();
            });
        }

        private Bindable<UsernameDisplayMode> usernameDisplayMode;

        /// <summary>
        /// Creates the player of the currently loaded video and makes it the current source. The live chat replay and the
        /// SponsorBlock segments are usually already being fetched, so the player can start with them instead of waiting
        /// for another request.
        /// </summary>
        private void createVideoPlayer(string videoFile, ClosedCaptionTrack captionTrack, string srv3Contents, double pausedTime)
        {
            cancelPlaybackHold();
            var player = new YouTubeVideoPlayer(videoFile, getCachedAudioFile(videoId), captionTrack, srv3Contents, videoData, pausedTime,
                preloadedLiveChatReplay: getOrStartLiveChatReplayPreload(videoId))
            {
                RelativeSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
            };

            currentVideoSource = player;
            configurePlaybackHold(player);
        }

        private void addVideoToScreen()
        {
            videoContainer.Add(currentVideoSource);

            string audioFile = getCachedAudioFile(videoId);

            AudioNormalization audioNormalization = new AudioNormalization(audioFile);

            if (audioNormalization.IntegratedLoudness == null)
            {
                Logger.Log($"Failed to calculate audio normalization values for {api.GetChannel(videoData.Snippet.ChannelId).Snippet.Title} - {videoData.Snippet.Title}", LoggingTarget.Runtime, LogLevel.Error);
            }

            app.CurrentTrackNormalizeVolume.Value = audioNormalization?.IntegratedLoudnessInVolumeOffset ?? AudioNormalizationManager.FALLBACK_VOLUME;

            currentVideoSource.OnVideoCompleted = () => { };

            spinner.Hide();
            videoLoadingProgress.Text = "";

            videoProgress.BindValueChanged(seek =>
            {
                if (currentVideoSource != null && currentVideoSource.IsPlaying() == false)
                    seekTo(seek.NewValue * 1000);
            });

            // The playback speed is applied from the single binding registered during load,
            // so re-registering it for every video would leave stale handlers behind.
            setPlaybackSpeed(playbackSpeed.Value);
            updatePlaybackSpeedDisplay();

            currentVideoSource.OnSeekAction = () =>
            {
                updatePresence();
            };

            currentVideoSource.PlaybackSpeed.BindValueChanged(speed =>
            {
                updatePlaybackSpeedDisplay();
            });

            if (timestampInURL(videoUrl))
                Schedule(() => seekTo(parseTimestampFromURL(videoUrl)));

            if (playlists.Count > 0)
            {
                currentVideoSource.OnVideoCompleted = async () =>
                {
                    if (playlistItemIndex != playlists.Count - 1)
                        playlistItemIndex++;

                    SetVideoSourceNew(playlists[playlistItemIndex].Snippet.ResourceId.VideoId);
                };
            }
            updatePresence();
        }

        private void seekTo(double pos)
        {
            currentVideoSource?.SeekTo(pos);
        }

        private void setPlaybackSpeed(double speed)
        {
            currentVideoSource?.SetPlaybackSpeed(speed);
        }

        private void playVideo()
        {
            currentVideoSource.Play();
        }

        private string videoUrl = string.Empty;
        private string videoId = string.Empty;

        private string srv3Contents = string.Empty;

        private double pausedTime = 0;

        [Resolved]
        private AXPlayerConfigManager appGlobalConfig { get; set; }

        private CancellationTokenSource videoLoadProcess;

        [Resolved]
        private NewToastOverlay newToastOverlay { get; set; }

        private bool isVideoLoading;

        public async Task SetVideoSource(string videoId, bool clearCache = false, LoadType loadType = LoadType.Full)
        {
            this.videoId = videoId;
            pausedTime = clearCache ? currentVideoSource.VideoProgress.Value : 0;
            Schedule(() => currentVideoSource?.Expire());
            if (loadVideoContainer.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(loadVideoContainer));
            }
            if (searchContainer.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(searchContainer));
            }
            if (loadPlaylistContainer.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(loadPlaylistContainer));
            }
            if (playlistOverlay.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(playlistOverlay));
            }

            if (playlists.Count > 0)
            {
                if (playlistItemIndex == playlists.Count - 1)
                {
                    Schedule(() => nextVideoButton.Enabled.Value = false);
                }
                else
                {
                    Schedule(() => nextVideoButton.Enabled.Value = true);
                }

                if (playlistItemIndex == 0)
                {
                    Schedule(() => prevVideoButton.Enabled.Value = false);
                }
                else
                {
                    Schedule(() => prevVideoButton.Enabled.Value = true);
                }
            }
            else
            {
                Schedule(() => prevVideoButton.Enabled.Value = false);
                Schedule(() => nextVideoButton.Enabled.Value = false);
            }

            if (playlistItemViews.Count > 0)
            {
                foreach (PlaylistItemView playlistItemView in playlistItemViews)
                {
                    playlistItemView.UpdateState(false);
                }

                playlistItemViews[playlistItemIndex].UpdateState(true);
            }

            videoIdBox.Text = string.Empty;

            foreach (var item in commentContainer.Children)
            {
                Schedule(() => item.Expire());
            }

            if (clearCache == true)
            {
                await Task.Delay(1000); // Wait for any ongoing operations to complete
                switch (loadType)
                {
                    case LoadType.Full:
                    {
                        foreach (var cacheItem in Directory.GetFiles(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}")))
                        {
                            File.Delete(cacheItem);
                        }
                        break;
                    }
                    case LoadType.VideoOnly:
                    {
                        File.Delete(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/video.mp4");
                        break;
                    }
                    case LoadType.AudioOnly:
                    {
                        File.Delete(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/audio.mp3");
                        break;
                    }
                }
            }

            if (videoId.Length != 0)
            {
                Google.Apis.YouTube.v3.Data.Video videoData = api.GetVideo(videoId);

                if (videoData.Status.PrivacyStatus == "private")
                {
                    Schedule(() =>
                    {
                        Toast toast = new Toast(AXPlayerStrings.General, AXPlayerStrings.CannotPlayPrivateVideos);

                        onScreenDisplay.Display(toast);
                    });
                    return;
                }

                /*
                IProgress<double> audioDownloadProgress = new Progress<double>((percent) => videoLoadingProgress.Text = $"Downloading audio cache: {(percent * 100):N0}%");
                IProgress<double> videoDownloadProgress = new Progress<double>((percent) => videoLoadingProgress.Text = $"Downloading video cache: {(percent * 100):N0}%");
                */

                spinnerShow = Scheduler.AddDelayed(spinner.Show, 0);

                Schedule(() => videoProgress.MaxValue = 1);
                videoUrl = $"https://youtube.com/watch?v={videoId}";

                spinnerShow = Scheduler.AddDelayed(() => updateVideoMetadata(videoId), 0);
                Schedule(() => idleBackground.Hide());
                Schedule(() => thumbnailContainer.Show());

                if (!File.Exists(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/audio.mp3") || !File.Exists(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/video.mp4"))
                {
                    Schedule(() => videoQuality.Disabled = audioLanguage.Disabled = alwaysUseOriginalAudio.Disabled = true);

                    if (loadType == LoadType.Full)
                        Directory.CreateDirectory(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}"));

                    var streamManifest = await app.YouTubeClient.Videos.Streams.GetManifestAsync(videoUrl);

                    IStreamInfo audioStreamInfo;

                    try
                    {
                        if (alwaysUseOriginalAudio.Value == true)
                        {
                            Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                            // Select best audio stream (highest bitrate)
                            audioStreamInfo = streamManifest
                                .GetAudioOnlyStreams()
                                .Where(s => s.AudioLanguage.Value.Code.Contains(videoData.Snippet.DefaultLanguage))
                                .TryGetWithHighestBitrate();
                        }
                        else
                        {
                            Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                            // Select best audio stream (highest bitrate)
                            audioStreamInfo = streamManifest
                                .GetAudioOnlyStreams()
                                .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                .TryGetWithHighestBitrate();
                        }
                    }
                    catch (Exception e)
                    {
                        try
                        {
                            // Select best audio stream (highest bitrate)
                            audioStreamInfo = streamManifest
                                .GetAudioOnlyStreams()
                                .Where(s => s.AudioLanguage.Value.Code.Contains(videoData.Snippet.DefaultLanguage))
                                .TryGetWithHighestBitrate();
                            Logger.Error(e, e.GetDescription());
                            Logger.Log($"Prefer default audio language: {videoData.Snippet.DefaultLanguage}");
                        }
                        catch
                        {
                            Logger.Log($"Prefer default audio language failed.\nFalling back to default audio language.");
                            // Select best audio stream (highest bitrate)
                            audioStreamInfo = streamManifest
                                .GetAudioOnlyStreams()
                                .TryGetWithHighestBitrate();
                        }
                    }

                    IVideoStreamInfo videoStreamInfo;

                    if (videoQuality.Value == Config.VideoQuality.PreferHighQuality)
                    {
                        // Select best video stream (1080p60 in this example)
                        videoStreamInfo = streamManifest
                            .GetVideoOnlyStreams()
                            .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.Mp4)
                            .TryGetWithHighestVideoQuality();

                        Toast toast = new Toast(AXPlayerStrings.VideoQuality, videoStreamInfo.VideoQuality.Label);

                        onScreenDisplay.Display(toast);
                    }
                    else
                    {
                        // Select best video stream (1080p60 in this example)
                        videoStreamInfo = streamManifest
                            .GetVideoOnlyStreams()
                            .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.Mp4)
                            .Where(s => s.VideoQuality.Label.Contains(app.ParseVideoQuality()))
                            .TryGetWithHighestVideoQuality();

                        Toast toast = new Toast(AXPlayerStrings.VideoQuality, videoStreamInfo.VideoQuality.Label);

                        onScreenDisplay.Display(toast);
                    }

                    var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                    var trackInfo = trackManifest.TryGetByLanguage(api.ParseCaptionLanguage(captionLanguage.Value));

                    ClosedCaptionTrack captionTrack = null;

                    if (trackInfo != null)
                    {
                        if (captionLanguage.Value != ClosedCaptionLanguage.Disabled)
                        {
                            Schedule(() =>
                            {
                                /*
                                alert.Text = captionLanguage.Value != ClosedCaptionLanguage.Disabled ? (trackInfo.IsAutoGenerated ? AXPlayerStrings.SelectedCaptionAutoGen(captionLanguage.Value.GetLocalisableDescription()) : AXPlayerStrings.SelectedCaption(captionLanguage.Value.GetLocalisableDescription())) : AXPlayerStrings.SelectedCaption(captionLanguage.Value.GetLocalisableDescription());
                                alert.Show();
                                spinnerShow = Scheduler.AddDelayed(alert.Hide, 3000);
                                */

                                Toast toast = new TrackedSettingToast(new osu.Framework.Configuration.Tracking.SettingDescription(captionLanguage.Value, AXPlayerStrings.CaptionLanguage, (trackInfo.IsAutoGenerated ? AXPlayerStrings.CaptionAutoGen(captionLanguage.Value.GetLocalisableDescription()) : captionLanguage.Value.GetLocalisableDescription()), "Shift+C"), false);

                                onScreenDisplay.Display(toast);
                            });
                        }

                        captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);
                    }

                    switch (loadType)
                    {
                        case LoadType.Full:
                        {
                            await app.YouTubeClient.Videos.DownloadAsync([audioStreamInfo], new ConversionRequestBuilder(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"\audio.mp3").Build());
                            await app.YouTubeClient.Videos.DownloadAsync([videoStreamInfo], new ConversionRequestBuilder(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"\video.mp4").Build());
                            break;
                        }
                        case LoadType.AudioOnly:
                        {
                            await app.YouTubeClient.Videos.DownloadAsync([audioStreamInfo], new ConversionRequestBuilder(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"\audio.mp3").Build());
                            break;
                        }
                        case LoadType.VideoOnly:
                        {
                            await app.YouTubeClient.Videos.DownloadAsync([videoStreamInfo], new ConversionRequestBuilder(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"\video.mp4").Build());
                            break;
                        }
                    }

                    currentVideoSource = new YouTubeVideoPlayer(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/video.mp4", app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/audio.mp3", captionTrack, string.Empty, videoData, pausedTime)
                    {
                        RelativeSizeAxes = Axes.Both
                    };

                    spinnerShow = Scheduler.AddDelayed(spinner.Hide, 0);

                    spinnerShow = Scheduler.AddDelayed(addVideoToScreen, 0);

                    spinnerShow = Scheduler.AddDelayed(() => playVideo(), 0);
                    Schedule(() => thumbnailContainer.Hide());

                    Schedule(() => videoQuality.Disabled = audioLanguage.Disabled = alwaysUseOriginalAudio.Disabled = false);
                }
                else
                {
                    var streamManifest = await app.YouTubeClient.Videos.Streams.GetManifestAsync(videoUrl);

                    IVideoStreamInfo videoStreamInfo;

                    if (videoQuality.Value == Config.VideoQuality.PreferHighQuality)
                    {
                        // Select best video stream (1080p60 in this example)
                        videoStreamInfo = streamManifest
                            .GetVideoOnlyStreams()
                            .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.Mp4)
                            .TryGetWithHighestVideoQuality();

                        Toast toast = new Toast(AXPlayerStrings.VideoQuality, videoStreamInfo.VideoQuality.Label);

                        onScreenDisplay.Display(toast);
                    }
                    else
                    {
                        try
                        {
                            // Select best video stream (1080p60 in this example)
                            videoStreamInfo = streamManifest
                                .GetVideoOnlyStreams()
                                .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.Mp4)
                                .Where(s => s.VideoQuality.Label.Contains(app.ParseVideoQuality()))
                                .TryGetWithHighestVideoQuality();

                            Toast toast = new Toast(AXPlayerStrings.VideoQuality, videoStreamInfo.VideoQuality.Label);

                            onScreenDisplay.Display(toast);
                        }
                        catch
                        {
                            // Select best video stream (1080p60 in this example)
                            videoStreamInfo = streamManifest
                                .GetVideoOnlyStreams()
                                .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.Mp4)
                                .TryGetWithHighestVideoQuality();

                            Toast toast = new Toast(AXPlayerStrings.VideoQuality, videoStreamInfo.VideoQuality.Label);

                            onScreenDisplay.Display(toast);
                        }
                    }

                    var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                    var trackInfo = trackManifest.TryGetByLanguage(api.ParseCaptionLanguage(captionLanguage.Value));

                    ClosedCaptionTrack captionTrack = null;

                    if (trackInfo != null)
                    {
                        if (captionLanguage.Value != ClosedCaptionLanguage.Disabled)
                        {
                            Schedule(() =>
                            {
                                Toast toast = new TrackedSettingToast(new osu.Framework.Configuration.Tracking.SettingDescription(captionLanguage.Value, AXPlayerStrings.CaptionLanguage, (trackInfo.IsAutoGenerated ? AXPlayerStrings.CaptionAutoGen(captionLanguage.Value.GetLocalisableDescription()) : captionLanguage.Value.GetLocalisableDescription()), "Shift+C"), false);

                                onScreenDisplay.Display(toast);
                            });
                        }

                        captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);
                    }

                    currentVideoSource = new YouTubeVideoPlayer(app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/video.mp4", app.Host.CacheStorage.GetStorageForDirectory("videos").GetFullPath($"{videoId}") + @"/audio.mp3", captionTrack, string.Empty, videoData, pausedTime)
                    {
                        RelativeSizeAxes = Axes.Both
                    };

                    spinnerShow = Scheduler.AddDelayed(spinner.Hide, 0);

                    spinnerShow = Scheduler.AddDelayed(addVideoToScreen, 0);

                    spinnerShow = Scheduler.AddDelayed(() => playVideo(), 0);
                    Schedule(() => thumbnailContainer.Hide());
                }
            }
            else
            {
                Toast toast = new Toast(AXPlayerStrings.General, AXPlayerStrings.NoVideoIdError);

                onScreenDisplay.Display(toast);
            }
        }

        private const int live_chat_replay_preload_cache_size = 4;

        private readonly Dictionary<string, Task<IReadOnlyList<LiveChatReplayMessage>>> liveChatReplayPreloads = new();
        private readonly Queue<string> liveChatReplayPreloadOrder = new();
        private readonly object liveChatReplayPreloadLock = new();

        private string liveChatReplayVideoId;
        private CancellationTokenSource liveChatReplayCancellation;

        /// <summary>
        /// Starts (or reuses) a background load of the live chat replay for the given video, so that
        /// both the side overlay and the in-player overlay can use the data without loading it again.
        /// The replay is cached in the cache folder, so a later run does not have to fetch it again either.
        /// </summary>
        private Task<IReadOnlyList<LiveChatReplayMessage>> getOrStartLiveChatReplayPreload(string videoId)
        {
            if (string.IsNullOrEmpty(videoId))
                return Task.FromResult<IReadOnlyList<LiveChatReplayMessage>>(Array.Empty<LiveChatReplayMessage>());

            lock (liveChatReplayPreloadLock)
            {
                if (liveChatReplayPreloads.TryGetValue(videoId, out Task<IReadOnlyList<LiveChatReplayMessage>> existing))
                    return existing;

                // Reading the cache is file work, so it must not run on the update thread that calls this.
                Task<IReadOnlyList<LiveChatReplayMessage>> task = Task.Run(() => loadLiveChatReplayAsync(videoId));

                liveChatReplayPreloads[videoId] = task;
                liveChatReplayPreloadOrder.Enqueue(videoId);

                while (liveChatReplayPreloadOrder.Count > live_chat_replay_preload_cache_size)
                    liveChatReplayPreloads.Remove(liveChatReplayPreloadOrder.Dequeue());

                return task;
            }
        }

        /// <summary>
        /// Loads the live chat replay of a video from the cache folder, and fetches it from YouTube (storing it
        /// in the cache folder afterwards) when it has not been cached yet.
        /// </summary>
        private async Task<IReadOnlyList<LiveChatReplayMessage>> loadLiveChatReplayAsync(string videoId)
        {
            IReadOnlyList<LiveChatReplayMessage> cached = await LiveChatReplayCache.TryGetAsync(videoId).ConfigureAwait(false);

            if (cached != null)
            {
                Logger.Log($"Reusing the cached live chat replay of {videoId}.");
                return cached;
            }

            IReadOnlyList<LiveChatReplayMessage> messages = await api.GetLiveChatReplayAsync(videoId).ConfigureAwait(false);

            if (messages.Count > 0)
                Logger.Log($"Caching the live chat replay of {videoId}.");

            await LiveChatReplayCache.SaveAsync(videoId, messages).ConfigureAwait(false);

            return messages;
        }

        /// <summary>
        /// Drops any replay that was loaded for a previous video.
        /// </summary>
        private void resetLiveChatReplay()
        {
            liveChatReplayVideoId = null;

            liveChatReplayCancellation?.Cancel();
            liveChatReplayCancellation?.Dispose();
            liveChatReplayCancellation = null;
        }

        private void loadLiveChatReplay()
        {
            string currentVideoId = videoId;

            if (string.IsNullOrEmpty(currentVideoId))
                return;

            if (liveChatReplayVideoId == currentVideoId)
                return;

            liveChatReplayVideoId = currentVideoId;

            liveChatReplayCancellation?.Cancel();
            liveChatReplayCancellation?.Dispose();
            liveChatReplayCancellation = new CancellationTokenSource();

            CancellationToken cancellationToken = liveChatReplayCancellation.Token;

            Task<IReadOnlyList<LiveChatReplayMessage>> preloadTask = getOrStartLiveChatReplayPreload(currentVideoId);

            Task.Run(async () =>
            {
                try
                {
                    IReadOnlyList<LiveChatReplayMessage> messages = await preloadTask.WaitAsync(cancellationToken).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();

                    Schedule(() =>
                    {
                        if (cancellationToken.IsCancellationRequested || liveChatReplayVideoId != currentVideoId)
                            return;

                        if (messages.Count == 0)
                        {
                            return;
                        }
                    });
                }
                catch (OperationCanceledException)
                {
                    // A different video was loaded, or the player is shutting down.
                }
                catch (Exception exception)
                {
                    Logger.Error(exception, exception.GetDescription());
                }
            }, cancellationToken);
        }

        private int parseTimestampFromURL(string url)
        {
            Match match = Regex.Match(url, @"[?&]t=(\d+)s?");

            if (match.Success)
            {
                int calculated = int.Parse(match.Groups[1].Value) * 1000;

                return calculated;
            }

            return 0;
        }

        private bool timestampInURL(string url)
        {
            Match match = Regex.Match(url, @"[?&]t=(\d+)s?");

            if (match.Success)
            {
                return true;
            }

            return false;
        }

        //we need to download subtitles to preload subtitles
        private async void downloadSubtitles(bool forceRefresh = false)
        {
            if (string.IsNullOrEmpty(videoUrl))
                return;

            // Android and other mobile hosts have no yt-dlp. Captions are still fetched through
            // the YouTube API while loading the video, so only the srv3 dump is skipped here.
            if (!app.SupportsExternalMediaTools)
                return;

            // A previous run already downloaded every language. Re-running yt-dlp for the same video is
            // slow and needs the network, so the existing files are used as they are.
            if (!forceRefresh && MediaCache.HasCachedSubtitles(this.videoId))
                return;

            string subtitleDirectory = Path.Combine(MediaCache.GetStagingDirectory(this.videoId), "subtitles");

            try
            {
                if (Directory.Exists(subtitleDirectory))
                    Directory.Delete(subtitleDirectory, true);
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Failed to clear the subtitle staging folder [{subtitleDirectory}].");
            }

            Directory.CreateDirectory(subtitleDirectory);

            string forceOverwrites = forceRefresh ? " --force-overwrites" : string.Empty;

            if (RuntimeInfo.OS == RuntimeInfo.Platform.Windows)
            {
                string args = $"--sub-langs all --write-subs --write-auto-subs --skip-download{forceOverwrites} --sub-format srv3 {videoUrl} -o \"%(id)s.%(ext)s\" -P {subtitleDirectory}";

                ProcessStartInfo processStartInfo = new ProcessStartInfo(app.GetYtDlpPath(), args)
                {
                    CreateNoWindow = true
                };

                using (Process process = Process.Start(processStartInfo))
                {
                    await process.WaitForExitAsync();
                }
            }
            else if (RuntimeInfo.OS == RuntimeInfo.Platform.Linux)
            {
                string args = $"-c \"yt-dlp --sub-langs all --write-subs --write-auto-subs --skip-download{forceOverwrites} --sub-format srv3 {videoUrl} -o '%(id)s.%(ext)s' -P {subtitleDirectory}\"";

                ProcessStartInfo processStartInfo = new ProcessStartInfo("bash", args)
                {
                    CreateNoWindow = true
                };

                using (Process process = Process.Start(processStartInfo))
                {
                    await process.WaitForExitAsync();
                }
            }

            await MediaCache.StoreSubtitleDirectoryAsync(this.videoId, subtitleDirectory);
        }

        private Bindable<Config.AudioQuality> audioQuality;

        private string videoFile;

        /// <summary>
        /// The file name used for the cached audio of a video. Desktop hosts convert the audio to OGG,
        /// which BASS decodes reliably. Mobile hosts download the original MP4/AAC stream instead,
        /// since they cannot execute an external ffmpeg.
        /// </summary>
        private string getCachedAudioFileName() => app.SupportsExternalMediaTools ? "audio.ogg" : "audio.m4a";

        private string getCachedAudioFile(string id) => MediaCache.TryGetFile(MediaCacheKind.AudioStream, id, out string path) ? path : null;

        /// <summary>
        /// The cached video file of a video, or <c>null</c> when it has not been cached.
        /// </summary>
        private string getCachedVideoFile(string id) => MediaCache.TryGetFile(MediaCacheKind.VideoStream, id, out string path) ? path : null;

        /// <summary>
        /// Whether everything a load of the given type needs is already on disk, so a failed refresh does
        /// not have to take the video down.
        /// </summary>
        private bool hasCachedMedia(string id, LoadType loadType)
        {
            bool hasAudio = MediaCache.TryGetFile(MediaCacheKind.AudioStream, id, out _);
            bool hasVideo = MediaCache.TryGetFile(MediaCacheKind.VideoStream, id, out _);

            return loadType switch
            {
                LoadType.Full => hasAudio && hasVideo,
                LoadType.AudioOnly => hasAudio,
                LoadType.VideoOnly => hasVideo,
                _ => false,
            };
        }

        /// <summary>
        /// Picks an audio stream that is guaranteed to be decodable on the current platform.
        /// Mobile hosts rely on BASS's built-in MP4/AAC support, so opus/webm audio is replaced.
        /// </summary>
        private IAudioStreamInfo ensureAndroidCompatibleAudio(IEnumerable<IAudioStreamInfo> streams, IAudioStreamInfo selected)
        {
            if (app.SupportsExternalMediaTools || selected == null || selected.AudioCodec.Contains("mp4a"))
                return selected;

            List<IAudioStreamInfo> candidates = streams.Where(s => s.AudioCodec.Contains("mp4a")).ToList();

            if (candidates.Count == 0)
                return selected;

            return candidates.FirstOrDefault(s => s.IsAudioLanguageDefault == true) as IAudioStreamInfo
                   ?? (IAudioStreamInfo)candidates.TryGetWithHighestBitrate();
        }

        /// <summary>
        /// Picks a video stream that is guaranteed to be decodable on the current platform.
        /// Mobile hosts prefer H.264 in MP4, which is widely hardware accelerated.
        /// </summary>
        private IVideoStreamInfo ensureAndroidCompatibleVideo(IEnumerable<IVideoStreamInfo> streams, IVideoStreamInfo selected, string preferredQuality)
        {
            if (app.SupportsExternalMediaTools || selected == null || selected.VideoCodec.Contains("avc1"))
                return selected;

            List<IVideoStreamInfo> candidates = streams.Where(s => s.VideoCodec.Contains("avc1")).ToList();

            if (candidates.Count == 0)
                return selected;

            IVideoStreamInfo preferred = !string.IsNullOrEmpty(preferredQuality)
                ? candidates.FirstOrDefault(s => s.VideoQuality.Label.Contains(preferredQuality))
                : null;

            return preferred ?? (IVideoStreamInfo)candidates.TryGetWithHighestVideoQuality();
        }

        private async Task downloadAudioStreamAsync(IAudioStreamInfo stream, string id, IProgress<double> progress)
        {
            string file = Path.Combine(MediaCache.GetStagingDirectory(id), getCachedAudioFileName());

            // The cache writer serialises downloads of the same video and clears the temporary files an
            // interrupted download leaves behind (see CachedMediaFileWriter).
            await CachedMediaFileWriter.WriteAsync(file, target => downloadStreamAsync(stream, target, progress));

            string stored = await MediaCache.StoreAsync(MediaCacheKind.AudioStream, id, file).ConfigureAwait(false);
            await StreamCacheQualityStore.StoreAsync(MediaCacheKind.AudioStreamQuality, id, stored, StreamCacheQuality.FromAudio(stream)).ConfigureAwait(false);
        }

        private async Task<string> downloadVideoStreamAsync(IVideoStreamInfo stream, string id, IProgress<double> progress)
        {
            string file = Path.Combine(MediaCache.GetStagingDirectory(id), stream.VideoCodec.Contains("avc1") ? "video.mp4" : "video.webm");

            await CachedMediaFileWriter.WriteAsync(file, target => downloadStreamAsync(stream, target, progress));

            string stored = await MediaCache.StoreAsync(MediaCacheKind.VideoStream, id, file).ConfigureAwait(false);
            await StreamCacheQualityStore.StoreAsync(MediaCacheKind.VideoStreamQuality, id, stored, StreamCacheQuality.FromVideo(stream)).ConfigureAwait(false);

            return stored ?? file;
        }

        private async Task downloadStreamAsync(IStreamInfo stream, string file, IProgress<double> progress)
        {
            if (app.SupportsExternalMediaTools)
                await app.YouTubeClient.Videos.DownloadAsync([stream], new ConversionRequestBuilder(file).SetFFmpegPath(app.GetFFmpegPath()).Build(), progress);
            else
                await app.YouTubeClient.Videos.Streams.DownloadAsync(stream, file, progress);
        }

        private Task downloadAudioAsync(StreamManifest manifest, IAudioStreamInfo selected, string id, IProgress<double> progress)
            => downloadAudioStreamAsync(ensureAndroidCompatibleAudio(manifest.GetAudioOnlyStreams(), selected), id, progress);

        private Task<string> downloadVideoAsync(StreamManifest manifest, IVideoStreamInfo selected, string id, IProgress<double> progress)
            => downloadVideoStreamAsync(ensureAndroidCompatibleVideo(manifest.GetVideoOnlyStreams(), selected, settingsContainer.VideoQualitySettings.Current.Value), id, progress);

        private IAudioStreamInfo selectPlaylistCacheAudioStream(IEnumerable<IAudioStreamInfo> availableStreams, AudioQuality preferredAudioQuality, bool useOriginalAudio, string preferredAudioLanguage)
        {
            List<IAudioStreamInfo> streams = availableStreams.ToList();
            IEnumerable<IAudioStreamInfo> preferredLanguageStreams;
            if (useOriginalAudio)
            {
                preferredLanguageStreams = streams.Where(stream => stream.IsAudioLanguageDefault == true);
            }
            else
            {
                preferredLanguageStreams = streams.Where(stream => stream.AudioLanguage.HasValue && stream.AudioLanguage.Value.Code.Contains(preferredAudioLanguage));
            }

            List<IAudioStreamInfo> languageMatches = preferredLanguageStreams.ToList();
            if (languageMatches.Count == 0)
                languageMatches = streams.Where(stream => stream.IsAudioLanguageDefault == true).ToList();
            if (languageMatches.Count == 0)
                languageMatches = streams.ToList();

            string preferredCodec = preferredAudioQuality == AudioQuality.PreferMp4a
                ? "mp4a"
                : preferredAudioQuality == AudioQuality.PreferOpus ? "opus" : null;
            List<IAudioStreamInfo> codecMatches = preferredCodec == null
                ? languageMatches
                : languageMatches.Where(stream => stream.AudioCodec.Contains(preferredCodec)).ToList();
            if (codecMatches.Count == 0)
                codecMatches = languageMatches;

            if (preferredAudioQuality == AudioQuality.LowQuality)
                return codecMatches[0];

            return (IAudioStreamInfo)codecMatches.TryGetWithHighestBitrate();
        }

        public void SetVideoSourceNew(string videoId, bool clearCache = false, LoadType loadType = LoadType.Full, IAudioStreamInfo selectedAudioStream = null)
        {
            srv3Contents = string.Empty;
            videoIdBox.Text = string.Empty;

            if (resetPlaybackSpeedWhenLoadingAVideo.Value)
            {
                if (playbackSpeed.Value != 1)
                {
                    Schedule(() =>
                    {
                        playbackSpeed.Value = 1;
                        osd.Display(new SpeedChangeToast(playbackSpeed.Value));
                    });
                }
            }

            if (loadVideoContainer.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(loadVideoContainer));
            }
            if (searchContainer.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(searchContainer));
            }
            if (playlistOverlay.IsVisible == true)
            {
                Schedule(() => hideOverlayContainer(playlistOverlay));
            }

            if (isVideoLoading)
                return;

            videoLoadProcess?.Cancel();

            videoLoadProcess = new CancellationTokenSource();
            CancellationToken cancellationToken = videoLoadProcess.Token;
            Task.Run(() =>
            {
                isVideoLoading = true;
                Schedule(async () =>
                {
                    loadBtnOverlayShow.Enabled.Value = false;
                    if (string.IsNullOrEmpty(videoId))
                    {
                        Schedule(() =>
                        {
                            //notificationOverlay.Push(new PushNotificationContainer(MaterialSymbols.Filled.MinusCircle, Color4.Red, AXPlayerStrings.NoVideoIdError, AXPlayerStrings.General));
                            newToastOverlay.ShowToast(AXPlayerStrings.NoVideoIdError);
                        });
                        /*
                        ToastBase toast = new ToastWithIcon(NekoPlayerStrings.General, NekoPlayerStrings.NoVideoIdError, MaterialSymbols.Filled.MinusCircle);

                        onScreenDisplay.Display(toast);
                        */
                        return;
                    }

                    try
                    {
                        YoutubeExplode.Videos.VideoId.Parse(videoId);
                    }
                    catch (Exception e)
                    {
                        return;
                    }
                    this.videoId = YoutubeExplode.Videos.VideoId.Parse(videoId);
                    _ = getOrStartLiveChatReplayPreload(this.videoId);

                    /*
                    resetLiveChatReplay();

                    if (liveChatReplayOverlay != null && liveChatReplayOverlay.IsVisible)
                        loadLiveChatReplay();
                    */
                    //ClearPlaylistItems();
                    if (currentVideoSource != null)
                        currentVideoSource.OnUpdateAction = null;

                    pausedTime = (clearCache || loadType != LoadType.Full) && currentVideoSource != null ? currentVideoSource.VideoProgress.Value : 0;
                    Schedule(() => currentVideoSource?.Expire());
                    //commentsSort.UnbindEvents();

                    if (playlists.Count > 0)
                    {
                        if (playlistItemIndex == playlists.Count - 1)
                        {
                            Schedule(() => nextVideoButton.Enabled.Value = false);
                        }
                        else
                        {
                            Schedule(() => nextVideoButton.Enabled.Value = true);
                        }

                        if (playlistItemIndex == 0)
                        {
                            Schedule(() => prevVideoButton.Enabled.Value = false);
                        }
                        else
                        {
                            Schedule(() => prevVideoButton.Enabled.Value = true);
                        }
                    }
                    else
                    {
                        Schedule(() => prevVideoButton.Enabled.Value = false);
                        Schedule(() => nextVideoButton.Enabled.Value = false);
                    }

                    if (playlistItemIndex >= 0 && playlistItemIndex < playlistItemViews.Count)
                    {
                        foreach (PlaylistItemView playlistItemView in playlistItemViews)
                        {
                            playlistItemView.UpdateState(false);
                        }

                        playlistItemViews[playlistItemIndex].UpdateState(true);
                    }

                    foreach (var item in commentContainer.Children)
                    {
                        Schedule(() => item.Expire());
                    }

                    Schedule(() => videoProgress.Value = 0);

                    if (clearCache == true)
                    {
                        await Task.Delay(1000); // Wait for any ongoing operations to complete
                        switch (loadType)
                        {
                            case LoadType.Full:
                                MediaCache.Remove(MediaCacheKind.AudioStream, this.videoId, deleteFile: true);
                                MediaCache.Remove(MediaCacheKind.VideoStream, this.videoId, deleteFile: true);
                                break;
                            case LoadType.VideoOnly:
                                MediaCache.Remove(MediaCacheKind.VideoStream, this.videoId, deleteFile: true);
                                break;
                            case LoadType.AudioOnly:
                                MediaCache.Remove(MediaCacheKind.AudioStream, this.videoId, deleteFile: true);
                                break;
                        }
                    }

                    if (videoId.Length != 0)
                    {
                        Google.Apis.YouTube.v3.Data.Video videoData = api.GetVideo(this.videoId);

                        spinner.Show();
                        videoLoadingProgress.Text = AXPlayerStrings.Preparing;
                        IProgress<double> audioDownloadProgress = new Progress<double>((percent) => Schedule(() => videoLoadingProgress.Text = AXPlayerStrings.DownloadingAudioStream($"{(percent * 100):N0}%")));
                        IProgress<double> videoDownloadProgress = new Progress<double>((percent) => Schedule(() => videoLoadingProgress.Text = AXPlayerStrings.DownloadingVideoStream($"{(percent * 100):N0}%")));

                        //spinnerShow = Scheduler.AddDelayed(spinner.Show, 0);

                        Schedule(() => videoProgress.MaxValue = 1);

                        if (AXPlayerDescriptionParser.IsYouTubeVideo(videoId))
                        {
                            if (timestampInURL(videoId))
                                videoUrl = videoId;
                            else
                                videoUrl = $"https://youtube.com/watch?v={this.videoId}";
                        }
                        else
                        {
                            videoUrl = $"https://youtube.com/watch?v={this.videoId}";
                        }

                        downloadSubtitles(clearCache);

                        if (loadType == LoadType.Full)
                        {
                            Schedule(() => updateVideoMetadata(this.videoId));
                        }
                        Schedule(() => idleBackground.Hide());
                        Schedule(() => thumbnailContainer.Show());

                        try
                        {
                            if (loadType == LoadType.Full)
                                await settingsContainer.AudioQualitySettings.RefreshAudioStreamList(videoUrl);
                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, e.GetDescription());
                        }

                        try
                        {
                            await settingsContainer.VideoQualitySettings.RefreshQualityList(videoUrl);
                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, e.GetDescription());
                        }

                        settingsContainer.VideoQualitySettingsCore.Show();
                        settingsContainer.AudioQualitySettingsCore.Show();

                        settingsContainer.CaptionLangOptionsEnabled.Value = true;

                        isVideoLoading = true;
                        if (true) // reuse cached streams and download only the files that are missing
                        {
                            StreamManifest streamManifest;

                            try
                            {
                                streamManifest = await app.YouTubeClient.Videos.Streams.GetManifestAsync(videoUrl);
                            }
                            catch (Exception e)
                            {
                                //Schedule(() => thumbnailContainer.Hide());
                                isVideoLoading = false;
                                loadBtnOverlayShow.Enabled.Value = true;
                                Schedule(() => spinner.Hide());
                                return;
                            }

                            IAudioStreamInfo audioStreamInfo;

                            try
                            {
                                if (audioQuality.Value == Config.AudioQuality.PreferHighQuality)
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                                else if (audioQuality.Value == Config.AudioQuality.PreferMp4a)
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                                else if (audioQuality.Value == Config.AudioQuality.PreferOpus)
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                                else
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .First();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .First();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                            }
                            catch (Exception e)
                            {
                                try
                                {
                                    /*
                                    // Select best audio stream (highest bitrate)
                                    audioStreamInfo = streamManifest
                                        .GetAudioOnlyStreams()
                                        .Where(s => s.IsAudioLanguageDefault == true)
                                        .TryGetWithHighestBitrate();
                                    */

                                    if (audioQuality.Value == Config.AudioQuality.PreferHighQuality)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferMp4a)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferOpus)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .First();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }

                                    Logger.Error(e, e.GetDescription());
                                    Logger.Log($"Prefer default audio language: {videoData.Snippet.DefaultLanguage}");
                                }
                                catch
                                {
                                    Logger.Log($"Prefer default audio language failed.\nFalling back to default audio language.");
                                    // Select best audio stream (highest bitrate)
                                    /*
                                    audioStreamInfo = streamManifest
                                        .GetAudioOnlyStreams()
                                        .TryGetWithHighestBitrate();
                                    */

                                    if (audioQuality.Value == Config.AudioQuality.PreferHighQuality)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferMp4a)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferOpus)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .First();
                                        //settingsContainer.AudioQualitySettings.Caption = NekoPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                            }

                            IVideoStreamInfo videoStreamInfo;

                            try
                            {
                                // Select best video stream (1080p60 in this example)
                                videoStreamInfo = streamManifest
                                    .GetVideoOnlyStreams()
                                    .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.WebM)
                                    .Where(s => s.VideoQuality.Label.Contains(settingsContainer.VideoQualitySettings.Current.Value))
                                    .First();

                                settingsContainer.VideoQualitySettings.Caption = AXPlayerStrings.VideoQualityWithLabel($"{videoStreamInfo.VideoQuality.Label}, {videoStreamInfo.VideoCodec}, {videoStreamInfo.VideoQuality.Framerate}fps");
                            }
                            catch (Exception e)
                            {
                                try
                                {
                                    Logger.Error(e, e.GetDescription());
                                    // Select best video stream (1080p60 in this example)
                                    videoStreamInfo = streamManifest
                                        .GetVideoOnlyStreams()
                                        .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.WebM)
                                        .TryGetWithHighestVideoQuality();

                                    settingsContainer.VideoQualitySettings.Caption = AXPlayerStrings.VideoQualityWithLabel($"{videoStreamInfo.VideoQuality.Label}, {videoStreamInfo.VideoCodec}, {videoStreamInfo.VideoQuality.Framerate}fps");
                                }
                                catch (Exception e2)
                                {
                                    Logger.Error(e2, e2.GetDescription());
                                    // Select best video stream (1080p60 in this example)
                                    videoStreamInfo = streamManifest
                                        .GetVideoOnlyStreams()
                                        .Where(s => s.VideoQuality.Label.Contains(settingsContainer.VideoQualitySettings.Current.Value))
                                        .First();

                                    settingsContainer.VideoQualitySettings.Caption = AXPlayerStrings.VideoQualityWithLabel($"{videoStreamInfo.VideoQuality.Label}, {videoStreamInfo.VideoCodec}, {videoStreamInfo.VideoQuality.Framerate}fps");
                                }
                            }

                            videoFile = getCachedVideoFile(this.videoId) ?? string.Empty;

                            try
                            {
                                await settingsContainer.CaptionLangDropdown.RefreshCaptionLanguages(videoUrl);
                                captionEnabled.Disabled = false;
                                //Schedule(() => captionButton.Enabled.Value = true);
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, e.GetDescription());
                            }

                            ClosedCaptionTrack captionTrack = null;

                            // An audio-only reload can be triggered by selecting a specific stream.
                            // Full loads use the stream selected above from the preferred quality and language.
                            if (loadType == LoadType.AudioOnly)
                                audioStreamInfo = selectedAudioStream ?? audioStreamInfo;

                            audioStreamInfo ??= selectPlaylistCacheAudioStream(streamManifest.GetAudioOnlyStreams(), audioQuality.Value,
                                alwaysUseOriginalAudio.Value, appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString());

                            try
                            {
                                if (captionEnabled.Value)
                                {
                                    var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                                    var trackLists = trackManifest.Tracks;

                                    if (trackLists.Count == 0)
                                    {
                                        captionEnabled.Value = false;
                                        captionEnabled.Disabled = true;
                                        //Schedule(() => captionButton.Enabled.Value = false);
                                    }

                                    string preferedLang = string.Empty;

                                    if (settingsContainer.CaptionLangDropdown.Current.Value != null)
                                    {
                                        preferedLang = settingsContainer.CaptionLangDropdown.Current.Value.Hl.ToString();
                                    }
                                    else
                                    {
                                        preferedLang = CultureInfo.CurrentCulture.Name;
                                    }

                                    settingsContainer.CaptionLangDropdown.Current.Value = settingsContainer.CaptionLangDropdown.Items.Where(lang => lang.Hl.Contains(preferedLang)).First();

                                    var trackInfo = trackLists.Where(track => track.Language.Code.Contains(preferedLang)).First();

                                    if (trackInfo != null)
                                    {
                                        captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);

                                        if (captionEnabled.Value)
                                        {
                                            Schedule(() =>
                                            {
                                                /*
                                                alert.Text = captionLanguage.Value != ClosedCaptionLanguage.Disabled ? (trackInfo.IsAutoGenerated ? NekoPlayerStrings.SelectedCaptionAutoGen(captionLanguage.Value.GetLocalisableDescription()) : NekoPlayerStrings.SelectedCaption(captionLanguage.Value.GetLocalisableDescription())) : NekoPlayerStrings.SelectedCaption(captionLanguage.Value.GetLocalisableDescription());
                                                alert.Show();
                                                spinnerShow = Scheduler.AddDelayed(alert.Hide, 3000);
                                                */

                                                try
                                                {
                                                    ToastBase toast = new Toast(AXPlayerStrings.CaptionLanguage, settingsContainer.CaptionLangDropdown.Current.Value.Name);
                                                    onScreenDisplay.Display(toast);
                                                }
                                                catch (Exception e)
                                                {
                                                    Logger.Error(e, e.GetDescription());
                                                }
                                            });
                                        }

                                        if (MediaCache.TryGetSubtitle(this.videoId, trackInfo.Language.Code, out string srv3Path))
                                            srv3Contents = File.ReadAllText(srv3Path);
                                    }
                                }
                                else
                                {
                                    srv3Contents = string.Empty;
                                    currentVideoSource?.UpdateCaptionTrack(null, srv3Contents);
                                }
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, e.GetDescription());
                            }

                            // Compare the streams actually supported on this platform with the quality
                            // recorded for each cached file. Older caches without metadata are refreshed.
                            audioStreamInfo = ensureAndroidCompatibleAudio(streamManifest.GetAudioOnlyStreams(), audioStreamInfo);
                            videoStreamInfo = ensureAndroidCompatibleVideo(streamManifest.GetVideoOnlyStreams(), videoStreamInfo, settingsContainer.VideoQualitySettings.Current.Value);
                            string cachedAudioPath = string.Empty;
                            string cachedVideoPath = string.Empty;

                            if (!clearCache)
                            {
                                MediaCache.TryGetFile(MediaCacheKind.AudioStream, this.videoId, out cachedAudioPath);
                                MediaCache.TryGetFile(MediaCacheKind.VideoStream, this.videoId, out cachedVideoPath);

                                if (loadType != LoadType.VideoOnly && audioStreamInfo != null &&
                                    !StreamCacheQualityStore.Matches(MediaCacheKind.AudioStreamQuality, this.videoId, cachedAudioPath, StreamCacheQuality.FromAudio(audioStreamInfo)))
                                    cachedAudioPath = string.Empty;

                                if (loadType != LoadType.AudioOnly && videoStreamInfo != null &&
                                    !StreamCacheQualityStore.Matches(MediaCacheKind.VideoStreamQuality, this.videoId, cachedVideoPath, StreamCacheQuality.FromVideo(videoStreamInfo)))
                                    cachedVideoPath = string.Empty;
                            }

                            try
                            {
                                switch (loadType)
                                {
                                    case LoadType.Full:
                                    {
                                        if (string.IsNullOrEmpty(cachedAudioPath))
                                            await downloadAudioAsync(streamManifest, audioStreamInfo, this.videoId, audioDownloadProgress);
                                        else
                                            Logger.Log($"Reusing cached audio for {this.videoId}.");

                                        if (string.IsNullOrEmpty(cachedVideoPath))
                                            videoFile = await downloadVideoAsync(streamManifest, videoStreamInfo, this.videoId, videoDownloadProgress);
                                        else
                                        {
                                            videoFile = cachedVideoPath;
                                            Logger.Log($"Reusing cached video for {this.videoId}.");
                                        }

                                        break;
                                    }
                                    case LoadType.AudioOnly:
                                    {
                                        if (string.IsNullOrEmpty(cachedAudioPath))
                                            await downloadAudioAsync(streamManifest, audioStreamInfo, this.videoId, audioDownloadProgress);
                                        else
                                            Logger.Log($"Reusing cached audio for {this.videoId}.");

                                        break;
                                    }
                                    case LoadType.VideoOnly:
                                    {
                                        if (string.IsNullOrEmpty(cachedVideoPath))
                                            videoFile = await downloadVideoAsync(streamManifest, videoStreamInfo, this.videoId, videoDownloadProgress);
                                        else
                                        {
                                            videoFile = cachedVideoPath;
                                            Logger.Log($"Reusing cached video for {this.videoId}.");
                                        }

                                        break;
                                    }
                                }
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, e.GetDescription());

                                string message = e.Message;

                                if (!hasCachedMedia(this.videoId, loadType))
                                {
                                    Schedule(() =>
                                    {
                                        //notificationOverlay.Push(new PushNotificationContainer(MaterialSymbols.Filled.MinusCircle, Color4.Red, message, AXPlayerStrings.General));
                                        //thumbnailContainer.Hide();
                                        spinner.Show();
                                        loadBtnOverlayShow.Enabled.Value = true;
                                    });

                                    isVideoLoading = false;
                                    return;
                                }

                                // Everything this load needs is already cached, so a failed refresh (a locked
                                // or read-only file, for example) must not take the video down.
                                if (loadType != LoadType.AudioOnly)
                                    videoFile = getCachedVideoFile(this.videoId) ?? videoFile;
                            }

                            // Video-only reloads normally keep the existing audio cache entry. If it has
                            // gone missing, restore it before constructing a player that opens the file.
                            if (!MediaCache.TryGetFile(MediaCacheKind.AudioStream, this.videoId, out _))
                            {
                                try
                                {
                                    await downloadAudioAsync(streamManifest, audioStreamInfo, this.videoId, audioDownloadProgress);
                                }
                                catch (Exception e)
                                {
                                    Logger.Error(e, e.GetDescription());
                                    Schedule(() =>
                                    {
                                        //notificationOverlay.Push(new PushNotificationContainer(MaterialSymbols.Filled.MinusCircle, Color4.Red, e.Message, AXPlayerStrings.General));
                                        //thumbnailContainer.Hide();
                                        spinner.Hide();
                                        loadBtnOverlayShow.Enabled.Value = true;
                                    });

                                    isVideoLoading = false;
                                    return;
                                }
                            }

                            if (!MediaCache.TryGetFile(MediaCacheKind.AudioStream, this.videoId, out _))
                            {
                                Logger.Log($"Audio cache is unavailable for {this.videoId}; playback cannot start.", LoggingTarget.Runtime, LogLevel.Error);
                                Schedule(() =>
                                {
                                    //thumbnailContainer.Hide();
                                    spinner.Hide();
                                    loadBtnOverlayShow.Enabled.Value = true;
                                });

                                isVideoLoading = false;
                                return;
                            }

                            createVideoPlayer(videoFile, captionTrack, srv3Contents, pausedTime);

                            //spinnerShow = Scheduler.AddDelayed(spinner.Hide, 0);

                            spinnerShow = Scheduler.AddDelayed(addVideoToScreen, 0);

                            spinnerShow = Scheduler.AddDelayed(() => playVideo(), 0);
                            Schedule(() => thumbnailContainer.Hide());
                            isVideoLoading = false;
                            loadBtnOverlayShow.Enabled.Value = true;
                        }
                        else
                        {
                            await settingsContainer.CaptionLangDropdown.RefreshCaptionLanguages(videoUrl);
                            captionEnabled.Disabled = false;
                            //Schedule(() => captionButton.Enabled.Value = true);

                            StreamManifest streamManifest;

                            try
                            {
                                streamManifest = await app.YouTubeClient.Videos.Streams.GetManifestAsync(videoUrl);
                            }
                            catch (Exception e)
                            {
                                //Schedule(() => thumbnailContainer.Hide());
                                isVideoLoading = false;
                                loadBtnOverlayShow.Enabled.Value = true;
                                Schedule(() => spinner.Hide());
                                return;
                            }

                            IAudioStreamInfo audioStreamInfo;

                            try
                            {
                                if (audioQuality.Value == Config.AudioQuality.PreferHighQuality)
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                                else if (audioQuality.Value == Config.AudioQuality.PreferMp4a)
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                                else if (audioQuality.Value == Config.AudioQuality.PreferOpus)
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                                else
                                {
                                    if (alwaysUseOriginalAudio.Value == true)
                                    {
                                        Logger.Log($"Preferred audio language is: {videoData.Snippet.DefaultLanguage}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .First();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        Logger.Log($"Preferred audio language is: {appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()}");
                                        // Select best audio stream (highest bitrate)
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioLanguage.Value.Code.Contains(appGlobalConfig.Get<Language>(AXPlayerSetting.AudioLanguage).ToString()))
                                            .First();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                            }
                            catch (Exception e)
                            {
                                try
                                {
                                    /*
                                    // Select best audio stream (highest bitrate)
                                    audioStreamInfo = streamManifest
                                        .GetAudioOnlyStreams()
                                        .Where(s => s.IsAudioLanguageDefault == true)
                                        .TryGetWithHighestBitrate();
                                    */

                                    if (audioQuality.Value == Config.AudioQuality.PreferHighQuality)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferMp4a)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferOpus)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.IsAudioLanguageDefault == true)
                                            .First();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }

                                    Logger.Error(e, e.GetDescription());
                                    Logger.Log($"Prefer default audio language: {videoData.Snippet.DefaultLanguage}");
                                }
                                catch
                                {
                                    Logger.Log($"Prefer default audio language failed.\nFalling back to default audio language.");
                                    // Select best audio stream (highest bitrate)
                                    /*
                                    audioStreamInfo = streamManifest
                                        .GetAudioOnlyStreams()
                                        .TryGetWithHighestBitrate();
                                    */

                                    if (audioQuality.Value == Config.AudioQuality.PreferHighQuality)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferMp4a)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioCodec.Contains("mp4a"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else if (audioQuality.Value == Config.AudioQuality.PreferOpus)
                                    {
                                        audioStreamInfo = (IAudioStreamInfo)streamManifest
                                            .GetAudioOnlyStreams()
                                            .Where(s => s.AudioCodec.Contains("opus"))
                                            .TryGetWithHighestBitrate();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                    else
                                    {
                                        audioStreamInfo = streamManifest
                                            .GetAudioOnlyStreams()
                                            .First();
                                        settingsContainer.AudioQualitySettings.Caption = AXPlayerStrings.AudioQualityWithLabel($"{audioStreamInfo.AudioCodec}, {audioStreamInfo.Bitrate.KiloBitsPerSecond:N0}kbps");
                                    }
                                }
                            }

                            IVideoStreamInfo videoStreamInfo;

                            try
                            {
                                // Select best video stream (1080p60 in this example)
                                videoStreamInfo = streamManifest
                                    .GetVideoOnlyStreams()
                                    .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.WebM)
                                    .Where(s => s.VideoQuality.Label.Contains(settingsContainer.VideoQualitySettings.Current.Value))
                                    .First();

                                settingsContainer.VideoQualitySettings.Caption = AXPlayerStrings.VideoQualityWithLabel($"{videoStreamInfo.VideoQuality.Label}, {videoStreamInfo.VideoCodec}, {videoStreamInfo.VideoQuality.Framerate}fps");
                            }
                            catch (Exception e)
                            {
                                try
                                {
                                    Logger.Error(e, e.GetDescription());
                                    // Select best video stream (1080p60 in this example)
                                    videoStreamInfo = streamManifest
                                        .GetVideoOnlyStreams()
                                        .Where(s => s.Container == YoutubeExplode.Videos.Streams.Container.WebM)
                                        .TryGetWithHighestVideoQuality();

                                    settingsContainer.VideoQualitySettings.Caption = AXPlayerStrings.VideoQualityWithLabel($"{videoStreamInfo.VideoQuality.Label}, {videoStreamInfo.VideoCodec}, {videoStreamInfo.VideoQuality.Framerate}fps");
                                }
                                catch (Exception e2)
                                {
                                    Logger.Error(e2, e2.GetDescription());
                                    // Select best video stream (1080p60 in this example)
                                    videoStreamInfo = streamManifest
                                        .GetVideoOnlyStreams()
                                        .Where(s => s.VideoQuality.Label.Contains(settingsContainer.VideoQualitySettings.Current.Value))
                                        .First();

                                    settingsContainer.VideoQualitySettings.Caption = AXPlayerStrings.VideoQualityWithLabel($"{videoStreamInfo.VideoQuality.Label}, {videoStreamInfo.VideoCodec}, {videoStreamInfo.VideoQuality.Framerate}fps");
                                }
                            }

                            ClosedCaptionTrack captionTrack = null;

                            audioStreamInfo = settingsContainer.AudioQualitySettings.Current.Value;

                            try
                            {
                                if (captionEnabled.Value)
                                {
                                    var trackManifest = await game.YouTubeClient.Videos.ClosedCaptions.GetManifestAsync(videoUrl);

                                    var trackLists = trackManifest.Tracks;

                                    if (trackLists.Count == 0)
                                    {
                                        captionEnabled.Value = false;
                                        captionEnabled.Disabled = true;
                                        //Schedule(() => captionButton.Enabled.Value = false);
                                    }

                                    string preferedLang = string.Empty;

                                    if (settingsContainer.CaptionLangDropdown.Current.Value != null)
                                    {
                                        preferedLang = settingsContainer.CaptionLangDropdown.Current.Value.Hl.ToString();
                                    }
                                    else
                                    {
                                        preferedLang = CultureInfo.CurrentCulture.Name;
                                    }

                                    settingsContainer.CaptionLangDropdown.Current.Value = settingsContainer.CaptionLangDropdown.Items.Where(lang => lang.Hl.Contains(preferedLang)).First();

                                    var trackInfo = trackLists.Where(track => track.Language.Code.Contains(preferedLang)).First();

                                    if (trackInfo != null)
                                    {
                                        captionTrack = await game.YouTubeClient.Videos.ClosedCaptions.GetAsync(trackInfo);

                                        if (captionEnabled.Value)
                                        {
                                            Schedule(() =>
                                            {
                                                try
                                                {
                                                    ToastBase toast = new Toast(AXPlayerStrings.CaptionLanguage, settingsContainer.CaptionLangDropdown.Current.Value.Name);
                                                    onScreenDisplay.Display(toast);
                                                }
                                                catch (Exception e)
                                                {
                                                    Logger.Error(e, e.GetDescription());
                                                }
                                            });
                                        }

                                        if (MediaCache.TryGetSubtitle(this.videoId, trackInfo.Language.Code, out string srv3Path))
                                            srv3Contents = File.ReadAllText(srv3Path);
                                    }
                                }
                                else
                                {
                                    srv3Contents = string.Empty;
                                    currentVideoSource?.UpdateCaptionTrack(null, srv3Contents);
                                }
                            }
                            catch (Exception e)
                            {
                                Logger.Error(e, e.GetDescription());
                            }

                            videoFile = getCachedVideoFile(this.videoId) ?? string.Empty;

                            createVideoPlayer(videoFile, captionTrack, srv3Contents, pausedTime);

                            //spinnerShow = Scheduler.AddDelayed(spinner.Hide, 0);

                            spinnerShow = Scheduler.AddDelayed(addVideoToScreen, 0);

                            spinnerShow = Scheduler.AddDelayed(() => playVideo(), 0);
                            Schedule(() => thumbnailContainer.Hide());
                            isVideoLoading = false;
                            loadBtnOverlayShow.Enabled.Value = true;
                        }
                    }
                    else
                    {
                        /*
                        Toast toast = new Toast(NekoPlayerStrings.General, NekoPlayerStrings.NoVideoIdError);

                        onScreenDisplay.Display(toast);
                        */
                    }
                });
            }, cancellationToken).FireAndForget();
        }

        private Storage exportStorage = null!;

        [Resolved]
        private OnScreenDisplay onScreenDisplay { get; set; }

        private void exportLogs()
        {
            const string archive_filename = "compressed-logs.zip";

            try
            {
                GlobalStatistics.OutputToLog();
                Logger.Flush();

                var logStorage = Logger.Storage;

                using (var outStream = exportStorage.CreateFileSafely(archive_filename))
                using (var zip = ZipArchive.CreateArchive())
                {
                    foreach (string? f in logStorage.GetFiles(string.Empty, "*.log"))
                        FileUtils.AttemptOperation(z => z.AddEntry(f, logStorage.GetStream(f), closeStream: true), zip, throwOnFailure: false);

                    zip.SaveTo(outStream, new ZipWriterOptions(CompressionType.Deflate));
                }
            }
            catch
            {
                // cleanup if export is failed or canceled.
                exportStorage.Delete(archive_filename);
                throw;
            }

            Schedule(() =>
            {
                Toast toast = new Toast(AXPlayerStrings.General, AXPlayerStrings.LogsExportFinished);

                onScreenDisplay.Display(toast);
                exportStorage.PresentFileExternally(archive_filename);
            });
        }

        [Resolved]
        private PrismPlayerApp game { get; set; }

        private enum GCLatencyMode
        {
            Default,
            Interactive,
        }

        /// <summary>
        /// Contrary to <see cref="Display.Equals(osu.Framework.Platform.Display?)"/>, this comparer disregards the value of <see cref="Display.Bounds"/>.
        /// We want to just show a list of displays, and for the purposes of settings we don't care about their bounds when it comes to the list.
        /// However, <see cref="IWindow.DisplaysChanged"/> fires even if only the resolution of the current display was changed
        /// (because it causes the bounds of all displays to also change).
        /// We're not interested in those changes, so compare only the rest that we actually care about.
        /// This helps to avoid a bindable/event feedback loop, in which a resolution change
        /// would trigger a display "change", which would in turn reset resolution again.
        /// </summary>
        private class DisplayListComparer : IEqualityComparer<Display>
        {
            public static readonly DisplayListComparer DEFAULT = new DisplayListComparer();

            public bool Equals(Display? x, Display? y)
            {
                if (ReferenceEquals(x, y)) return true;
                if (ReferenceEquals(x, null)) return false;
                if (ReferenceEquals(y, null)) return false;

                return x.Index == y.Index
                       && x.Name == y.Name
                       && x.DisplayModes.SequenceEqual(y.DisplayModes);
            }

            public int GetHashCode(Display obj)
            {
                var hashCode = new HashCode();

                hashCode.Add(obj.Index);
                hashCode.Add(obj.Name);
                hashCode.Add(obj.DisplayModes.Length);
                foreach (var displayMode in obj.DisplayModes)
                    hashCode.Add(displayMode);

                return hashCode.ToHashCode();
            }
        }

        private partial class RendererSettingsDropdown : FormEnumDropdown<RendererType>
        {
            private RendererType hostResolvedRenderer;
            private bool automaticRendererInUse;

            [BackgroundDependencyLoader]
            private void load(FrameworkConfigManager config, GameHost host)
            {
                var renderer = config.GetBindable<RendererType>(FrameworkSetting.Renderer);
                automaticRendererInUse = renderer.Value == RendererType.Automatic;
                hostResolvedRenderer = host.ResolvedRenderer;
            }

            protected override LocalisableString GenerateItemText(RendererType item)
            {
                if (item == RendererType.Automatic && automaticRendererInUse)
                    return AXPlayerStrings.RenderTypeAutomaticIsUse(hostResolvedRenderer.GetDescription());

                if (item == RendererType.Automatic)
                {
                    return AXPlayerStrings.RenderTypeAutomatic;
                }

                return base.GenerateItemText(item);
            }
        }

        private partial class ReportDropdown : FormDropdown<VideoAbuseReportReasonItem>
        {
            protected override LocalisableString GenerateItemText(VideoAbuseReportReasonItem item)
            {
                return item.Label;
            }
        }

        private partial class WindowModeDropdown : FormDropdown<WindowMode>
        {
            protected override LocalisableString GenerateItemText(WindowMode item)
            {
                switch (item)
                {
                    case WindowMode.Windowed:
                        return AXPlayerStrings.Windowed;

                    case WindowMode.Borderless:
                        return AXPlayerStrings.Borderless;

                    case WindowMode.Fullscreen:
                        return AXPlayerStrings.Fullscreen;
                }
                return base.GenerateItemText(item);
            }
        }

        private partial class AudioDeviceDropdown : FormDropdown<string>
        {
            protected override LocalisableString GenerateItemText(string item)
                => string.IsNullOrEmpty(item) ? AXPlayerStrings.Default : base.GenerateItemText(item);
        }

        private partial class FrameSyncDropdown : FormEnumDropdown<FrameSync>
        {
            protected override LocalisableString GenerateItemText(FrameSync item)
            {
                switch (item)
                {
                    case FrameSync.VSync:
                        return AXPlayerStrings.VSync;

                    case FrameSync.Limit2x:
                        return AXPlayerStrings.RefreshRate2X;

                    case FrameSync.Limit4x:
                        return AXPlayerStrings.RefreshRate4X;

                    case FrameSync.Limit8x:
                        return AXPlayerStrings.RefreshRate8X;

                    case FrameSync.Unlimited:
                        return AXPlayerStrings.Unlimited;
                }
                return base.GenerateItemText(item);
            }
        }

        public enum LoadType
        {
            Full,
            VideoOnly,
            AudioOnly,
        }
    }
}
