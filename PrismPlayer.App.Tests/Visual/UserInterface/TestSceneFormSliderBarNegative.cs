// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Globalization;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using PrismPlayer.App.Graphics.UserInterfaceV2;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneFormSliderBarNegative : AXPlayerTestScene
    {
        [Test]
        public void TestSignedInput()
        {
            var value = new BindableDouble(0) { MinValue = -12, MaxValue = 12, Precision = 0.1 };
            FormSliderBar<double> slider = null!;
            TextBox textBox = null!;
            MethodInfo canAddCharacter = typeof(TextBox).GetMethod("canAddCharacter", BindingFlags.Instance | BindingFlags.NonPublic)!;

            AddStep("create signed slider", () => Add(slider = new FormSliderBar<double> { Current = value, Width = 400 }));
            AddUntilStep("find text input", () => slider.ChildrenOfType<TextBox>().Any());
            AddStep("capture text input", () => textBox = slider.ChildrenOfType<TextBox>().Single());
            AddAssert("minus sign is accepted", () => (bool)canAddCharacter.Invoke(textBox, new object[] { '-' })!);
            AddAssert("letters are rejected", () => !(bool)canAddCharacter.Invoke(textBox, new object[] { 'a' })!);
            AddStep("enter a negative value", () => textBox.Text = (-7.5).ToString(CultureInfo.CurrentCulture));
            AddAssert("negative value reaches the slider", () => value.Value == -7.5);
            AddStep("make range non-negative", () => value.MinValue = 0);
            AddAssert("subtraction remains available for positive range", () => (bool)canAddCharacter.Invoke(textBox, new object[] { '-' })!);
        }
    }
}
