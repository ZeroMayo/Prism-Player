// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Input.Bindings;
using PrismPlayer.App.Input.Binding;

namespace PrismPlayer.App.Tests.Input
{
    [TestFixture]
    public class TestFullscreenShortcut
    {
        [Test]
        public void TestDefaultBinding()
        {
            var binding = GlobalActionContainer.GlobalKeyBindings.Single(b => (GlobalAction)b.Action == GlobalAction.ToggleFullscreen);
            Assert.That(binding.KeyCombination.Keys, Is.EquivalentTo(new[] { InputKey.F }));
        }

        [Test]
        public void TestShortcutIsCategorised()
        {
            Assert.That(GlobalShortcutCategories.All.SelectMany(category => category.Actions), Does.Contain(GlobalAction.ToggleFullscreen));
        }
    }
}
