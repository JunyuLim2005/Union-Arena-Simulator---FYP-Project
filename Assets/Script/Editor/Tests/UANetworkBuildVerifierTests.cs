using FYP.UA.Editor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using FYP.UA.Network.Adapters;
using NUnit.Framework;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;

namespace FYP.UA.EditorTests
{
    public sealed class UANetworkBuildVerifierTests
    {
        private const string VerifierTypeName =
            "FYP.UA.Editor.UANetworkBuildVerifier, Assembly-CSharp-Editor";
        private GameObject restrictionDatabaseObject;

        [TestCase("ValidateTutorialBootstrapRoots")]
        [TestCase("ValidateTutorialBattleRoots")]
        public void TutorialVerifierRejectsMissingHierarchy(string method)
        {
            MethodInfo validate = typeof(UANetworkBuildVerifier).GetMethod(method,
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(validate, Is.Not.Null, method);
            var failure = Assert.Throws<TargetInvocationException>(() =>
                validate.Invoke(null, new object[] { Array.Empty<GameObject>() }));
            Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [TestCase("bootstrap reference")]
        [TestCase("preparing copy")]
        [TestCase("overlay active")]
        [TestCase("blocker reference")]
        [TestCase("border raycast")]
        [TestCase("target reference")]
        [TestCase("button caption")]
        [TestCase("duplicate coach")]
        public void TutorialVerifierRejectsBrokenAuthoredContracts(string fault)
        {
            UATutorialSceneBuilderTests.Build();
            bool bootstrap = fault == "bootstrap reference" || fault == "preparing copy";
            GameObject[] roots = UATutorialSceneBuilderTests.Open(bootstrap ?
                CardContentBuildSceneOrder.TutorialBootstrapScenePath : CardContentBuildSceneOrder.BattleScenePath);
            if (bootstrap)
            {
                var ui = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialBootstrapUI>(true)).Single();
                if (fault == "bootstrap reference") SetReference(ui, "backButton", null);
                else ((TMP_Text)new SerializedObject(ui).FindProperty("messageText").objectReferenceValue).text = "Loading";
            }
            else
            {
                var ui = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
                var spotlight = ui.GetComponent<UATutorialSpotlight>();
                if (fault == "overlay active") ui.gameObject.SetActive(true);
                if (fault == "blocker reference")
                {
                    var state = new SerializedObject(spotlight);
                    state.FindProperty("blockers").GetArrayElementAtIndex(0).objectReferenceValue = null;
                    state.ApplyModifiedPropertiesWithoutUndo();
                }
                if (fault == "border raycast") ((RectTransform)new SerializedObject(spotlight).FindProperty("border").objectReferenceValue).GetComponent<Image>().raycastTarget = true;
                if (fault == "target reference") SetReference(ui.GetComponent<UATutorialTargetResolver>(), "phaseBar", null);
                if (fault == "button caption") ui.ContinueButtonRect.GetComponentInChildren<TMP_Text>(true).text = "Next";
                if (fault == "duplicate coach") new GameObject("Coach card", typeof(RectTransform), typeof(Image)).transform.SetParent(ui.transform, false);
            }
            MethodInfo validate = typeof(UANetworkBuildVerifier).GetMethod(bootstrap ? "ValidateTutorialBootstrapRoots" : "ValidateTutorialBattleRoots", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(validate, Is.Not.Null);
            Assert.That(Assert.Throws<TargetInvocationException>(() => validate.Invoke(null, new object[] { roots })).InnerException,
                Is.TypeOf<InvalidOperationException>());
        }

        [TestCase("valid tutorial", true)]
        [TestCase("ordinary trailing sibling", false)]
        [TestCase("active tutorial", false)]
        [TestCase("incomplete tutorial", false)]
        [TestCase("duplicate tutorial", false)]
        public void MatchResultAllowsOnlyOneCompleteInactiveTutorialAfterIt(string fault, bool accepted)
        {
            UATutorialSceneBuilderTests.Build();
            GameObject[] roots = UATutorialSceneBuilderTests.Open(CardContentBuildSceneOrder.BattleScenePath);
            var overlay = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            if (fault == "ordinary trailing sibling") new GameObject("Unexpected modal", typeof(RectTransform)).transform.SetParent(overlay.transform.parent, false);
            if (fault == "active tutorial") overlay.gameObject.SetActive(true);
            if (fault == "incomplete tutorial") SetReference(overlay, "coach", null);
            if (fault == "duplicate tutorial") overlay.gameObject.AddComponent<UATutorialOverlayUI>();
            MethodInfo validate = VerifierMethod("ValidateCollapsibleBattlePanels");
            if (accepted) Assert.DoesNotThrow(() => validate.Invoke(null, new object[] { roots }));
            else Assert.That(Assert.Throws<TargetInvocationException>(() => validate.Invoke(null, new object[] { roots })).InnerException,
                Is.TypeOf<InvalidOperationException>());
        }

        [TestCase("phaseBar", "Phase Section", true)]
        [TestCase("localLife", "playerLife", true)]
        [TestCase("handArea", "playerHand", true)]
        [TestCase("actionPoints", "localActionPointsText", true)]
        [TestCase("nextPhaseButton", "Switch Phase Button", true)]
        [TestCase("phaseBar", "Phase Section", false)]
        [TestCase("nextPhaseButton", "Switch Phase Button", false)]
        public void TutorialTargetsRejectSameCanvasImpostorsAndDuplicateNames(string field, string name, bool replaceReference)
        {
            UATutorialSceneBuilderTests.Build();
            GameObject[] roots = UATutorialSceneBuilderTests.Open(CardContentBuildSceneOrder.BattleScenePath);
            var resolver = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialTargetResolver>(true)).Single();
            Assert.That(new SerializedObject(resolver).FindProperty(field), Is.Not.Null, field);
            var fake = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            fake.transform.SetParent(resolver.transform.parent, false);
            fake.transform.SetAsFirstSibling();
            if (replaceReference) SetReference(resolver, field, fake.transform);
            Assert.That(Assert.Throws<TargetInvocationException>(() =>
                VerifierMethod("ValidateTutorialBattleRoots").Invoke(null, new object[] { roots })).InnerException,
                Is.TypeOf<InvalidOperationException>());
        }

        [TestCase("localLife")]
        [TestCase("handArea")]
        [TestCase("actionPoints")]
        public void TutorialVerifierRejectsMissingBoardTourTarget(string field)
        {
            UATutorialSceneBuilderTests.Build();
            GameObject[] roots = UATutorialSceneBuilderTests.Open(CardContentBuildSceneOrder.BattleScenePath);
            var resolver = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialTargetResolver>(true)).Single();
            Assert.That(new SerializedObject(resolver).FindProperty(field), Is.Not.Null, field);
            SetReference(resolver, field, null);
            Assert.That(Assert.Throws<TargetInvocationException>(() =>
                VerifierMethod("ValidateTutorialBattleRoots").Invoke(null, new object[] { roots })).InnerException,
                Is.TypeOf<InvalidOperationException>());
        }

        [TestCase("disabled blocker")]
        [TestCase("coach decoration")]
        [TestCase("overlay decoration")]
        public void TutorialRaycastGateRejectsDisabledBlockersAndAdditionalInterceptors(string fault)
        {
            UATutorialSceneBuilderTests.Build();
            GameObject[] roots = UATutorialSceneBuilderTests.Open(CardContentBuildSceneOrder.BattleScenePath);
            var overlay = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            if (fault == "disabled blocker")
            {
                var state = new SerializedObject(overlay.GetComponent<UATutorialSpotlight>());
                ((RectTransform)state.FindProperty("blockers").GetArrayElementAtIndex(0).objectReferenceValue).GetComponent<Image>().enabled = false;
            }
            else if (fault == "coach decoration")
            {
                var decoration = new GameObject("Extra decoration", typeof(RectTransform), typeof(Image));
                decoration.transform.SetParent((RectTransform)new SerializedObject(overlay).FindProperty("coach").objectReferenceValue, false);
                decoration.GetComponent<Image>().raycastTarget = true;
            }
            else overlay.gameObject.AddComponent<Image>().raycastTarget = true;
            Assert.That(Assert.Throws<TargetInvocationException>(() =>
                VerifierMethod("ValidateTutorialBattleRoots").Invoke(null, new object[] { roots })).InnerException,
                Is.TypeOf<InvalidOperationException>());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TutorialRaycastGateAcceptsButtonTargetGraphicOnRootOrChild(bool childGraphic)
        {
            UATutorialSceneBuilderTests.Build();
            GameObject[] roots = UATutorialSceneBuilderTests.Open(CardContentBuildSceneOrder.BattleScenePath);
            var overlay = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            Button button = overlay.ContinueButtonRect.GetComponent<Button>();
            if (childGraphic)
            {
                button.GetComponent<Image>().raycastTarget = false;
                var visual = new GameObject("Button visual", typeof(RectTransform), typeof(Image));
                visual.transform.SetParent(button.transform, false);
                button.targetGraphic = visual.GetComponent<Image>();
                button.targetGraphic.raycastTarget = true;
            }
            Assert.DoesNotThrow(() => VerifierMethod("ValidateTutorialBattleRoots").Invoke(null, new object[] { roots }));
        }

        [TearDown]
        public void TearDown()
        {
            if (restrictionDatabaseObject != null)
            {
                UnityEngine.Object.DestroyImmediate(restrictionDatabaseObject);
            }
        }

        [Test]
        public void PublicStaticVerifyEntryPointIsDiscoverable()
        {
            Type verifier = Type.GetType(VerifierTypeName, false);

            Assert.That(verifier, Is.Not.Null,
                "Task 16 requires the Editor build verifier type.");
            MethodInfo verify = verifier.GetMethod("Verify",
                BindingFlags.Public | BindingFlags.Static);
            Assert.That(verify, Is.Not.Null);
            Assert.That(verify.ReturnType, Is.EqualTo(typeof(void)));
            Assert.That(verify.GetParameters(), Is.Empty);
        }

        [Test]
        public void OfficialSnapshotLoadsExpectedLimitsAndReleasedCard()
        {
            TextAsset json = Resources.Load<TextAsset>(
                "UA-Rules/card_usage_restrictions_jp");
            CardUsageRestrictionPolicy policy =
                EvaRedDeckLoader.LoadRestrictions(json);

            Assert.That(policy.GetMaxCopies("UA44BT/EVA-1-051"),
                Is.EqualTo(1));
            Assert.That(policy.GetMaxCopies("UA44BT/EVA-1-041"),
                Is.EqualTo(2));
            Assert.That(policy.GetMaxCopies("EX08BT/SAO-2-029"),
                Is.EqualTo(4));
        }

        [Test]
        public void DuplicateRestrictionCardNumberIsRejected()
        {
            var json = new TextAsset(
                "{\"rulesetId\":\"JP-test\",\"sourceUrl\":\"https://www.unionarena-tcg.com/jp/rules/limited.php\",\"verifiedAt\":\"2026-09-16\",\"entries\":[" +
                "{\"cardNumber\":\"UA44BT/EVA-1-051\",\"cardName\":\"A\",\"maxCopies\":1}," +
                "{\"cardNumber\":\"UA44BT/EVA-1-051★\",\"cardName\":\"B\",\"maxCopies\":1}]}" );

            Assert.Throws<FormatException>(() =>
                EvaRedDeckLoader.LoadRestrictions(json));
        }

        [Test]
        public void ProductionRestrictionSnapshotPassesStrictVerification()
        {
            TextAsset snapshot = Resources.Load<TextAsset>(
                "UA-Rules/card_usage_restrictions_jp");

            Assert.That(snapshot, Is.Not.Null);
            Assert.DoesNotThrow(() => EvaRedDeckLoader.LoadRestrictions(
                snapshot));
        }

        [TestCase("{\"rulesetId\":\"\",\"sourceUrl\":\"https://www.unionarena-tcg.com/jp/rules/limited.php\",\"verifiedAt\":\"2026-09-16\",\"entries\":[]}")]
        [TestCase("{\"rulesetId\":\"JP-test\",\"sourceUrl\":\"\",\"verifiedAt\":\"2026-09-16\",\"entries\":[]}")]
        [TestCase("{\"rulesetId\":\"JP-test\",\"sourceUrl\":\"https://www.unionarena-tcg.com/jp/rules/limited.php\",\"verifiedAt\":\"not-a-date\",\"entries\":[]}")]
        public void InvalidSnapshotMetadataIsRejected(string rawJson)
        {
            Assert.Throws<FormatException>(() =>
                EvaRedDeckLoader.LoadRestrictions(new TextAsset(rawJson)));
        }

        [TestCase("UA44BT/EVA-1-051U", "UA44BT/EVA-1-051", 1)]
        [TestCase("UA44BT/EVA-1-063U", "UA44BT/EVA-1-063", 1)]
        [TestCase("UA44BT/EVA-1-004R", "UA44BT/EVA-1-004", 1)]
        [TestCase("UA44BT/EVA-1-041R", "UA44BT/EVA-1-041", 2)]
        [TestCase("UA01BT/CGH-1-083R", "UA01BT/CGH-1-083", 1)]
        [TestCase("UA34BT/CGD-1-070R", "UA34BT/CGD-1-070", 1)]
        [TestCase("EX08BT/SAO-2-029C", "EX08BT/SAO-2-029", 4)]
        public void TryLoadUsesSnapshotLimitForProductionRaritySuffix(
            string cardId, string expectedNumber, int expectedLimit)
        {
            bool loaded = EvaRedDeckLoader.TryLoad(
                Enumerable.Repeat(cardId, 50).ToArray(),
                CreateRestrictionDatabase(), LoadProductionRestrictions(),
                out EvaRedDeckDefinition deck,
                out DeckValidationResult validation);

            Assert.That(loaded, Is.False);
            Assert.That(deck, Is.Null);
            DeckRestrictionViolation violation = validation
                .RestrictionViolations.Single();
            Assert.That(violation.CardNumber, Is.EqualTo(expectedNumber));
            Assert.That(violation.ActualCopies, Is.EqualTo(50));
            Assert.That(violation.MaxCopies, Is.EqualTo(expectedLimit));
        }

        [Test]
        public void TryLoadGroupsRarityAndStarParallelUnderOfficialNumber()
        {
            string[] cardIds = Enumerable.Repeat("UA44BT/EVA-1-004R", 25)
                .Concat(Enumerable.Repeat("UA44BT/EVA-1-004R★", 25))
                .ToArray();

            EvaRedDeckLoader.TryLoad(cardIds, CreateRestrictionDatabase(),
                LoadProductionRestrictions(), out _,
                out DeckValidationResult validation);

            DeckRestrictionViolation violation = validation
                .RestrictionViolations.Single();
            Assert.That(violation.CardNumber,
                Is.EqualTo("UA44BT/EVA-1-004"));
            Assert.That(violation.ActualCopies, Is.EqualTo(50));
            Assert.That(violation.MaxCopies, Is.EqualTo(1));
        }

        [Test]
        public void WrongUnityVersionFailsClosed()
        {
            AssertFailure("ValidateUnityVersion",
                new object[] { "6000.3.8f1" }, "6000.3.9f1");
            AssertPass("ValidateUnityVersion",
                new object[] { "6000.3.9f1" });
        }

        [Test]
        public void WrongManifestOrResolvedPackageFailsClosed()
        {
            Dictionary<string, string> expected = ExpectedPackages();
            var wrongManifest = new Dictionary<string, string>(expected)
            {
                ["com.unity.transport"] = "2.5.0"
            };

            AssertFailure("ValidatePackageVersions",
                new object[] { wrongManifest, expected },
                "com.unity.transport");
            AssertFailure("ValidatePackageVersions",
                new object[] { expected, wrongManifest },
                "com.unity.transport");
            AssertPass("ValidatePackageVersions",
                new object[] { expected, expected });
        }

        [Test]
        public void WrongMultiplayerServicesVersionFailsClosed()
        {
            Dictionary<string, string> expected = ExpectedPackages();
            var wrong = new Dictionary<string, string>(expected)
            {
                ["com.unity.services.multiplayer"] = "2.4.0"
            };

            AssertFailure("ValidatePackageVersions",
                new object[] { wrong, expected }, "2.4.1");
            AssertFailure("ValidatePackageVersions",
                new object[] { expected, wrong }, "2.4.1");
        }

        [Test]
        public void OnlinePlatformAdapterImplementsContract()
        {
            Type adapter = Type.GetType(
                "FYP.UA.Networking.UgsOnlinePlatformAdapter, FYP.UA.Online",
                false);

            Assert.That(adapter, Is.Not.Null);
            Assert.That(typeof(FYP.UA.Networking.IUAOnlinePlatform)
                .IsAssignableFrom(adapter), Is.True);
        }

        [Test]
        public async Task QueryRoomsDoesNotSendUnsupportedMaxPlayersFilter()
        {
            IMultiplayerService previous = MultiplayerService.Instance;
            var service = DispatchProxy.Create<IMultiplayerService, JoinRaceServiceProxy>();
            var proxy = (JoinRaceServiceProxy)service;
            proxy.Rooms = new List<ISessionInfo>();
            MultiplayerService.Instance = service;
            try
            {
                var adapter = new UgsOnlinePlatformAdapter();
                var compatibility = new UAOnlineCompatibility("1", 1, "rules", "cards");

                await adapter.QueryRoomsAsync(compatibility, CancellationToken.None);

                Assert.That(proxy.Options.FilterOptions.Any(filter =>
                    filter.Field == FilterField.MaxPlayers), Is.False);
            }
            finally { MultiplayerService.Instance = previous; }
        }

        [Test]
        public async Task QueryRoomsFiltersNonTwoPlayerSessionsLocally()
        {
            IMultiplayerService previous = MultiplayerService.Instance;
            var service = DispatchProxy.Create<IMultiplayerService, JoinRaceServiceProxy>();
            var proxy = (JoinRaceServiceProxy)service;
            proxy.Rooms = new List<ISessionInfo>
            {
                new JoinRaceRoomInfo
                {
                    Id = "two-player", MaxPlayers = 2, AvailableSlots = 1,
                    Status = "WaitingForPlayer"
                },
                new JoinRaceRoomInfo
                {
                    Id = "four-player", MaxPlayers = 4, AvailableSlots = 3,
                    Status = "WaitingForPlayer"
                }
            };
            MultiplayerService.Instance = service;
            try
            {
                var adapter = new UgsOnlinePlatformAdapter();
                var compatibility = new UAOnlineCompatibility("1", 1, "rules", "cards");

                IReadOnlyList<UAOnlineRoomInfo> rooms = await adapter.QueryRoomsAsync(
                    compatibility, CancellationToken.None);

                Assert.That(rooms.Select(room => room.Id),
                    Is.EqualTo(new[] { "two-player" }));
            }
            finally { MultiplayerService.Instance = previous; }
        }

        [Test]
        [TestCase(0, "WaitingForPlayer", true, UAOnlineErrorCode.RoomFull)]
        [TestCase(1, "Closing", true, UAOnlineErrorCode.RoomClosed)]
        [TestCase(1, "WaitingForPlayer", false, UAOnlineErrorCode.RoomClosed)]
        public async Task UnknownJoinFailureRechecksPublicRoomBeforeMappingError(
            int slots, string status, bool exists, UAOnlineErrorCode expected)
        {
            IMultiplayerService previous = MultiplayerService.Instance;
            var service = DispatchProxy.Create<IMultiplayerService, JoinRaceServiceProxy>();
            var proxy = (JoinRaceServiceProxy)service;
            proxy.Rooms = exists ? new List<ISessionInfo>
            { new JoinRaceRoomInfo { AvailableSlots = slots, Status = status } } :
                new List<ISessionInfo>();
            MultiplayerService.Instance = service;
            try
            {
                var adapter = new UgsOnlinePlatformAdapter();
                var compatibility = new UAOnlineCompatibility("1", 1, "rules", "cards");
                using var online = new UAOnlineSession(new JoinRacePlatform(adapter, compatibility),
                    compatibility, _ => throw new AssertionException("失败加入不应附着"));
                await online.InitializeAsync("Player");
                await online.RefreshRoomsAsync();
                UAOnlineException error = Assert.ThrowsAsync<UAOnlineException>(() =>
                    online.JoinRoomAsync("room", new EvaRedDeckDefinition(new[] { "card" },
                        new Dictionary<string, CardDefinition>(), "hash")));
                Assert.That(error.Code, Is.EqualTo(expected));
                Assert.That(error.Message, Is.EqualTo(expected == UAOnlineErrorCode.RoomFull ?
                    "The room is full" : "The room is closed"));
                Assert.That(proxy.QueryCalls, Is.EqualTo(1));
                Assert.That(proxy.Options.FilterOptions.Any(filter =>
                    filter.Field == FilterField.AvailableSlots ||
                    filter.Field == FilterField.StringIndex2), Is.False,
                    "重新核实必须能看见满员或已经改变状态的房间");
                Assert.That(adapter.HasActiveSession, Is.False);
                Assert.That(online.State, Is.EqualTo(UAOnlineSessionState.Browsing));
                Assert.That(online.RoomSession, Is.Null);
            }
            finally { MultiplayerService.Instance = previous; }
        }

        private sealed class JoinRacePlatform : IUAOnlinePlatform
        {
            private readonly UgsOnlinePlatformAdapter adapter;
            private readonly UAOnlineRoomInfo listedRoom;
            public JoinRacePlatform(UgsOnlinePlatformAdapter adapter, UAOnlineCompatibility compatibility)
            {
                this.adapter = adapter;
                listedRoom = new UAOnlineRoomInfo("room", "Room", "Host", 1, 2,
                    UAOnlineRoomStatus.WaitingForPlayer, "Automatic (QoS)", compatibility, DateTimeOffset.UtcNow);
            }
            public event Action<IReadOnlyList<string>> ActivePlayerNamesChanged { add { } remove { } }
            public bool HasActiveSession => adapter.HasActiveSession;
            public bool IsHost => adapter.IsHost;
            public string ActiveSessionId => adapter.ActiveSessionId;
            public Task InitializeAsync(string environment, string name, CancellationToken token) => Task.CompletedTask;
            public Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(UAOnlineCompatibility compatibility,
                CancellationToken token) => Task.FromResult<IReadOnlyList<UAOnlineRoomInfo>>(new[] { listedRoom });
            public Task<UAOnlineMembership> JoinRoomAsync(string id, string name,
                UAOnlineCompatibility compatibility, CancellationToken token) => adapter.JoinRoomAsync(id, name, compatibility, token);
            public Task<UAOnlineMembership> CreateRoomAsync(string name, string player,
                UAOnlineCompatibility compatibility, CancellationToken token) => throw new NotSupportedException();
            public Task<UAOnlineMembership> ReconnectAsync(string id, CancellationToken token) => throw new NotSupportedException();
            public Task UpdateHostRoomAsync(UAOnlineRoomStatus status, bool locked, CancellationToken token) => throw new NotSupportedException();
            public Task LeaveAsync(CancellationToken token) => adapter.LeaveAsync(token);
        }

        public class JoinRaceServiceProxy : DispatchProxy
        {
            public List<ISessionInfo> Rooms;
            public int QueryCalls;
            public QuerySessionsOptions Options;
            protected override object Invoke(MethodInfo method, object[] args)
            {
                if (method.Name == "JoinSessionByIdAsync")
                    return Task.FromException<ISession>(new SessionException(
                        "synthetic SDK details", SessionError.Unknown, null));
                if (method.Name == "QuerySessionsAsync")
                {
                    QueryCalls++;
                    Options = (QuerySessionsOptions)args[0];
                    var result = (QuerySessionsResults)typeof(QuerySessionsResults)
                        .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
                        .Single().Invoke(new object[] { Rooms, null, Options, null, null });
                    return Task.FromResult(result);
                }
                throw new InvalidOperationException("Unexpected service call: " + method.Name);
            }
        }

        private sealed class JoinRaceRoomInfo : ISessionInfo
        {
            public string Name => "Room";
            public string Id { get; set; } = "room";
            public string Upid => "project";
            public string HostId => "host";
            public int AvailableSlots { get; set; }
            public int MaxPlayers { get; set; } = 2;
            public bool IsLocked => false;
            public bool HasPassword => false;
            public DateTime LastUpdated => DateTime.UnixEpoch;
            public DateTime Created => DateTime.UnixEpoch;
            public string Status;
            public IReadOnlyDictionary<string, SessionProperty> Properties =>
                new Dictionary<string, SessionProperty>
                { ["status"] = new SessionProperty(Status) };
        }

        [Test]
        public async Task FailedOnlineLeaveKeepsSessionForOneCleanRetry()
        {
            ISession session = DispatchProxy.Create<ISession,
                RetryableSessionProxy>();
            var proxy = (RetryableSessionProxy)session;
            var adapter = new FYP.UA.Networking.UgsOnlinePlatformAdapter();
            typeof(FYP.UA.Networking.UgsOnlinePlatformAdapter)
                .GetMethod("SetActiveSession", BindingFlags.Instance |
                    BindingFlags.NonPublic)
                .Invoke(adapter, new object[] { session, null,
                    default(DateTimeOffset) });

            FYP.UA.Networking.UAOnlineException error = Assert.ThrowsAsync<
                FYP.UA.Networking.UAOnlineException>(async () =>
                    await adapter.LeaveAsync(CancellationToken.None));
            Assert.That(error.Code, Is.EqualTo(
                FYP.UA.Networking.UAOnlineErrorCode.ServiceUnavailable));
            Assert.That(error.Message, Does.Not.Contain("secret"));
            Assert.That(adapter.HasActiveSession, Is.True);
            Assert.That(adapter.ActiveSessionId, Is.EqualTo("room"));
            Assert.That(proxy.RemovedHandlers, Is.EqualTo(3));

            await adapter.LeaveAsync(CancellationToken.None);

            Assert.That(proxy.LeaveCalls, Is.EqualTo(2));
            Assert.That(proxy.AddedHandlers, Is.EqualTo(3));
            Assert.That(proxy.RemovedHandlers, Is.EqualTo(3));
            Assert.That(adapter.HasActiveSession, Is.False);
        }

        public class RetryableSessionProxy : DispatchProxy
        {
            public int LeaveCalls;
            public int AddedHandlers;
            public int RemovedHandlers;

            protected override object Invoke(MethodInfo method, object[] args)
            {
                switch (method.Name)
                {
                    case "get_Players": return Array.Empty<IReadOnlyPlayer>();
                    case "get_IsHost": return false;
                    case "get_Id": return "room";
                    case "LeaveAsync":
                        LeaveCalls++;
                        return LeaveCalls == 1 ? Task.FromException(
                            new InvalidOperationException("secret")) :
                            Task.CompletedTask;
                    case "add_PlayerJoined":
                    case "add_PlayerHasLeft":
                    case "add_PlayerPropertiesChanged":
                        AddedHandlers++;
                        return null;
                    case "remove_PlayerJoined":
                    case "remove_PlayerHasLeft":
                    case "remove_PlayerPropertiesChanged":
                        RemovedHandlers++;
                        return null;
                    default:
                        throw new InvalidOperationException(
                            "Unexpected ISession call: " + method.Name);
                }
            }
        }

        [Test]
        public void WrongBuildSceneOrderFailsClosed()
        {
            string[] expected = ExpectedScenes();
            string[] wrong = { expected[1], expected[0], expected[2] };

            AssertFailure("ValidateBuildScenePaths",
                new object[] { wrong }, "exact enabled order");
            AssertPass("ValidateBuildScenePaths",
                new object[] { expected });
        }

        [Test]
        public void MissingOrDuplicateRequiredComponentFailsClosed()
        {
            var correct = new Dictionary<string, int>
            {
                ["NetworkManager"] = 1,
                ["UnityTransport"] = 1,
                ["UANetworkBootstrapRuntimeOwner"] = 1,
                ["Canvas"] = 1,
                ["EventSystem"] = 1
            };
            var missing = new Dictionary<string, int>(correct)
            {
                ["UnityTransport"] = 0
            };
            var duplicate = new Dictionary<string, int>(correct)
            {
                ["Canvas"] = 2
            };

            AssertFailure("ValidateRequiredComponentCounts",
                new object[] { missing, "Bootstrap" }, "UnityTransport");
            AssertFailure("ValidateRequiredComponentCounts",
                new object[] { duplicate, "Bootstrap" }, "Canvas");
            AssertPass("ValidateRequiredComponentCounts",
                new object[] { correct, "Bootstrap" });
        }

        [Test]
        public void MissingSerializedReferenceFailsClosed()
        {
            var correct = new Dictionary<string, bool>
            {
                ["presenter.inputAdapter"] = true,
                ["presenter.effectSessionPresenter"] = true,
                ["effect.inputAdapter"] = true
            };
            var missing = new Dictionary<string, bool>(correct)
            {
                ["effect.inputAdapter"] = false
            };

            AssertFailure("ValidateSerializedReferences",
                new object[] { missing, "Battle" }, "effect.inputAdapter");
            AssertPass("ValidateSerializedReferences",
                new object[] { correct, "Battle" });
        }

        [Test]
        public void WrongDeckCountOrExactRuleCoverageFailsClosed()
        {
            string[] definitions = Enumerable.Range(0, 14)
                .Select(index => "card-" + index).ToArray();

            AssertFailure("ValidateDeckAndRuleCoverage",
                new object[] { 49, definitions, definitions },
                "50 cards");
            AssertFailure("ValidateDeckAndRuleCoverage",
                new object[] { 50, definitions,
                    definitions.Take(13).ToArray() },
                "card-13");
            AssertPass("ValidateDeckAndRuleCoverage",
                new object[] { 50, definitions, definitions });
        }

        [Test]
        public void AnyPrivacyViolationFailsClosed()
        {
            AssertFailure("ValidatePrivacyViolationCounts",
                new object[] { new[] { 0, 1, 0, 0 } },
                "privacy violation");
            AssertPass("ValidatePrivacyViolationCounts",
                new object[] { new[] { 0, 0, 0, 0 } });
        }

        [Test]
        public void ForbiddenWireObjectAndPublicRawBytesFailClosed()
        {
            AssertFailure("ValidateWireSurface",
                new object[] { new[] { typeof(ForbiddenObjectWire) } },
                "System.Object");
            AssertFailure("ValidatePublicNetworkSurface",
                new object[] { new[] { typeof(ForbiddenPublicBytes) } },
                "Byte[]");
            AssertPass("ValidateWireSurface",
                new object[] { new[] { typeof(SafeWire) } });
        }

        [Test]
        public void OnlyRoomDeckSubmissionMayExposeCardIds()
        {
            AssertPass("ValidateWireSurface", new object[]
            {
                new[] { typeof(FYP.UA.Networking.UANetworkCoordinator)
                    .Assembly.GetType("FYP.UA.Networking.UARoomMessage", true) }
            });
            AssertFailure("ValidateWireSurface", new object[]
            {
                new[] { typeof(ForbiddenCardIdsWire) }
            }, "full deck identity");
        }

        [Test]
        public void PublicNgoClientIdSeamFailsClosed()
        {
            AssertFailure("ValidatePublicNetworkSurface",
                new object[] { new[] { typeof(ForbiddenPublicClientId) } },
                "ClientId");
        }

        [Test]
        public void HostPersistedRawReconnectTokenFailsClosed()
        {
            AssertFailure("ValidateReconnectPersistence",
                new object[] { typeof(ForbiddenPersistedReconnectToken) },
                "reconnectToken");
            AssertPass("ValidateReconnectPersistence",
                new object[] { typeof(SafeReconnectPersistence) });
        }

        [Test]
        public void MissingCommandOrDiscriminatorFailsClosed()
        {
            string[] commands = Enumerable.Range(1, 25)
                .Select(index => "Command" + index).ToArray();
            string[] missing = commands.Take(24).ToArray();

            AssertFailure("ValidateCommandCoverage",
                new object[] { commands, missing }, "Command25");
            AssertFailure("ValidateCommandCoverage",
                new object[] { missing, commands }, "Command25");
            AssertFailure("ValidateCommandCoverage",
                new object[] { missing, missing }, "25 entries");
            AssertPass("ValidateCommandCoverage",
                new object[] { commands, commands });
        }

        [Test]
        public void WrongProtocolVersionPayloadOrStrictTestDiscoveryFailsClosed()
        {
            string[] requiredTests =
            {
                "RoomCodecRejectsEveryAmbiguousOrUnsupportedWireShape",
                "ReconnectCodecRejectsMalformedShapeMatrixForEveryKind",
                "MalformedMissingInvalidTrailingAndOversizedCommandsReject",
                "SnapshotRejectsTrailingOversizedAndInvalidViewerInput",
                "EverySupportedCommandRoundTrips",
                "AllowedInjectedSocketSeamCompletesFaultedLanMatch",
                "RealNgoHostDropDuringMatchEndsClientWithoutMigration"
            };

            AssertFailure("ValidateProtocolContract",
                new object[] { 2, 1, 256 * 1024, requiredTests },
                "Room codec version");
            AssertFailure("ValidateProtocolContract",
                new object[] { 1, 1, 128, requiredTests },
                "maximum payload");
            AssertFailure("ValidateProtocolContract",
                new object[] { 1, 1, 256 * 1024,
                    requiredTests.Take(3).ToArray() },
                requiredTests[3]);
            AssertPass("ValidateProtocolContract",
                new object[] { 1, 1, 256 * 1024, requiredTests });
        }

        [Test]
        public void MissingVerifierFailureProofFailsClosed()
        {
            string[] required = RequiredVerifierTests();

            AssertFailure("ValidateVerifierTestDiscovery",
                new object[] { required.Take(required.Length - 1).ToArray() },
                required.Last());
            AssertPass("ValidateVerifierTestDiscovery",
                new object[] { required });
        }

        [Test]
        public void CommentedFakeDoesNotSatisfyAssemblyTestDiscovery()
        {
            MethodInfo method = VerifierMethod("DiscoverAttributedTestNames");

            var discovered = (string[])method.Invoke(null, new object[]
            {
                new[] { typeof(UANetworkBuildVerifierTests).Assembly },
                new[]
                {
                    "CommentedOutFakeVerifierProof",
                    nameof(CommentedFakeDoesNotSatisfyAssemblyTestDiscovery)
                }
            });

            Assert.That(discovered,
                Is.EqualTo(new[]
                {
                    nameof(CommentedFakeDoesNotSatisfyAssemblyTestDiscovery)
                }));
        }

        [Test]
        public void ParameterizedTestCaseIsDiscoverable()
        {
            string[] discovered = (string[])VerifierMethod(
                "DiscoverAttributedTestNames").Invoke(null, new object[]
            {
                new[] { typeof(UANetworkBuildVerifierTests).Assembly },
                new[] { nameof(InvalidSnapshotMetadataIsRejected) }
            });

            Assert.That(discovered,
                Does.Contain(nameof(InvalidSnapshotMetadataIsRejected)));
        }

        // [Test] public void CommentedOutFakeVerifierProof() { }

        [Test]
        public void ActualCollectorIncludesMatchCorePublicSnapshotGraph()
        {
            Type[] collected = (Type[])VerifierMethod(
                "CollectPublicSurfaceTypes").Invoke(null, null);

            Assert.That(collected, Does.Contain(typeof(
                FYP.UA.MatchCore.PlayerSnapshot)));
            Assert.That(collected, Does.Contain(typeof(
                FYP.UA.MatchCore.CardSnapshot)));
        }

        [Test]
        public void ExecutedCommandRoundTripCorpusCoversEveryConcreteCommand()
        {
            MethodInfo method = VerifierMethod(
                "ValidateExecutedCommandRoundTripEvidence");

            AssertFailure("ValidateExecutedCommandRoundTripEvidence",
                new object[] { 25, 24, 24 }, "executed");
            AssertFailure("ValidateExecutedCommandRoundTripEvidence",
                new object[] { 24, 24, 24 }, "25 concrete commands");
            Assert.DoesNotThrow(() => method.Invoke(null,
                new object[] { 25, 25, 25 }));
        }

        [Test]
        public void BattleSceneVerifierAcceptsAuthoredPositionsWithoutRelativeLayout()
        {
            Assert.DoesNotThrow(() =>
                VerifierMethod("ValidateBattleScene").Invoke(null, null));
        }

        [TestCase("missing panel", "collapsible")]
        [TestCase("duplicate inspector", "inspector")]
        [TestCase("presenter provider", "inspector")]
        [TestCase("zone provider", "inspector")]
        [TestCase("shared modal", "inspector")]
        [TestCase("inspector input", "inspector")]
        [TestCase("inspector selection", "inspector")]
        [TestCase("inspector collapsible", "inspector")]
        [TestCase("inspector collapse button", "inspector")]
        [TestCase("inspector status bar", "inspector")]
        [TestCase("hud collapsible", "collapsible")]
        [TestCase("missing content", "content")]
        [TestCase("missing backdrop", "backdrop")]
        [TestCase("wrong backdrop", "backdrop")]
        public void InvalidBattlePanelWiringFailsClosed(string fault, string reason)
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            var scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            MethodInfo validate = VerifierMethod("ValidateCollapsibleBattlePanels");
            Assert.DoesNotThrow(() => validate.Invoke(null, new object[] { roots }));
            try
            {
                UAReadOnlyCardInspector inspector = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAReadOnlyCardInspector>(true)).Single();
                UACollapsiblePanel panel = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UACollapsiblePanel>(true)).First();
                UABattlePresenter presenter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
                switch (fault)
                {
                    case "missing panel":
                        UnityEngine.Object.DestroyImmediate(panel);
                        break;
                    case "duplicate inspector":
                        UnityEngine.Object.Instantiate(inspector.gameObject, inspector.transform.parent);
                        break;
                    case "presenter provider":
                        SetReference(presenter, "readOnlyInspectorProvider", null);
                        break;
                    case "zone provider":
                        SetReference(roots.SelectMany(root => root.GetComponentsInChildren<
                            UAAuthoritativeZonePanelUI>(true)).First(), "readOnlyInspectorProvider", null);
                        break;
                    case "shared modal":
                        SetReference(inspector, "viewerModal", roots.SelectMany(root =>
                            root.GetComponentsInChildren<UACardSelectionModalUI>(true))
                            .Single(modal => !modal.transform.IsChildOf(inspector.transform)));
                        break;
                    case "inspector input":
                        inspector.gameObject.AddComponent<UAInputCommandAdapter>();
                        break;
                    case "inspector selection":
                        inspector.gameObject.AddComponent<UAAuthoritativeSelectionViewAdapter>();
                        break;
                    case "inspector collapsible":
                        inspector.gameObject.AddComponent<UACollapsiblePanel>();
                        break;
                    case "inspector collapse button":
                        new GameObject("Collapse Button").transform
                            .SetParent(inspector.transform);
                        break;
                    case "inspector status bar":
                        new GameObject("Collapsed Status Bar").transform
                            .SetParent(inspector.transform);
                        break;
                    case "hud collapsible":
                        roots.SelectMany(root => root.GetComponentsInChildren<UABattleInfoUI>(true))
                            .Single().energyText.gameObject.AddComponent<UACollapsiblePanel>();
                        break;
                    case "missing content":
                        SetReference(panel, "fullContent", null);
                        break;
                    case "missing backdrop":
                        SetReference(panel, "backdrop", null);
                        break;
                    case "wrong backdrop":
                        SetReference(panel, "backdrop", panel.transform
                            .Find("MainFrame").GetComponent<Image>());
                        break;
                }
                AssertFailure("ValidateCollapsibleBattlePanels", new object[] { roots }, reason);
            }
            finally
            {
                EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath,
                    OpenSceneMode.Single);
            }
        }

        [TestCase("missing presenter reference")]
        [TestCase("duplicate dialog")]
        [TestCase("wrong backdrop")]
        [TestCase("wrong collapse caption")]
        [TestCase("active at rest")]
        [TestCase("not last sibling")]
        public void InvalidMatchResultWiringFailsClosed(string fault)
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            var scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath,
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            MethodInfo validate = VerifierMethod(
                "ValidateCollapsibleBattlePanels");
            Assert.DoesNotThrow(() => validate.Invoke(null,
                new object[] { roots }));
            try
            {
                UAMatchResultDialog result = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAMatchResultDialog>(true))
                    .Single();
                UABattlePresenter presenter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattlePresenter>(true))
                    .Single();
                switch (fault)
                {
                    case "missing presenter reference":
                        SetReference(presenter, "matchResultDialog", null);
                        break;
                    case "duplicate dialog":
                        UnityEngine.Object.Instantiate(result.gameObject,
                            result.transform.parent);
                        break;
                    case "wrong backdrop":
                        SetReference(result, "backdrop", result.transform
                            .Find("MainFrame").GetComponent<Image>());
                        break;
                    case "wrong collapse caption":
                        result.transform.Find("MainFrame/Collapse Button")
                            .GetComponentInChildren<TMP_Text>(true).text =
                            "Minimize";
                        break;
                    case "active at rest":
                        result.gameObject.SetActive(true);
                        break;
                    case "not last sibling":
                        result.transform.SetSiblingIndex(0);
                        break;
                }
                AssertFailure("ValidateCollapsibleBattlePanels",
                    new object[] { roots }, "match result");
            }
            finally
            {
                EditorSceneManager.OpenScene(
                    CardContentBuildSceneOrder.BattleScenePath,
                    OpenSceneMode.Single);
            }
        }

        private static void SetReference(UnityEngine.Object target, string name,
            UnityEngine.Object value)
        {
            var state = new SerializedObject(target);
            state.FindProperty(name).objectReferenceValue = value;
            state.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void CurrentProjectPassesEveryCollectedInvariant()
        {
            MethodInfo verifyProject = VerifierMethod("VerifyProject");

            Assert.DoesNotThrow(() => verifyProject.Invoke(null, null));
        }

        private static Dictionary<string, string> ExpectedPackages()
        {
            return new Dictionary<string, string>
            {
                ["com.unity.netcode.gameobjects"] = "2.7.0",
                ["com.unity.services.multiplayer"] = "2.4.1",
                ["com.unity.transport"] = "2.7.4",
                ["com.unity.multiplayer.playmode"] = "1.6.3",
                ["com.unity.multiplayer.tools"] = "2.2.6"
            };
        }

        private UACardDatabase CreateRestrictionDatabase()
        {
            restrictionDatabaseObject = new GameObject(
                "UA restriction test database");
            var database = restrictionDatabaseObject.AddComponent<
                UACardDatabase>();
            typeof(UACardDatabase).GetMethod("Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(database, null);
            Assert.That(database.Templates, Is.Not.Empty);
            return database;
        }

        private static CardUsageRestrictionPolicy LoadProductionRestrictions()
        {
            return EvaRedDeckLoader.LoadRestrictions(
                Resources.Load<TextAsset>(
                    "UA-Rules/card_usage_restrictions_jp"));
        }

        private static string[] ExpectedScenes()
        {
            return new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Settings.unity",
                "Assets/Scenes/UA/UA Tutorial Bootstrap.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            };
        }

        private static string[] RequiredVerifierTests()
        {
            return new[]
            {
                "OfficialSnapshotLoadsExpectedLimitsAndReleasedCard",
                "DuplicateRestrictionCardNumberIsRejected",
                "ProductionRestrictionSnapshotPassesStrictVerification",
                "InvalidSnapshotMetadataIsRejected",
                "WrongUnityVersionFailsClosed",
                "WrongManifestOrResolvedPackageFailsClosed",
                "WrongMultiplayerServicesVersionFailsClosed",
                "OnlinePlatformAdapterImplementsContract",
                "WrongBuildSceneOrderFailsClosed",
                "MissingOrDuplicateRequiredComponentFailsClosed",
                "MissingSerializedReferenceFailsClosed",
                "WrongDeckCountOrExactRuleCoverageFailsClosed",
                "AnyPrivacyViolationFailsClosed",
                "ForbiddenWireObjectAndPublicRawBytesFailClosed",
                "PublicNgoClientIdSeamFailsClosed",
                "HostPersistedRawReconnectTokenFailsClosed",
                "MissingCommandOrDiscriminatorFailsClosed",
                "WrongProtocolVersionPayloadOrStrictTestDiscoveryFailsClosed",
                "CommentedFakeDoesNotSatisfyAssemblyTestDiscovery",
                "ActualCollectorIncludesMatchCorePublicSnapshotGraph",
                "ExecutedCommandRoundTripCorpusCoversEveryConcreteCommand",
                "NameValidationRejectsEmptyRichTextAndControls",
                "RoomIsJoinableOnlyWhileCompatibleWaitingAndNotFull",
                "JoinRevalidatesAndCleansPartialMembershipOnAttachFailure",
                "MembershipOperationsSerializeAndLeaveIsIdempotent",
                "AcceptedDeckRefreshesReconnectGrantAfterLateHandlerAttach",
                "ClientDisconnectReconnectsSessionThenReattachesNgo",
                "OnlineLobbyContainsNoIpOrPortControls"
            };
        }

        private static void AssertPass(string methodName, object[] arguments)
        {
            MethodInfo method = VerifierMethod(methodName);
            Assert.DoesNotThrow(() => method.Invoke(null, arguments),
                methodName);
        }

        private static void AssertFailure(string methodName,
            object[] arguments, string expectedReason)
        {
            MethodInfo method = VerifierMethod(methodName);
            TargetInvocationException invocation = Assert.Throws<
                TargetInvocationException>(() =>
                    method.Invoke(null, arguments), methodName);
            Assert.That(invocation.InnerException,
                Is.TypeOf<InvalidOperationException>());
            Assert.That(invocation.InnerException.Message,
                Does.Contain(expectedReason).IgnoreCase);
        }

        private static MethodInfo VerifierMethod(string methodName)
        {
            Type verifier = Type.GetType(VerifierTypeName, true);
            MethodInfo method = verifier.GetMethod(methodName,
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null,
                "Missing verifier contract: " + methodName);
            return method;
        }

        public sealed class ForbiddenObjectWire
        {
            public object Payload;
        }

        public sealed class SafeWire
        {
            public int Version;
            public string Status;
        }

        public sealed class ForbiddenCardIdsWire
        {
            public string[] CardIds;
        }

        public sealed class ForbiddenPublicBytes
        {
            public byte[] Payload { get; set; }
        }

        [TestCase(typeof(ForbiddenOnlineToken), "Token")]
        [TestCase(typeof(ForbiddenOnlineRelay), "Relay")]
        [TestCase(typeof(ForbiddenOnlineIp), "Ip")]
        [TestCase(typeof(ForbiddenOnlinePort), "Port")]
        [TestCase(typeof(ForbiddenOnlinePortNumber), "portNumber")]
        [TestCase(typeof(ForbiddenOnlineTypedIp), "Address")]
        [TestCase(typeof(ForbiddenPublicBytes), "Byte[]")]
        public void PublicOnlineModelSecretsFailClosed(Type model, string reason)
        {
            AssertFailure("ValidatePublicOnlineModels", new object[] { new[] { model } }, reason);
        }

        [Test]
        public void ActualCollectorIncludesOnlinePublicModels()
        {
            Type[] collected = (Type[])VerifierMethod("CollectPublicOnlineModelTypes").Invoke(null, null);
            Assert.That(collected, Does.Contain(typeof(FYP.UA.Networking.UAOnlineRoomInfo)));
            Assert.That(collected, Does.Contain(typeof(FYP.UA.Networking.UAOnlineCompatibility)));
            AssertPass("ValidatePublicOnlineModels", new object[] { collected });
        }

        [TestCase("duplicate manager", "NetworkManager")]
        [TestCase("duplicate transport", "UnityTransport")]
        [TestCase("missing owner reference", "lobbyUI")]
        [TestCase("missing UI reference", "regionText")]
        [TestCase("active template", "template")]
        [TestCase("template in list", "template")]
        [TestCase("missing column", "Region")]
        [TestCase("address input", "IP")]
        [TestCase("missing overlay title", "creatingRoomTitleText")]
        [TestCase("wrong overlay copy", "default English copy")]
        [TestCase("duplicate joining overlay", "one shared room-entry overlay")]
        public void InvalidOnlineLobbyWiringFailsClosed(string fault, string reason)
        {
            MethodInfo build = typeof(FYP.UA.Editor.UANetworkSceneBuilder).GetMethod("BuildOnlineLobby");
            Assert.That(build, Is.Not.Null);
            build.Invoke(null, null);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            UAOnlineLobbyUI ui = roots.SelectMany(root => root.GetComponentsInChildren<UAOnlineLobbyUI>(true)).Single();
            var state = new SerializedObject(ui);
            GameObject template = (GameObject)state.FindProperty("rowTemplate").objectReferenceValue;
            try
            {
                switch (fault)
                {
                    case "duplicate manager": ui.gameObject.AddComponent<Unity.Netcode.NetworkManager>(); break;
                    case "duplicate transport": ui.gameObject.AddComponent<Unity.Netcode.Transports.UTP.UnityTransport>(); break;
                    case "missing owner reference": SetReference(roots.SelectMany(root => root.GetComponentsInChildren<UAOnlineBootstrapRuntimeOwner>(true)).Single(), "lobbyUI", null); break;
                    case "missing UI reference": SetReference(ui, "regionText", null); break;
                    case "active template": template.SetActive(true); break;
                    case "template in list": template.transform.SetParent((Transform)state.FindProperty("roomListRoot").objectReferenceValue); break;
                    case "missing column": UnityEngine.Object.DestroyImmediate(template.transform.Find("Region").gameObject); break;
                    case "address input": ((InputField)state.FindProperty("playerNameInput").objectReferenceValue).name = "IP address"; break;
                    case "missing overlay title":
                        SetReference(ui, "creatingRoomTitleText", null);
                        break;
                    case "wrong overlay copy":
                        ((TMP_Text)state.FindProperty("creatingRoomMessageText")
                            .objectReferenceValue).text = "Connecting";
                        break;
                    case "duplicate joining overlay":
                        new GameObject("Joining room overlay", typeof(RectTransform))
                            .transform.SetParent(ui.transform, false);
                        break;
                }
                AssertFailure("ValidateOnlineLobbyRoots", new object[] { roots }, reason);
            }
            finally
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
            }
        }

        [Test]
        public void OnlineRequiredTestsFailClosedWhenAnyProofIsMissing()
        {
            string[] required = RequiredVerifierTests();
            foreach (string onlineTest in required.Skip(required.Length - 7))
                AssertFailure("ValidateVerifierTestDiscovery", new object[] { required.Where(name => name != onlineTest).ToArray() }, onlineTest);
        }

        public sealed class ForbiddenOnlineToken { public string AccessToken; }
        public sealed class ForbiddenOnlineRelay { public string RelayCode; }
        public sealed class ForbiddenOnlineIp { public string IpAddress; }
        public sealed class ForbiddenOnlinePort { public int Port; }
        public sealed class ForbiddenOnlinePortNumber { public int portNumber; }
        public sealed class ForbiddenOnlineTypedIp { public System.Net.IPAddress Address; }

        public sealed class ForbiddenPublicClientId
        {
            public ulong ClientId { get; set; }
        }

        private sealed class ForbiddenPersistedReconnectToken
        {
#pragma warning disable 649
            private string reconnectToken;
#pragma warning restore 649
        }

        private sealed class SafeReconnectPersistence
        {
#pragma warning disable 649
            private byte[] verificationHash;
#pragma warning restore 649
        }
    }
}
