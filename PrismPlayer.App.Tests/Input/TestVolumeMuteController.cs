// Copyright (c) 2026 ZeroMayo <boomboxrapsody@gmail.com>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Bindables;
using PrismPlayer.App.Overlays.Volume;

namespace PrismPlayer.App.Tests.Input
{
    [TestFixture]
    public class TestVolumeMuteController
    {
        [Test]
        public void ToggleRestoresPreviousVolume()
        {
            var volume = new Bindable<double>(0.37);
            var muted = new Bindable<bool>();
            using var controller = new VolumeMuteController(volume, muted);

            controller.Toggle();
            Assert.That(muted.Value, Is.True);
            Assert.That(volume.Value, Is.Zero);

            controller.Toggle();
            Assert.That(muted.Value, Is.False);
            Assert.That(volume.Value, Is.EqualTo(0.37));
        }

        [Test]
        public void VolumeAndButtonChangesStaySynchronized()
        {
            var volume = new Bindable<double>(0);
            var muted = new Bindable<bool>();
            using var controller = new VolumeMuteController(volume, muted);
            Assert.That(muted.Value, Is.True);

            controller.Toggle();
            Assert.That(volume.Value, Is.EqualTo(1));

            volume.Value = 0.24;
            muted.Value = true;
            Assert.That(volume.Value, Is.Zero);
            muted.Value = false;
            Assert.That(volume.Value, Is.EqualTo(0.24));

            volume.Value = 0;
            Assert.That(muted.Value, Is.True);
            volume.Value = 0.6;
            Assert.That(muted.Value, Is.False);
            controller.Toggle();
            controller.Toggle();
            Assert.That(volume.Value, Is.EqualTo(0.6));
        }
    }
}
