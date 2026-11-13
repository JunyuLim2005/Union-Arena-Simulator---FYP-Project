using System;
using System.Reflection;
using FYP.UA.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FYP.UA.Editor.Tests
{
    public sealed class WindowsPlayerResolutionTests
    {
        [SetUp]
        public void SetUp() => UASettings.ResetForTests();

        [TearDown]
        public void TearDown() => UASettings.ResetForTests();

        [Test]
        public void WindowsResolutionPolicyIsBorderless1920By1080()
        {
            AssertAppliedResolution(1920, 1080, FullScreenMode.FullScreenWindow);
        }

        [Test]
        public void WindowsResolutionPolicyUsesConfirmedDisplay()
        {
            UASettings.SaveDisplay(new UADisplaySettings(UADisplayMode.Windowed, 1600, 900));

            AssertAppliedResolution(1600, 900, FullScreenMode.Windowed);
        }

        private static void AssertAppliedResolution(int width, int height, FullScreenMode mode)
        {
            Type policy = Type.GetType(
                "WindowsPlayerResolution, Assembly-CSharp");

            Assert.That(policy, Is.Not.Null);
            MethodInfo apply = policy.GetMethod("ApplyForTests",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(apply, Is.Not.Null);
            int callCount = 0;
            Action<int, int, FullScreenMode> setter = (actualWidth, actualHeight, actualMode) =>
            {
                callCount++;
                Assert.That(actualWidth, Is.EqualTo(width));
                Assert.That(actualHeight, Is.EqualTo(height));
                Assert.That(actualMode, Is.EqualTo(mode));
            };

            apply.Invoke(null, new object[] { setter });

            Assert.That(callCount, Is.EqualTo(1));
        }

        [Test]
        public void StandalonePlayerSettingsMatchFixedResolutionPolicy()
        {
            Assert.That(PlayerSettings.defaultScreenWidth, Is.EqualTo(1920));
            Assert.That(PlayerSettings.defaultScreenHeight, Is.EqualTo(1080));
            Assert.That(PlayerSettings.fullScreenMode,
                Is.EqualTo(FullScreenMode.FullScreenWindow));
            Assert.That(PlayerSettings.resizableWindow, Is.False);
        }
    }
}
