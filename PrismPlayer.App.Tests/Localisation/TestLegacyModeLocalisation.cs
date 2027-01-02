// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Globalization;
using System.Resources;
using NUnit.Framework;
using PrismPlayer.App.Resources;

namespace PrismPlayer.App.Tests.Localisation
{
    [TestFixture]
    public class TestLegacyModeLocalisation
    {
        [TestCase("")]
        [TestCase("es")]
        [TestCase("it")]
        [TestCase("ja")]
        [TestCase("ko")]
        [TestCase("ru")]
        [TestCase("tr")]
        [TestCase("vi")]
        [TestCase("zh")]
        public void TestLegacyModeStringsArePresent(string cultureName)
        {
            var manager = new ResourceManager("PrismPlayer.App.Resources.Localisation.AXPlayer", PrismPlayerAppResources.ResourceAssembly);
            var resources = manager.GetResourceSet(CultureInfo.GetCultureInfo(cultureName), true, false);

            Assert.That(resources, Is.Not.Null);
            Assert.That(resources!.GetString("legacy_mode"), Is.Not.Null.And.Not.Empty);
            Assert.That(resources.GetString("legacy_mode_dialog"), Is.Not.Null.And.Not.Empty);
        }
    }
}
