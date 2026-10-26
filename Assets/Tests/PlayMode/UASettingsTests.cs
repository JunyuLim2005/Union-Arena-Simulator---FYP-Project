using System;
using FYP.UA.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.Networking.Tests
{
    public sealed class UASettingsTests
    {
        [SetUp]
        public void SetUp() => UASettings.ResetForTests();

        [TearDown]
        public void TearDown() => UASettings.ResetForTests();

        [Test]
        public void DefaultsMatchCurrentProductPolicy()
        {
            Assert.That(UASettings.BgmVolume, Is.EqualTo(0.25f));
            Assert.That(UASettings.SfxVolume, Is.EqualTo(0.80f));
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(
                new UADisplaySettings(UADisplayMode.Borderless, 1920, 1080)));
        }

        [Test]
        public void VolumeSettersClampPersistAndBroadcast()
        {
            float observedBgm = -1f;
            float observedSfx = -1f;
            UASettings.BgmVolumeChanged += value => observedBgm = value;
            UASettings.SfxVolumeChanged += value => observedSfx = value;

            UASettings.BgmVolume = 2f;
            UASettings.SfxVolume = -1f;

            Assert.That(UASettings.BgmVolume, Is.EqualTo(1f));
            Assert.That(UASettings.SfxVolume, Is.Zero);
            Assert.That(observedBgm, Is.EqualTo(1f));
            Assert.That(observedSfx, Is.Zero);
            Assert.That(PlayerPrefs.GetFloat(UASettings.BgmVolumeKey), Is.EqualTo(1f));
            Assert.That(PlayerPrefs.GetFloat(UASettings.SfxVolumeKey), Is.Zero);
        }

        [Test]
        public void DisplayIsSavedOnlyThroughValidatedConfirmation()
        {
            var selected = new UADisplaySettings(UADisplayMode.Windowed, 1600, 900);
            UASettings.SaveDisplay(selected);
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(selected));

            PlayerPrefs.SetInt(UASettings.DisplayModeKey, 99);
            PlayerPrefs.SetInt(UASettings.ResolutionWidthKey, 1366);
            PlayerPrefs.SetInt(UASettings.ResolutionHeightKey, 768);
            Assert.That(UASettings.ConfirmedDisplay, Is.EqualTo(
                new UADisplaySettings(UADisplayMode.Borderless, 1920, 1080)));
        }

        [Test]
        public void UnsupportedDisplayCannotBeSaved()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UASettings.SaveDisplay(
                new UADisplaySettings(UADisplayMode.Windowed, 1366, 768)));
        }
    }
}
