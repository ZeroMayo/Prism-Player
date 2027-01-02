// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK.Input;
using PrismPlayer.App.Graphics.UserInterfaceV2;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneFormSliderBarExpressions : AXPlayerTestScene
    {
        [Test]
        public void TestPercentageExpressions()
        {
            var value = new BindableDouble(0.5) { MinValue = 0, MaxValue = 1, Precision = 0.01 };
            ManualInputManager input = null!;
            FormSliderBar<double> slider = null!;
            TextBox textBox = null!;

            AddStep("create percentage slider", () =>
            {
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = slider = new FormSliderBar<double> { Current = value, Width = 400, DisplayAsPercentage = true },
                };
            });
            AddUntilStep("find input", () => slider.ChildrenOfType<TextBox>().Any());
            AddStep("focus input", () =>
            {
                textBox = slider.ChildrenOfType<TextBox>().Single();
                input.MoveMouseTo(textBox);
                input.Click(MouseButton.Left);
            });
            AddUntilStep("input focused", () => textBox.HasFocus);
            AddStep("enter arithmetic", () => textBox.Text = "(30 - 10) * 3 / 2");
            AddStep("commit arithmetic", () => input.Key(Key.Enter));
            AddUntilStep("percentage applied", () => value.Value == 0.3);
            AddStep("focus input again", () =>
            {
                input.MoveMouseTo(textBox);
                input.Click(MouseButton.Left);
            });
            AddUntilStep("input focused again", () => textBox.HasFocus);
            AddStep("enter invalid expression", () => textBox.Text = "1 / 0");
            AddStep("commit invalid expression", () => input.Key(Key.Enter));
            AddUntilStep("previous value retained", () => value.Value == 0.3 && textBox.Text != "1 / 0");
        }

        [Test]
        public void TestSignedIntegerExpressions()
        {
            var value = new BindableInt(0) { MinValue = -20, MaxValue = 20 };
            ManualInputManager input = null!;
            FormSliderBar<int> slider = null!;
            TextBox textBox = null!;

            AddStep("create integer slider", () =>
            {
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = slider = new FormSliderBar<int> { Current = value, Width = 400 },
                };
            });
            AddUntilStep("find input", () => slider.ChildrenOfType<TextBox>().Any());
            AddStep("focus input", () =>
            {
                textBox = slider.ChildrenOfType<TextBox>().Single();
                input.MoveMouseTo(textBox);
                input.Click(MouseButton.Left);
            });
            AddUntilStep("input focused", () => textBox.HasFocus);
            AddStep("enter signed arithmetic", () => textBox.Text = "2 - 3^2");
            AddStep("commit arithmetic", () => input.Key(Key.Enter));
            AddUntilStep("integer result applied", () => value.Value == -7);
        }
    }
}
