using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FYP.UA.Editor.Tests
{
    public sealed class WindowsPlayerResolutionTests
    {
        [Test]
        public void WindowsResolutionPolicyIsExclusive1920By1080()
        {
            Type policy = Type.GetType(
                "WindowsPlayerResolution, Assembly-CSharp");

            Assert.That(policy, Is.Not.Null);
            Assert.That((int)policy.GetField("Width",
                BindingFlags.Static | BindingFlags.NonPublic)
                .GetRawConstantValue(), Is.EqualTo(1920));
            Assert.That((int)policy.GetField("Height",
                BindingFlags.Static | BindingFlags.NonPublic)
                .GetRawConstantValue(), Is.EqualTo(1080));
            Assert.That((FullScreenMode)policy.GetField("Mode",
                BindingFlags.Static | BindingFlags.NonPublic).GetValue(null),
                Is.EqualTo(FullScreenMode.ExclusiveFullScreen));
        }

        [Test]
        public void StandalonePlayerSettingsMatchFixedResolutionPolicy()
        {
            Assert.That(PlayerSettings.defaultScreenWidth, Is.EqualTo(1920));
            Assert.That(PlayerSettings.defaultScreenHeight, Is.EqualTo(1080));
            Assert.That(PlayerSettings.fullScreenMode,
                Is.EqualTo(FullScreenMode.ExclusiveFullScreen));
            Assert.That(PlayerSettings.resizableWindow, Is.False);
        }
    }
}
