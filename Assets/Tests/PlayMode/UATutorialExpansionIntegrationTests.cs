using System;
using System.Collections;
using System.Linq;
using FYP.UA.Presentation;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.Networking.Tests
{
    public sealed class UATutorialExpansionIntegrationTests
    {
        private Component owner;
        private UATutorialMatchHost host;
        private UAInputCommandAdapter input;
        private UABattlePresenter presenter;
        private UATutorialOverlayUI overlay;
        private string previousPrefix;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousPrefix = UATutorialProgressStore.KeyPrefix;
            UATutorialProgressStore.KeyPrefix = "FYP.Tests.Tutorial.Expansion." + Guid.NewGuid().ToString("N") + ".";
            foreach (Component item in UnityEngine.Object.FindObjectsByType(
                Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true),
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(item.gameObject);
            yield return SceneManager.LoadSceneAsync("UA Tutorial Bootstrap");
            yield return Await(() => UnityEngine.Object.FindFirstObjectByType<UATutorialLessonMenu>() != null, "lesson menu");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (Component item in UnityEngine.Object.FindObjectsByType(
                Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true),
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(item.gameObject);
            yield return SceneManager.LoadSceneAsync("UA Main Menu");
            foreach (UATutorialLesson lesson in Enum.GetValues(typeof(UATutorialLesson)))
                PlayerPrefs.DeleteKey(UATutorialProgressStore.KeyPrefix + (int)lesson);
            UATutorialProgressStore.KeyPrefix = previousPrefix;
        }

        [Test]
        public void RuntimeCanStartASelectedLessonInsteadOfOnlyTheFullTutorial()
        {
            Type owner = Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true);
            Assert.That(owner.GetMethod("StartLesson"), Is.Not.Null,
                "The lesson picker needs a runtime entry point for the selected lesson.");
            Assert.That(owner.GetMethod("ReturnToLessons"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator MenuWaitsForSelectionAndMovementReplaysTheSelectedLesson()
        {
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("UA Tutorial Bootstrap"));
            Component runtime = FindOwner();
            Assert.That(runtime.GetType().GetProperty("Host").GetValue(runtime), Is.Null);
            yield return Begin(UATutorialLesson.Movement);
            Assert.That(host.CurrentView.Title, Is.EqualTo("Movement"));
            string oldMatch = host.LastSnapshot.MatchId;
            owner.GetType().GetMethod("RestartTutorial").Invoke(owner, null);
            yield return Await(() => UnityEngine.Object.FindFirstObjectByType<UATutorialOverlayUI>() != overlay, "lesson restart");
            Bind();
            Assert.That(host.LastSnapshot.MatchId, Is.Not.EqualTo(oldMatch));
            Assert.That(host.CurrentView.Title, Is.EqualTo("Movement"));
            Assert.That(UnityEngine.Object.FindObjectsByType<UATutorialOverlayUI>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PauseReturnsToLessonsWithoutLeavingAnActiveOldHost()
        {
            yield return Begin(UATutorialLesson.ApAndEnergy);
            UATutorialMatchHost previous = host;
            long revision = previous.LastSnapshot.Revision;
            overlay.HandleEscape();
            yield return null;
            overlay.GetComponentsInChildren<Button>().Single(button => button.name == "Lessons").onClick.Invoke();
            yield return Await(() => UnityEngine.Object.FindFirstObjectByType<UATutorialLessonMenu>() != null, "return to lessons");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("UA Tutorial Bootstrap"));
            previous.SubmitPlayer(new SelectPhaseCommand(FYP.UA.MatchCore.UAPhase.End));
            Assert.That(previous.LastSnapshot.Revision, Is.EqualTo(revision));
            Assert.That(UnityEngine.Object.FindObjectsByType(Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true),
                FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RaidUsesRealPositionChoiceAndRecordsCompletion()
        {
            yield return Begin(UATutorialLesson.Raid);
            Assert.That(host.CurrentView.Hint, Does.Contain("Drag"), "Teach the implemented gesture, not a nonexistent Raid menu.");
            PlayerStateSnapshot local = host.LastSnapshot.Players[0];
            string raid = local.Hand.Cards.First(card => card.DefinitionId == UATutorialDeckOrder.Eva080).InstanceId;
            string target = local.EnergyLine.Cards.First(card => card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;
            Assert.That(UATutorialProgressStore.IsComplete(UATutorialLesson.Raid), Is.False);
            Assert.That(presenter.TryGetCardRect("instance:" + raid, out RectTransform source), Is.True);
            Assert.That(presenter.TryGetCardRect("instance:" + target, out RectTransform destination), Is.True);
            Vector2 press = RectTransformUtility.WorldToScreenPoint(null, source.TransformPoint(source.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { pointerId = -1, pointerDrag = source.gameObject,
                button = PointerEventData.InputButton.Left, pressPosition = press, position = press };
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, destination.TransformPoint(destination.rect.center));
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.dragHandler);
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.endDragHandler);
            yield return Await(() => host.LastSnapshot.PendingEffectSession != null && input.InputEnabled, "raid position selection");
            var session = host.LastSnapshot.PendingEffectSession;
            Assert.That(session.RuleId, Is.EqualTo("system.raid.position"));
            input.RequestEffectOption(session.Id, session.Candidates[1].Token);
            yield return Await(() => UATutorialProgressStore.IsComplete(UATutorialLesson.Raid), "completed raid presentation");
            Assert.That(host.CurrentView.ShowSummary, Is.True);
            Assert.That(host.LastSnapshot.Players[0].FrontLine.Cards.Single(card => card.InstanceId == raid).RaidLayers.Count, Is.GreaterThan(0));
            Assert.That(UATutorialProgressStore.IsComplete(UATutorialLesson.Challenge), Is.False);
        }

        [UnityTest]
        public IEnumerator ChallengeAllowsTheBoardAndRecordsOnlyARealVictory()
        {
            yield return Begin(UATutorialLesson.Challenge);
            Assert.That(host.CurrentView.AllowFreeInteraction, Is.True);
            yield return null;
            Assert.That(overlay.GetComponentsInChildren<Button>(true).Where(button => button.name.EndsWith(" blocker", StringComparison.OrdinalIgnoreCase))
                .Any(button => button.gameObject.activeInHierarchy), Is.False, "Free practice must not leave tutorial blockers over the board.");
            Assert.That(UATutorialProgressStore.IsComplete(UATutorialLesson.Challenge), Is.False);
            input.RequestSelectPhase(FYP.UA.MatchCore.UAPhase.Attack);
            yield return Await(() => input.InputEnabled, "attack phase");
            string[] attackers = host.LastSnapshot.Players[0].FrontLine.Cards.Select(card => card.InstanceId).ToArray();
            foreach (string attacker in attackers)
            {
                input.RequestAttack(attacker);
                yield return null;
                if (host.LastSnapshot.PendingEffectSession?.Owner == new PlayerId(0))
                {
                    yield return Await(() => input.InputEnabled, "life selection ready");
                    var session = host.LastSnapshot.PendingEffectSession;
                    input.RequestSelectLifeCards(session.Id, new[] { session.Candidates[0].Token });
                }
                yield return Await(() => host.LastSnapshot.Outcome != MatchOutcome.InProgress ||
                    (host.LastSnapshot.AttackStep == AttackStep.None || host.LastSnapshot.AttackStep == AttackStep.AttackEnd) &&
                    host.LastSnapshot.PendingEffectSession == null && input.InputEnabled,
                    "attack resolves");
                if (host.LastSnapshot.Outcome != MatchOutcome.InProgress) break;
            }
            Assert.That(host.LastSnapshot.WinnerPlayer, Is.EqualTo(new PlayerId(0)));
            yield return Await(() => UATutorialProgressStore.IsComplete(UATutorialLesson.Challenge), "victory presentation and progress");
            Assert.That(host.CurrentView.ShowSummary, Is.True);
            Assert.That(overlay.IsBlockingModalVisible, Is.True);
            Assert.That(UnityEngine.Object.FindObjectsByType<UAMatchResultDialog>(FindObjectsSortMode.None)
                .Any(dialog => dialog.gameObject.activeInHierarchy), Is.False, "Tutorial summary replaces the normal match-result modal.");
        }

        private IEnumerator Begin(UATutorialLesson lesson)
        {
            var menu = UnityEngine.Object.FindFirstObjectByType<UATutorialLessonMenu>();
            menu.SelectLesson(lesson);
            menu.GetComponentsInChildren<Button>().Single(button => button.name == "Start Lesson").onClick.Invoke();
            yield return Await(() => SceneManager.GetActiveScene().name == "UA Battle Zone" && FindOwner()?.GetType().GetProperty("Host").GetValue(FindOwner()) != null, "selected lesson battle");
            Bind();
            yield return Await(() => presenter.IsTutorialPresentationReady && input.InputEnabled || host.CurrentView.ShowContinue, "lesson ready");
        }
        private void Bind()
        {
            owner = FindOwner();
            host = (UATutorialMatchHost)owner.GetType().GetProperty("Host").GetValue(owner);
            input = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            presenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            overlay = UnityEngine.Object.FindFirstObjectByType<UATutorialOverlayUI>();
        }
        private static Component FindOwner() => UnityEngine.Object.FindFirstObjectByType(Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true)) as Component;
        private IEnumerator Await(Func<bool> condition, string description)
        {
            float end = Time.realtimeSinceStartup + 25;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(condition(), Is.True, description + $"; phase={host?.LastSnapshot.Phase}, attack={host?.LastSnapshot.AttackStep}, " +
                $"session={host?.LastSnapshot.PendingEffectSession?.RuleId}, owner={host?.LastSnapshot.PendingEffectSession?.Owner}, " +
                $"input={input?.InputEnabled}, blocked={host?.CurrentView.InputBlocked}, feedback={host?.CurrentView.Feedback}, outcome={host?.LastSnapshot.Outcome}");
        }
    }
}
