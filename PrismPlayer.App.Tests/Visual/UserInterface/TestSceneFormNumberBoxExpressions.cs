// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osuTK.Input;
using PrismPlayer.App.Graphics.UserInterfaceV2;

namespace PrismPlayer.App.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneFormNumberBoxExpressions : AXPlayerTestScene
    {
        [Test]
        public void TestCommitExpression()
        {
            ManualInputManager input = null!;
            FormNumberBox number = null!;
            TextBox textBox = null!;
            string? committed = null;

            AddStep("create number field", () =>
            {
                Child = input = new ManualInputManager
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = number = new FormNumberBox(allowDecimals: true) { Width = 400, Current = { Value = "5" } },
                };
                number.OnCommit += (box, _) => committed = box.Text;
            });
            AddUntilStep("find text input", () => number.ChildrenOfType<TextBox>().Any());
            AddStep("focus text input", () =>
            {
                textBox = number.ChildrenOfType<TextBox>().Single();
                input.MoveMouseTo(textBox);
                input.Click(MouseButton.Left);
            });
            AddUntilStep("input focused", () => textBox.HasFocus);
            AddAssert("arithmetic characters are accepted", () =>
            {
                MethodInfo filter = typeof(TextBox).GetMethod("canAddCharacter", BindingFlags.Instance | BindingFlags.NonPublic)!;
                return "+-*/^()".All(character => (bool)filter.Invoke(textBox, new object[] { character })!);
            });
            AddStep("enter expression", () => textBox.Text = "2 + 3 * 4");
            AddStep("commit expression", () => input.Key(Key.Enter));
            AddUntilStep("result is committed", () => number.Current.Value == "14" && committed == "14");
            AddStep("focus input again", () =>
            {
                input.MoveMouseTo(textBox);
                input.Click(MouseButton.Left);
            });
            AddUntilStep("input focused again", () => textBox.HasFocus);
            AddStep("enter invalid expression", () => textBox.Text = "1 / 0");
            AddStep("commit invalid expression", () => input.Key(Key.Enter));
            AddUntilStep("previous result is restored", () => number.Current.Value == "14");
        }
    }
}
