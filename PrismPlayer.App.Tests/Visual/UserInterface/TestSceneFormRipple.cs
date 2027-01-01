// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK;
using osuTK.Input;
using PrismPlayer.App.Graphics.UserInterface;
using PrismPlayer.App.Graphics.UserInterfaceV2;
using PrismPlayer.App.Localisation;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneFormRipple : AXPlayerTestScene
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void TestPressAndDisable(int controlType)
        {
            ManualInputManager input = null!;
            Drawable control = null!;
            RippleLayer ripple = null!;

            AddStep("create control", () =>
            {
                control = controlType switch
                {
                    0 => new MenuButtonItem { Enabled = { Value = true }, Text = AXPlayerStrings.Play, Action = () => { } },
                    1 => new FormControlBackground(FormControlCornerType.None),
                    _ => new FormControlBackgroundWithProfileImage(FormControlCornerType.None),
                };

                control.Anchor = Anchor.Centre;
                control.Origin = Anchor.Centre;
                control.RelativeSizeAxes = Axes.None;
                control.Size = new Vector2(200, 40);

                Child = input = new ManualInputManager { RelativeSizeAxes = Axes.Both, Child = control };
            });
            AddUntilStep("find ripple", () => control.ChildrenOfType<RippleLayer>().Any());
            AddStep("capture ripple", () => ripple = control.ChildrenOfType<RippleLayer>().Single());
            AddStep("move to control", () => input.MoveMouseTo(control));
            AddStep("press", () => input.PressButton(MouseButton.Left));
            AddUntilStep("ripple appears", () => ripple.Children.Count > 0);
            AddStep("release", () => input.ReleaseButton(MouseButton.Left));
            AddUntilStep("ripple expires", () => ripple.Children.Count == 0);
            AddStep("disable control", () =>
            {
                switch (control)
                {
                    case MenuButtonItem menu:
                        menu.Enabled.Value = false;
                        break;
                    case FormControlBackground background:
                        background.VisualStyle = VisualStyle.Disabled;
                        break;
                    case FormControlBackgroundWithProfileImage background:
                        background.VisualStyle = VisualStyle.Disabled;
                        break;
                }
            });
            AddStep("click disabled control", () => input.Click(MouseButton.Left));
            AddAssert("no ripple", () => ripple.Children.Count == 0);
        }
    }
}
