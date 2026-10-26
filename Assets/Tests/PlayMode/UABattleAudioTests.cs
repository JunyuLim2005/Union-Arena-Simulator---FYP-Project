using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FYP.UA.Networking.Tests
{
    public sealed class UABattleAudioTests
    {
        [SetUp]
        public void SetUp() => UASettings.ResetForTests();

        [TearDown]
        public void TearDown() => UASettings.ResetForTests();

        [UnityTest]
        public IEnumerator ControllerUsesSeparateLoopingBgmAndSfxSources()
        {
            var root = new GameObject("battle-audio");
            root.SetActive(false);
            AudioClip bgm = AudioClip.Create("bgm", 4410, 1, 44100, false);
            AudioClip draw = AudioClip.Create("draw", 4410, 1, 44100, false);
            AudioClip play = AudioClip.Create("play", 4410, 1, 44100, false);
            try
            {
                var controller = root.AddComponent<UABattleAudioController>();
                controller.ConfigureForTests(bgm, draw, play);
                Object.DestroyImmediate(controller.BgmSource);
                Object.DestroyImmediate(controller.SfxSource);
                UASettings.BgmVolume = 0.4f;
                UASettings.SfxVolume = 0.6f;
                root.SetActive(true);
                yield return null;

                Assert.That(controller.BgmSource, Is.Not.SameAs(controller.SfxSource));
                Assert.That(controller.BgmSource.clip, Is.SameAs(bgm));
                Assert.That(controller.BgmSource.loop, Is.True);
                Assert.That(controller.BgmSource.spatialBlend, Is.Zero);
                Assert.That(controller.SfxSource.spatialBlend, Is.Zero);
                Assert.That(controller.BgmSource.volume, Is.EqualTo(0.4f));
                Assert.That(controller.SfxSource.volume, Is.EqualTo(0.6f));
                Object.DestroyImmediate(controller.BgmSource);
                Object.DestroyImmediate(controller.SfxSource);
                controller.enabled = false;
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(bgm);
                Object.Destroy(draw);
                Object.Destroy(play);
            }
        }

        [Test]
        public void SettingsUpdateEnabledSourcesAndUnsubscribeWhenDisabled()
        {
            var root = new GameObject("battle-audio-settings");
            root.SetActive(false);
            try
            {
                var controller = root.AddComponent<UABattleAudioController>();
                root.SetActive(true);
                UASettings.BgmVolume = 0.35f;
                UASettings.SfxVolume = 0.65f;
                Assert.That(controller.BgmSource.volume, Is.EqualTo(0.35f));
                Assert.That(controller.SfxSource.volume, Is.EqualTo(0.65f));

                controller.enabled = false;
                UASettings.BgmVolume = 0.1f;
                UASettings.SfxVolume = 0.2f;
                Assert.That(controller.BgmSource.volume, Is.EqualTo(0.35f));
                Assert.That(controller.SfxSource.volume, Is.EqualTo(0.65f));

                controller.enabled = true;
                Assert.That(controller.BgmSource.volume, Is.EqualTo(0.1f));
                Assert.That(controller.SfxSource.volume, Is.EqualTo(0.2f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DrawAndEntryCuesMapToTheSelectedSounds()
        {
            var root = new GameObject("battle-audio");
            root.SetActive(false);
            AudioClip bgm = AudioClip.Create("bgm", 32, 1, 8000, false);
            AudioClip draw = AudioClip.Create("draw", 32, 1, 8000, false);
            AudioClip play = AudioClip.Create("play", 32, 1, 8000, false);
            try
            {
                var controller = root.AddComponent<UABattleAudioController>();
                controller.ConfigureForTests(bgm, draw, play);
                controller.PlayCue(new UACombatAnimationCue(
                    UACombatAnimationCueType.Draw, new PlayerId(0),
                    new PlayerId(1), new[] { "back:draw" }));
                controller.PlayCue(new UACombatAnimationCue(
                    UACombatAnimationCueType.Entry, new PlayerId(0),
                    new PlayerId(1), new[] { "instance:entry" }));
                controller.PlayCue(new UACombatAnimationCue(
                    UACombatAnimationCueType.Attack, new PlayerId(0),
                    new PlayerId(1), new[] { "instance:attack" }));

                Assert.That(controller.DrawPlayCount, Is.EqualTo(1));
                Assert.That(controller.CardPlayCount, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(bgm);
                Object.DestroyImmediate(draw);
                Object.DestroyImmediate(play);
            }
        }

        [UnityTest]
        public IEnumerator MissingVisualDrawNotifiesStartBeforeCompletion()
        {
            var canvas = new GameObject("cue-start-canvas", typeof(RectTransform),
                typeof(Canvas));
            var owner = new GameObject("cue-start-controller", typeof(RectTransform));
            try
            {
                owner.transform.SetParent(canvas.transform, false);
                var controller = owner.AddComponent<UACombatAnimationController>();
                var cue = new UACombatAnimationCue(
                    UACombatAnimationCueType.Draw, new PlayerId(0),
                    new PlayerId(1), new[] { "back:missing" });
                LogAssert.Expect(LogType.Warning,
                    "[UACombatAnimation] Missing visual for Draw key 'back:missing'.");
                UACombatPreparedSequence prepared = controller.Prepare(new[] { cue }, _ => null);
                Assert.That(prepared, Is.Not.Null);
                var calls = new List<string>();
                controller.Enqueue(prepared,
                    onCueCompleted: item => calls.Add("complete:" + item.Type),
                    onCueStarted: item => calls.Add("start:" + item.Type));
                Assert.That(calls.First(), Is.EqualTo("start:Draw"));
                yield return null;
                float deadline = Time.realtimeSinceStartup + 3f;
                while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(calls, Is.EqualTo(new[] { "start:Draw", "complete:Draw" }));
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
