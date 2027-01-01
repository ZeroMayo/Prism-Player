// Copyright (c) 2027 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Localisation;
using PrismPlayer.App.Graphics;
using PrismPlayer.App.Localisation;

namespace PrismPlayer.App.Tests.Graphics
{
    [TestFixture]
    public class TestOverlayColourScheme
    {
        [TestCase(OverlayColourScheme.Red, nameof(AXPlayerStrings.OverlayColourRed))]
        [TestCase(OverlayColourScheme.Orange, nameof(AXPlayerStrings.OverlayColourOrange))]
        [TestCase(OverlayColourScheme.Lime, nameof(AXPlayerStrings.OverlayColourLime))]
        [TestCase(OverlayColourScheme.Green, nameof(AXPlayerStrings.OverlayColourGreen))]
        [TestCase(OverlayColourScheme.Aquamarine, nameof(AXPlayerStrings.OverlayColourAquamarine))]
        [TestCase(OverlayColourScheme.Blue, nameof(AXPlayerStrings.OverlayColourBlue))]
        [TestCase(OverlayColourScheme.Purple, nameof(AXPlayerStrings.OverlayColourPurple))]
        [TestCase(OverlayColourScheme.Plum, nameof(AXPlayerStrings.OverlayColourPlum))]
        [TestCase(OverlayColourScheme.Pink, nameof(AXPlayerStrings.OverlayColourPink))]
        public void UsesLocalisableColourName(OverlayColourScheme scheme, string propertyName)
        {
            var attribute = typeof(OverlayColourScheme).GetField(scheme.ToString())!
                .GetCustomAttributesData()
                .Single(a => a.AttributeType == typeof(LocalisableDescriptionAttribute));

            Assert.That(attribute.ConstructorArguments[0].Value, Is.EqualTo(typeof(AXPlayerStrings)));
            Assert.That(attribute.ConstructorArguments[1].Value, Is.EqualTo(propertyName));
        }

        [Test]
        public void AllSchemesHaveLocalisableNames()
        {
            foreach (var scheme in Enum.GetValues<OverlayColourScheme>())
            {
                var field = typeof(OverlayColourScheme).GetField(scheme.ToString())!;
                Assert.That(field.GetCustomAttributesData().Any(a => a.AttributeType == typeof(LocalisableDescriptionAttribute)), Is.True);
            }
        }
    }
}
