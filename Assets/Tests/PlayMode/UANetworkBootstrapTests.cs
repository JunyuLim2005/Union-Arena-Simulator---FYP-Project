using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace FYP.UA.Networking.Tests
{
    public sealed class UANetworkBootstrapTests
    {
        private const string DeckHash =
            "f513f00ea3d31eabcabfdc97ff857b70dc80ab85832a5032c263b1980f206cb1";
        private readonly List<GameObject> cleanup = new List<GameObject>();

        [Test]
        public void AttachedHostUsesExistingNgoWithoutStartingLanAgain()
        {
            var transport = new FakeRoomTransport { IsHost = true };
            using var room = CreateHostRoom(transport);
            Assert.That(room.AttachHost(), Is.True);
            Assert.That(room.AttachHost(), Is.True);
            Assert.That(transport.AttachHostCalls, Is.EqualTo(1));
            Assert.That(transport.StartHostCalls, Is.Zero);
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.WaitingForPlayer));
            Assert.That(room.Coordinator.TryGetSeat(0, out PlayerId seat), Is.True);
            Assert.That(seat.Value, Is.Zero);
        }

        [Test]
        public void AttachedClientSubmitsDeckWhenNgoWasAlreadyConnected()
        {
            var transport = new FakeRoomTransport { IsClient = true };
            using var room = CreateClientRoom(transport);
            Assert.That(room.AttachClient(), Is.True);
            Assert.That(room.AttachClient(), Is.True);
            transport.Connect(transport.ServerClientId);
            Assert.That(transport.RoomToServer.Single().Kind,
                Is.EqualTo(UARoomMessageKind.Deck));
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.ValidatingDecks));
        }

        [Test]
        public void AcceptedDeckRefreshesReconnectGrantAfterLateHandlerAttach()
        {
            var transport = new FakeRoomTransport { IsHost = true };
            using var room = CreateHostRoom(transport);
            room.AttachHost();
            transport.Connect(9);
            EvaRedDeckDefinition deck = CreateRoomDeck();
            transport.ReceiveRoom(9, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(deck), deck.CardIds));
            Assert.That(transport.ReconnectMessages.Count(message =>
                message.Kind == UAReconnectMessageKind.Grant), Is.EqualTo(2));
            Assert.That(transport.ReconnectMessages[0].Token,
                Is.Not.EqualTo(transport.ReconnectMessages[1].Token));
            transport.ReceiveRoom(9, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(deck), deck.CardIds));
            Assert.That(transport.ReconnectMessages.Count(message =>
                message.Kind == UAReconnectMessageKind.Grant), Is.EqualTo(2),
                "Repeated accepted Deck messages must not evict the first grant.");
        }

        [Test]
        public void AttachedHostReplaysExistingRemoteAndPhasesBeforeStateCreation()
        {
            var transport = new FakeRoomTransport { IsHost = true,
                ExistingRemote = 9 };
            EvaRedDeckDefinition deck = CreateRoomDeck();
            UANetworkRoomSession room = null;
            using (room = new UANetworkRoomSession(transport, deck, ids => deck,
                (host, client) =>
                {
                    Assert.That(room.Phase, Is.EqualTo(UARoomPhase.InMatch));
                    return MatchSetupEngine.Create("attached", host, client, 17);
                }, () => new UAReconnectService()))
            {
                var phases = new List<UARoomPhase>();
                room.PhaseChanged += phases.Add;
                Assert.That(room.Phase, Is.EqualTo(UARoomPhase.NotConnected));
                Assert.That(room.AttachHost(), Is.True);
                Assert.That(room.Phase, Is.EqualTo(UARoomPhase.ValidatingDecks));
                transport.ReceiveRoom(9, UARoomMessage.Deck(1,
                    UADeckIdentity.FromDeck(deck), deck.CardIds));
                Assert.That(room.Phase, Is.EqualTo(UARoomPhase.WaitingForReady));
                room.SetReady();
                transport.ReceiveRoom(9, UARoomMessage.Ready(1));
                room.Dispose();
                room.Dispose();
                Assert.That(phases, Is.EqualTo(new[] { UARoomPhase.WaitingForPlayer,
                    UARoomPhase.ValidatingDecks, UARoomPhase.WaitingForReady,
                    UARoomPhase.InMatch, UARoomPhase.Closed }));
            }
            Assert.That(UARoomMessage.Ready(1).Version,
                Is.EqualTo(UANetworkRoomSession.RoomProtocolVersion));
        }

        [Test]
        public void DeckMessageRoundTripsExactlyFiftyCardIds()
        {
            EvaRedDeckDefinition deck = CreateRoomDeck();
            byte[] payload = UARoomMessageCodec.Serialize(UARoomMessage.Deck(
                1, UADeckIdentity.FromDeck(deck), deck.CardIds));
            Assert.That(UARoomMessageCodec.TryDeserialize(payload,
                out UARoomMessage decoded), Is.True);
            Assert.That(decoded.CardIds, Is.EqualTo(deck.CardIds));
        }

        [TestCase(49)]
        [TestCase(51)]
        public void DeckMessageRejectsWrongCardCount(int count)
        {
            AssertRejected(DeckWire(Enumerable.Repeat("card", count)));
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase(null)]
        public void DeckMessageRejectsBlankCardId(string invalidId)
        {
            string[] ids = CreateRoomDeck().CardIds.ToArray();
            ids[17] = invalidId;
            AssertRejected(DeckWire(ids));
        }

        [Test]
        public void DeckMessageRejectsOversizedCardId()
        {
            string[] ids = CreateRoomDeck().CardIds.ToArray();
            ids[17] = new string('X', 129);
            AssertRejected(DeckWire(ids));
            ids[17] = new string('X', 128);
            Assert.That(UARoomMessageCodec.TryDeserialize(
                System.Text.Encoding.UTF8.GetBytes(DeckWire(ids)), out _), Is.True);
        }

        [TestCase("{}")]
        [TestCase("[17]")]
        [TestCase("[\"card\",]")]
        [TestCase("[\"card\",/*comment*/\"card\"]")]
        public void DeckMessageRejectsMalformedCardIdArrays(string array)
        {
            AssertRejected("{\"version\":1,\"kind\":1,\"seat\":1," +
                "\"deckVersion\":1,\"sha256\":\"" + DeckHash +
                "\",\"cardIds\":" + array + "}");
        }

        [Test]
        public void DeckMessageRejectsWrongVersionAndDirection()
        {
            string valid = DeckWire(CreateRoomDeck().CardIds);
            AssertRejected(valid.Replace("\"version\":1", "\"version\":2"));
            AssertRejected(valid.Replace("\"deckVersion\":1", "\"deckVersion\":2"));
            AssertRejected(valid.Replace("\"seat\":1", "\"seat\":0"));
        }

        [Test]
        public void HostBuildsStateFromDifferentAcceptedDecksOnlyAfterBothReady()
        {
            var transport = new FakeRoomTransport();
            EvaRedDeckDefinition host = CreateRoomDeck();
            EvaRedDeckDefinition client = CreateRoomDeck(20);
            MatchState created = null;
            int creations = 0;
            using var room = new UANetworkRoomSession(transport, host,
                ids => ids.SequenceEqual(client.CardIds) ? client : null,
                (first, second) =>
                {
                    creations++;
                    return created = MatchSetupEngine.Create("different", first, second, 17);
                }, () => new UAReconnectService());
            Assert.That(room.StartHost(7777), Is.True);
            Assert.That(created, Is.Null);
            transport.Connect(1);
            transport.ReceiveRoom(1, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(client), client.CardIds));
            room.SetReady();
            Assert.That(created, Is.Null);
            transport.BeforeRoomSend = message =>
            {
                if (message.Kind == UARoomMessageKind.Start)
                    Assert.That(GetField<MatchState>(room.Coordinator, "hostState"),
                        Is.SameAs(created).And.Not.Null);
            };
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            Assert.That(creations, Is.EqualTo(1));
            Assert.That(created.Player(0).Deck.Concat(created.Player(0).Hand)
                .Select(card => card.DefinitionId), Is.EquivalentTo(host.CardIds));
            Assert.That(created.Player(1).Deck.Concat(created.Player(1).Hand)
                .Select(card => card.DefinitionId), Is.EquivalentTo(client.CardIds));
            Assert.That(transport.SceneLoads, Has.Count.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InvalidRemoteDeckLeavesRoomActiveAndCannotReady(bool throws)
        {
            var transport = new FakeRoomTransport();
            EvaRedDeckDefinition deck = CreateRoomDeck();
            using var room = new UANetworkRoomSession(transport, deck,
                ids => throws ? throw new ArgumentException("Invalid deck") : null,
                (host, client) => throw new AssertionException("Must not create match"),
                () => new UAReconnectService());
            room.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveRoom(1, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(deck), deck.CardIds));
            room.SetReady();
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            Assert.That(room.IsConnected, Is.True);
            Assert.That(GetField<bool[]>(room, "deckAccepted")[1], Is.False);
            Assert.That(GetField<bool[]>(room, "ready")[1], Is.False);
            Assert.That(transport.SceneLoads, Is.Empty);
        }

        [Test]
        public void DisconnectClearsRemoteAcceptanceAndReadyAndAllowsFreshClient()
        {
            var transport = new FakeRoomTransport();
            using var room = CreateHostRoom(transport);
            EvaRedDeckDefinition deck = CreateRoomDeck();
            room.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveRoom(1, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(deck), deck.CardIds));
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            Assert.That(GetField<bool[]>(room, "ready")[1], Is.True);
            transport.Disconnect(1);
            Assert.That(GetField<bool[]>(room, "deckAccepted")[1], Is.False);
            Assert.That(GetField<bool[]>(room, "ready")[1], Is.False);
            transport.Connect(2);
            transport.ReceiveRoom(2, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(deck), deck.CardIds));
            room.SetReady();
            transport.ReceiveRoom(2, UARoomMessage.Ready(1));
            Assert.That(room.Coordinator.IsMatchPaused, Is.False);
            Assert.That(room.Coordinator.TryGetSeat(2, out PlayerId seat), Is.True);
            Assert.That(seat, Is.EqualTo(new PlayerId(1)));
            Assert.That(transport.SceneLoads, Has.Count.EqualTo(1));
        }

        private static string DeckWire(IEnumerable<string> ids) =>
            "{\"version\":1,\"kind\":1,\"seat\":1,\"deckVersion\":1," +
            "\"sha256\":\"" + DeckHash + "\",\"cardIds\":" +
            CardIdsJson(ids) + "}";

        private static string CardIdsJson(IEnumerable<string> ids) =>
            "[" + string.Join(",", ids.Select(id => id == null ? "null" :
                "\"" + id.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")) + "]";

        private static EvaRedDeckDefinition CreateRoomDeck(int firstNumber = 1)
        {
            var catalog = Enumerable.Range(firstNumber, 13).Select(number =>
                new CardDefinition($"UA44BT/EVA-1-{number:000}C",
                    CardType.Character, 3000, 0, EnergyRequirement.None,
                    EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                    string.Empty, new[] { Keyword.Step }, "Network test", null,
                    0, 1)).ToDictionary(card => card.CardId);
            return new EvaRedDeckDefinition(catalog.Keys.SelectMany(id =>
                Enumerable.Repeat(id, 4)).Take(50), catalog,
                firstNumber == 1 ? DeckHash : new string('a', 64));
        }

        [TearDown]
        public void TearDown()
        {
            ResetDeckStoreFolderOverride();
            foreach (GameObject item in cleanup)
            {
                if (item != null)
                    UnityEngine.Object.DestroyImmediate(item);
            }
            cleanup.Clear();
        }

        [Test]
        public void DeckNamesAreJsonOnlyAndOrdinallySorted()
        {
            using var folder = TemporaryDeckFolder.Create(
                "zeta.json", "Alpha.json", "note.txt");
            Type store = DeckStoreType();
            SetDeckStoreFolderOverride(store, folder.Path);

            string[] names = ((IEnumerable)store.GetMethod(
                "GetAllDeckNames", BindingFlags.Static |
                BindingFlags.Public).Invoke(null, null)).Cast<string>().ToArray();

            Assert.That(names, Is.EqualTo(new[] { "Alpha", "zeta" }));
        }

        [TestCase("bad/name")]
        [TestCase("bad\\name")]
        public void DeckNamesRejectEitherDirectorySeparator(string deckName)
        {
            using var folder = TemporaryDeckFolder.Create();
            Type store = DeckStoreType();
            SetDeckStoreFolderOverride(store, folder.Path);
            MethodInfo write = store.GetMethod("TryWrite",
                BindingFlags.Static | BindingFlags.Public);
            object[] arguments =
            {
                deckName, null, null
            };

            bool written = (bool)write.Invoke(null, arguments);

            Assert.That(written, Is.False);
            Assert.That(arguments[2], Is.EqualTo("Deck name is invalid."));
        }

        [UnityTest]
        public IEnumerator RestrictedDeckIsNotWrittenOrOverwritten()
        {
            using var folder = TemporaryDeckFolder.Create();
            Type store = DeckStoreType();
            SetDeckStoreFolderOverride(store, folder.Path);
            Type managerType = Type.GetType("UADeckManager, Assembly-CSharp");
            Assert.That(managerType, Is.Not.Null);
            GameObject managerObject = Track(new GameObject("Task 3 manager"));
            Component manager = managerObject.AddComponent(managerType);
            Type databaseType = Type.GetType("UACardDatabase, Assembly-CSharp");
            Assert.That(databaseType, Is.Not.Null);
            Track(new GameObject("Task 3 database")).AddComponent(databaseType);
            FieldInfo deckList = managerType.GetField("deckList",
                BindingFlags.Instance | BindingFlags.Public);
            deckList.SetValue(manager, new List<string>
            {
                "UA44BT/EVA-1-051U", "UA44BT/EVA-1-051U"
            });
            MethodInfo definition = managerType.GetMethod(
                "TryCreateDefinition", BindingFlags.Instance |
                BindingFlags.Public);
            Assert.That(definition, Is.Not.Null);

            object[] definitionArguments =
            {
                new CardUsageRestrictionPolicy(new Dictionary<string, int>
                {
                    { "UA44BT/EVA-1-051", 1 }
                }), null, null
            };
            bool definitionCreated = (bool)definition.Invoke(manager,
                definitionArguments);
            Assert.That(definitionCreated, Is.False);
            Assert.That(definitionArguments[1], Is.Null);
            Assert.That((string)definitionArguments[2], Is.EqualTo(
                "Deck violates the official card restriction list: card number " +
                "UA44BT/EVA-1-051 has 2 copies; cap is 1."));

            string sentinel = "do-not-overwrite";
            string path = System.IO.Path.Combine(folder.Path, "Illegal.json");
            File.WriteAllText(path, sentinel);
            object[] arguments = { "Illegal", null };
            bool saved = (bool)managerType.GetMethod("SaveDeck",
                BindingFlags.Instance | BindingFlags.Public).Invoke(manager,
                arguments);

            Assert.That(saved, Is.False);
            Assert.That((string)arguments[1], Is.EqualTo(
                (string)definitionArguments[2]));
            Assert.That(File.Exists(path), Is.True);
            Assert.That(File.ReadAllText(path), Is.EqualTo(sentinel));
            yield break;
        }

        [Test]
        public void BootstrapUiDefaultsTo7777AndRejectsInvalidJoinValuesInEnglish()
        {
            UiFixture fixture = CreateUi();

            Assert.That(fixture.Port.text, Is.EqualTo("7777"));
            Assert.That(fixture.Ready.interactable, Is.False);

            fixture.Address.text = " ";
            fixture.Join.onClick.Invoke();
            Assert.That(fixture.Session.ClientStarts, Is.Empty);
            Assert.That(fixture.Status.text, Does.Contain("host"));

            fixture.Address.text = "bad host";
            fixture.Join.onClick.Invoke();
            Assert.That(fixture.Session.ClientStarts, Is.Empty);
            Assert.That(fixture.Status.text, Does.Contain("valid"));

            fixture.Address.text = "192.168.1.20";
            fixture.Port.text = "0";
            fixture.Join.onClick.Invoke();
            Assert.That(fixture.Session.ClientStarts, Is.Empty);
            Assert.That(fixture.Status.text, Does.Contain("Port"));

            fixture.Port.text = "65536";
            fixture.Join.onClick.Invoke();
            Assert.That(fixture.Session.ClientStarts, Is.Empty);
            Assert.That(fixture.Status.text, Does.Contain("Port"));
        }

        [UnityTest]
        public IEnumerator EmptyDeckListDisablesConnectionControls()
        {
            UiFixture fixture = CreateUi();

            fixture.Ui.ConfigureDecks(Array.Empty<string>(), _ =>
                DeckSelectionResult.Invalid("No saved decks found"));

            Assert.That(fixture.DeckDropdown.interactable, Is.False);
            Assert.That(fixture.Host.interactable, Is.False);
            Assert.That(fixture.Join.interactable, Is.False);
            Assert.That(fixture.Status.text,
                Is.EqualTo("No saved decks found"));
            yield break;
        }

        [UnityTest]
        public IEnumerator StartingConnectionLocksDeckAndAddressInputs()
        {
            UiFixture fixture = CreateUi();
            fixture.Ui.ConfigureDecks(new[]
            {
                "Eva Red", "Second legal deck"
            }, _ => DeckSelectionResult.Valid("Deck valid — 50 cards"));

            fixture.Host.onClick.Invoke();

            Assert.That(fixture.DeckDropdown.interactable, Is.False);
            Assert.That(fixture.Address.interactable, Is.False);
            Assert.That(fixture.Port.interactable, Is.False);
            yield break;
        }

        [Test]
        public void BackInvokesBoundNavigation()
        {
            UiFixture fixture = CreateUi();
            int calls = 0;
            fixture.Ui.BindBack(() => calls++);

            fixture.Back.onClick.Invoke();

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void OwnerMapsStorageFailureBeforePresentationBoundary()
        {
            using var folder = TemporaryDeckFolder.Create("Locked.json");
            Type store = DeckStoreType();
            SetDeckStoreFolderOverride(store, folder.Path);
            string path = Path.Combine(folder.Path, "Locked.json");
            using var locked = new FileStream(path, FileMode.Open,
                FileAccess.ReadWrite, FileShare.None);
            Component owner = CreateOwner("storage-error-owner");

            DeckSelectionResult result = InvokeOwner<DeckSelectionResult>(
                owner, "SelectDeck", "Locked");

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.DisplayStatus,
                Is.EqualTo("Deck could not be loaded"));
            Assert.That(result.DisplayStatus, Does.Not.Contain(folder.Path));
            Assert.That(result.DisplayStatus,
                Does.Not.Contain("process cannot access"));
        }

        [Test]
        public void OwnerUsesProductionValidationAndReplacesOnlyWhileDisconnected()
        {
            using var folder = TemporaryDeckFolder.Create();
            File.Copy(Path.Combine(Application.dataPath, "Decks", "UA",
                "Eva Red.json"), Path.Combine(folder.Path, "Eva Red.json"));
            SetDeckStoreFolderOverride(DeckStoreType(), folder.Path);
            UiFixture ui = CreateUi();
            GameObject databaseObject = Track(new GameObject(
                "selection-production-database"));
            Type databaseType = Type.GetType("UACardDatabase, " +
                "Assembly-CSharp", true);
            databaseType.GetField("<Instance>k__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic).SetValue(null,
                    null);
            Component database = databaseObject.AddComponent(databaseType);
            GameObject networkObject = Track(new GameObject(
                "selection-production-owner"));
            UnityTransport transport =
                networkObject.AddComponent<UnityTransport>();
            NetworkManager manager =
                networkObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            Type ownerType = Type.GetType("UANetworkBootstrapRuntimeOwner, " +
                "Assembly-CSharp", true);
            ownerType.GetField("instance", BindingFlags.Static |
                BindingFlags.NonPublic).SetValue(null, null);
            Component owner = networkObject.AddComponent(ownerType);
            SetField(owner, "networkManager", manager);
            SetField(owner, "unityTransport", transport);
            SetField(owner, "bootstrapUI", ui.Ui);
            SetField(owner, "restrictionSnapshot", Resources.Load<TextAsset>(
                "UA-Rules/card_usage_restrictions_jp"));
            SetField(owner, "cardDatabase", database);

            InvokeOwner<object>(owner, "Start");
            UANetworkRoomSession first = GetField<UANetworkRoomSession>(owner,
                "roomSession");
            EvaRedDeckDefinition deck = GetField<EvaRedDeckDefinition>(first,
                "localDeck");
            Func<IReadOnlyList<string>, EvaRedDeckDefinition> remoteFactory =
                GetField<Func<IReadOnlyList<string>, EvaRedDeckDefinition>>(
                    first, "remoteDeckFactory");

            Assert.That(remoteFactory(deck.CardIds).CardIds,
                Is.EqualTo(deck.CardIds));
            Assert.That(remoteFactory(Enumerable.Repeat(
                "not-a-production-card", 50).ToArray()), Is.Null);

            DeckSelectionResult replacement = InvokeOwner<DeckSelectionResult>(
                owner, "SelectDeck", "Eva Red");
            UANetworkRoomSession second = GetField<UANetworkRoomSession>(owner,
                "roomSession");
            Assert.That(replacement.IsValid, Is.True);
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(GetField<bool>(first, "disposed"), Is.True);

            second.Dispose();
            var connectedTransport = new FakeRoomTransport();
            var connected = new UANetworkRoomSession(connectedTransport, deck,
                remoteFactory, (host, client) => MatchSetupEngine.Create(
                    "owner-lock-test", host, client, 9),
                () => new UAReconnectService());
            Assert.That(connected.StartHost(7777), Is.True);
            SetField(owner, "roomSession", connected);

            DeckSelectionResult locked = InvokeOwner<DeckSelectionResult>(
                owner, "SelectDeck", "Eva Red");

            Assert.That(locked.IsValid, Is.False);
            Assert.That(GetField<UANetworkRoomSession>(owner, "roomSession"),
                Is.SameAs(connected));
            Assert.That(connectedTransport.Disposed, Is.False);
        }

        [UnityTest]
        public IEnumerator ReturnToMainMenuTearsDownBeforeExactSceneRequest()
        {
            GameObject managerObject = Track(new GameObject(
                "teardown-network-manager"));
            UnityTransport transport =
                managerObject.AddComponent<UnityTransport>();
            NetworkManager manager =
                managerObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport
            };
            manager.SetSingleton();
            transport.SetConnectionData("127.0.0.1", 17895, "127.0.0.1");
            Assert.That(manager.StartHost(), Is.True);
            Assert.That(manager.IsListening, Is.True);

            Component owner = CreateOwner("teardown-owner");
            Type ownerType = owner.GetType();
            SetField(owner, "networkManager", manager);
            var roomTransport = new FakeRoomTransport();
            var room = new UANetworkRoomSession(roomTransport,
                CreateRoomDeck(), ids => null,
                (host, client) => MatchSetupEngine.Create(
                    "teardown-owner-test", host, client, 17),
                () => new UAReconnectService());
            SetField(owner, "roomSession", room);
            FieldInfo singleton = ownerType.GetField("instance",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(singleton, Is.Not.Null);
            singleton.SetValue(null, owner);
            FieldInfo sceneLoader = ownerType.GetField("loadScene",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(sceneLoader, Is.Not.Null,
                "Owner needs a narrow scene-load seam until Task 6 adds the scene.");
            string requestedScene = null;
            sceneLoader.SetValue(owner, (Action<string>)(sceneName =>
            {
                requestedScene = sceneName;
                Assert.That(roomTransport.Disposed, Is.True);
                Assert.That(manager.ShutdownInProgress, Is.True);
                Assert.That(singleton.GetValue(null), Is.Null);
            }));

            InvokeOwner<object>(owner, "ReturnToMainMenu");

            Assert.That(requestedScene, Is.EqualTo("UA Main Menu"));
            Assert.That(GetField<UANetworkRoomSession>(owner, "roomSession"),
                Is.Null);
            yield return null;
            yield return null;
            Assert.That(owner == null, Is.True);
            Assert.That(manager.IsListening, Is.False);
        }

        [UnityTest]
        public IEnumerator MatchResultReturnTearsDownLanBeforeNetworkLobbyRequest()
        {
            GameObject managerObject = Track(new GameObject(
                "result-network-manager"));
            UnityTransport transport =
                managerObject.AddComponent<UnityTransport>();
            NetworkManager manager =
                managerObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport
            };
            manager.SetSingleton();
            transport.SetConnectionData("127.0.0.1", 17896, "127.0.0.1");
            Assert.That(manager.StartHost(), Is.True);

            Component owner = CreateOwner("result-return-owner");
            SetField(owner, "networkManager", manager);
            var roomTransport = new FakeRoomTransport();
            var room = new UANetworkRoomSession(roomTransport,
                CreateRoomDeck(), ids => null,
                (host, client) => MatchSetupEngine.Create(
                    "result-return-test", host, client, 18),
                () => new UAReconnectService());
            SetField(owner, "roomSession", room);
            string requestedScene = null;
            SetField(owner, "loadScene", new Action<string>(sceneName =>
            {
                requestedScene = sceneName;
                Assert.That(roomTransport.Disposed, Is.True);
                Assert.That(manager.ShutdownInProgress, Is.True);
            }));

            Task leaving = InvokeOwner<Task>(owner,
                "ReturnToNetworkLobbyAsync");
            while (!leaving.IsCompleted)
                yield return null;
            leaving.GetAwaiter().GetResult();

            Assert.That(requestedScene,
                Is.EqualTo("UA Network Bootstrap"));
        }

        [Test]
        public void BootstrapUiCallsTypedHostJoinAndReadySeam()
        {
            UiFixture fixture = CreateUi();
            fixture.Host.onClick.Invoke();
            Assert.That(fixture.Session.HostStarts, Is.EqualTo(new ushort[]
            {
                UANetworkBootstrapUI.DefaultPort
            }));

            fixture.Address.text = "localhost";
            fixture.Join.onClick.Invoke();
            Assert.That(fixture.Session.ClientStarts.Single(),
                Is.EqualTo(("localhost", (ushort)7777)));

            fixture.Session.SetState(true, true, "牌组校验通过");
            Assert.That(fixture.Ready.interactable, Is.True);
            fixture.Ready.onClick.Invoke();
            Assert.That(fixture.Session.ReadyCalls, Is.EqualTo(1));
        }

        [Test]
        public void BootstrapUiProductionBindingHasNoLocalSceneLoader()
        {
            UiFixture fixture = CreateUi();

            fixture.Ui.Bind(fixture.Session);

            Assert.That(GetField<Action>(fixture.Ui, "loadBattleScene"),
                Is.Null,
                "Production clients must follow NGO scene synchronization.");
        }

        [Test]
        public void BootstrapUiInjectedTransitionSeamRunsOnlyForAuthorization()
        {
            UiFixture fixture = CreateUi();
            int loads = 0;
            fixture.Ui.Bind(fixture.Session, () => loads++);

            Assert.That(loads, Is.Zero);
            fixture.Session.RaiseMatchStarting();

            Assert.That(loads, Is.EqualTo(1));
        }

        [Test]
        public void WrongDeckOneSidedReadyAndClientForgedStartCannotStart()
        {
            FakeRoomTransport transport = new FakeRoomTransport();
            using var room = CreateHostRoom(transport);
            int starts = 0;
            room.MatchStarting += () => starts++;
            Assert.That(room.StartHost(7777), Is.True);
            transport.Connect(1);

            transport.ReceiveRoom(1, UARoomMessage.Deck(
                1, new UADeckIdentity(1, new string('0', 64)), CreateRoomDeck().CardIds));
            room.SetReady();
            transport.ReceiveRoom(1, UARoomMessage.Start(0));
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));

            Assert.That(starts, Is.Zero);
            Assert.That(transport.RoomToClients.Any(item =>
                item.Message.Kind == UARoomMessageKind.Error), Is.True);
        }

        [Test]
        public void CorrectDecksAndBothReadyStartExactlyOnce()
        {
            FakeRoomTransport transport = new FakeRoomTransport();
            using var room = CreateHostRoom(transport);
            int starts = 0;
            room.MatchStarting += () => starts++;
            room.StartHost(7777);
            transport.Connect(1);

            transport.ReceiveRoom(1, UARoomMessage.Deck(
                1, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            room.SetReady();
            Assert.That(starts, Is.Zero);
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            room.SetReady();

            Assert.That(starts, Is.EqualTo(1));
            Assert.That(transport.RoomToClients.Count(item =>
                item.Message.Kind == UARoomMessageKind.Start), Is.EqualTo(1));
            Assert.That(transport.SceneLoads,
                Is.EqualTo(new[] { UANetworkBootstrapUI.BattleSceneName }));
            Assert.That(room.Coordinator, Is.Not.Null,
                "The room must retain the sole gameplay coordinator.");
        }

        [Test]
        public void StartDeliveryFailureKeepsHostInRoomAndAllowsRetry()
        {
            FakeRoomTransport transport = new FakeRoomTransport();
            using var room = CreateHostRoom(transport);
            int starts = 0;
            room.MatchStarting += () => starts++;
            room.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveRoom(1, UARoomMessage.Deck(
                1, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            room.SetReady();
            transport.RoomSendSucceeds = false;

            transport.ReceiveRoom(1, UARoomMessage.Ready(1));

            Assert.That(starts, Is.Zero);
            Assert.That(transport.SceneLoads, Is.Empty);
            Assert.That(room.Status, Does.Contain("send"));
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.WaitingForReady));

            transport.RoomSendSucceeds = true;
            room.SetReady();
            Assert.That(starts, Is.EqualTo(1));
            Assert.That(transport.SceneLoads, Has.Count.EqualTo(1));
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.InMatch));
        }

        [Test]
        public void NgoSceneLoadRejectionKeepsHostAndClientInRoomForRetry()
        {
            FakeRoomTransport transport = new FakeRoomTransport
            {
                SceneLoadSucceeds = false
            };
            using var room = CreateHostRoom(transport);
            int starts = 0;
            room.MatchStarting += () => starts++;
            room.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveRoom(1, UARoomMessage.Deck(
                1, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            room.SetReady();

            transport.ReceiveRoom(1, UARoomMessage.Ready(1));

            Assert.That(starts, Is.Zero);
            Assert.That(room.Status, Does.Contain("scene"));
            Assert.That(transport.SceneLoads, Has.Count.EqualTo(1));
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.WaitingForReady));

            transport.SceneLoadSucceeds = true;
            room.SetReady();
            Assert.That(starts, Is.EqualTo(1));
            Assert.That(transport.SceneLoads, Has.Count.EqualTo(2));
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.InMatch));
        }

        [Test]
        public void SceneLoadFailureAfterDeliveredStartReturnsBothPlayersForRetry()
        {
            var hostTransport = new FakeRoomTransport { SceneLoadSucceeds = false };
            var clientTransport = new FakeRoomTransport();
            using var hostRoom = CreateHostRoom(hostTransport);
            using var clientRoom = CreateClientRoom(clientTransport);
            Assert.That(hostRoom.StartHost(7777), Is.True);
            Assert.That(clientRoom.StartClient("127.0.0.1", 7777), Is.True);
            hostTransport.Connect(9);
            clientTransport.Connect(0);
            hostTransport.ReceiveRoom(9, clientTransport.RoomToServer.Single());
            clientTransport.ReceiveRoom(0, hostTransport.RoomToClients.Single(item =>
                item.Message.Kind == UARoomMessageKind.Validation).Message);
            Assert.That(clientRoom.SetReady(), Is.True);
            hostTransport.ReceiveRoom(9, clientTransport.RoomToServer.Last());
            Assert.That(hostRoom.SetReady(), Is.True);

            UARoomMessage[] firstAttempt = hostTransport.RoomToClients
                .Select(item => item.Message)
                .Where(message => message.Kind == UARoomMessageKind.Start ||
                    message.Kind == UARoomMessageKind.Error).ToArray();
            Assert.That(firstAttempt.Select(message => message.Kind), Is.EqualTo(
                new[] { UARoomMessageKind.Start, UARoomMessageKind.Error }));
            clientTransport.ReceiveRoom(0, firstAttempt[0]);
            Assert.That(clientRoom.Phase, Is.EqualTo(UARoomPhase.InMatch));
            clientTransport.ReceiveRoom(9, firstAttempt[1]);
            clientTransport.ReceiveRoom(0, UARoomMessage.Error(1,
                "Unrelated room error"));
            Assert.That(clientRoom.Phase, Is.EqualTo(UARoomPhase.InMatch));
            clientTransport.ReceiveRoom(0, firstAttempt[1]);
            Assert.That(hostRoom.Phase, Is.EqualTo(UARoomPhase.WaitingForReady));
            Assert.That(clientRoom.Phase, Is.EqualTo(UARoomPhase.WaitingForReady));
            Assert.That(clientRoom.CanReady, Is.True);

            hostTransport.SceneLoadSucceeds = true;
            Assert.That(hostRoom.SetReady(), Is.True);
            clientTransport.ReceiveRoom(0, hostTransport.RoomToClients.Last(item =>
                item.Message.Kind == UARoomMessageKind.Start).Message);
            Assert.That(hostRoom.Phase, Is.EqualTo(UARoomPhase.InMatch));
            Assert.That(clientRoom.Phase, Is.EqualTo(UARoomPhase.InMatch));
            clientTransport.ReceiveRoom(0, UARoomMessage.Error(1,
                "Unrelated room error"));
            Assert.That(clientRoom.Phase, Is.EqualTo(UARoomPhase.InMatch));
        }

        [Test]
        public void StateCreationFailureRestoresWaitingPhaseAndAllowsRetry()
        {
            var transport = new FakeRoomTransport();
            EvaRedDeckDefinition deck = CreateRoomDeck();
            int attempts = 0;
            using var room = new UANetworkRoomSession(transport, deck, ids => deck,
                (host, client) => ++attempts == 1 ? null :
                    MatchSetupEngine.Create("retry-state", host, client, 1414),
                () => new UAReconnectService());
            room.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveRoom(1, UARoomMessage.Deck(1,
                UADeckIdentity.FromDeck(deck), deck.CardIds));
            room.SetReady();

            transport.ReceiveRoom(1, UARoomMessage.Ready(1));

            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.WaitingForReady));
            Assert.That(room.Status, Does.Contain("Cannot create"));
            room.SetReady();
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.InMatch));
        }

        [Test]
        public void InvalidSenderSeatMalformedAndOutOfRangeMessagesDoNotPolluteState()
        {
            FakeRoomTransport transport = new FakeRoomTransport();
            using var room = CreateHostRoom(transport);
            int starts = 0;
            room.MatchStarting += () => starts++;
            room.StartHost(7777);
            transport.Connect(1);

            transport.ReceiveRoom(99, UARoomMessage.Deck(
                1, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            transport.ReceiveRoom(1, UARoomMessage.Deck(
                0, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            transport.ReceiveRoom(1, null);
            transport.ReceiveRoom(1, UARoomMessage.Ready(2));
            room.SetReady();
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            Assert.That(starts, Is.Zero);

            transport.ReceiveRoom(1, UARoomMessage.Deck(
                1, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            transport.ReceiveRoom(1, UARoomMessage.Ready(1));
            Assert.That(starts, Is.EqualTo(1));
        }

        [Test]
        public void ClientNeverInitiatesLocalTransitionFromStartMessage()
        {
            FakeRoomTransport transport = new FakeRoomTransport();
            using var room = CreateClientRoom(transport);
            int starts = 0;
            room.MatchStarting += () => starts++;
            Assert.That(room.StartClient("127.0.0.1", 7777), Is.True);
            transport.Connect(8);
            Assert.That(transport.RoomToServer.Single().Kind,
                Is.EqualTo(UARoomMessageKind.Deck));

            transport.ReceiveRoom(9, UARoomMessage.Start(0));
            transport.ReceiveRoom(0, UARoomMessage.Start(0));
            Assert.That(starts, Is.Zero,
                "A start before host deck validation must be ignored.");

            transport.ReceiveRoom(0, UARoomMessage.Validation(1, true));
            Assert.That(room.CanReady, Is.True);
            room.SetReady();
            transport.ReceiveRoom(0, UARoomMessage.Start(0));
            transport.ReceiveRoom(0, UARoomMessage.Start(0));
            Assert.That(starts, Is.Zero,
                "Clients must follow NGO scene events, not a custom message.");
            Assert.That(transport.IsHost, Is.False);
            Assert.That(transport.SceneLoads, Is.Empty);
        }

        [Test]
        public void RoomCodecRejectsMalformedAndOutOfRangeInput()
        {
            Assert.That(UARoomMessageCodec.TryDeserialize(null, out _), Is.False);
            Assert.That(UARoomMessageCodec.TryDeserialize(
                System.Text.Encoding.UTF8.GetBytes("{"), out _), Is.False);
            Assert.That(UARoomMessageCodec.TryDeserialize(
                System.Text.Encoding.UTF8.GetBytes(
                    "{\"version\":1,\"kind\":1,\"seat\":2," +
                    "\"deckVersion\":1,\"sha256\":\"" + DeckHash + "\"}"),
                out _), Is.False);
            byte[] valid = UARoomMessageCodec.Serialize(UARoomMessage.Deck(
                1, new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
            Assert.That(UARoomMessageCodec.TryDeserialize(valid,
                out UARoomMessage decoded), Is.True);
            Assert.That(decoded.Seat, Is.EqualTo(1));
        }

        [Test]
        public void RoomCodecRejectsEveryAmbiguousOrUnsupportedWireShape()
        {
            AssertRejected("{\"version\":2,\"version\":1," +
                "\"kind\":2,\"seat\":1}");
            AssertRejected("{\"version\":1,\"kind\":2,\"seat\":1," +
                "\"unknown\":true}");
            Assert.That(UARoomMessageCodec.TryDeserialize(
                new byte[] { 0x7b, 0xc3, 0x28, 0x7d }, out _), Is.False);
            Assert.That(UARoomMessageCodec.TryDeserialize(
                new byte[NetworkDtoMapper.MaximumPayloadBytes + 1], out _),
                Is.False);
            AssertRejected("{\"version\":2,\"kind\":2,\"seat\":1}");
            AssertRejected("{\"version\":1,\"kind\":99,\"seat\":1}");
            AssertRejected("{\"version\":1,\"kind\":2,\"seat\":1," +
                "\"accepted\":true}");
            AssertRejected("{\"version\":1,\"kind\":1,\"seat\":1," +
                "\"deckVersion\":1}");
        }

        [Test]
        public void RoomCodecRejectsJsonComments()
        {
            AssertRejected("{\"version\":1,/*comment*/" +
                "\"kind\":2,\"seat\":1}");
        }

        [Test]
        public void RoomCodecRejectsTrailingComma()
        {
            AssertRejected("{\"version\":1,\"kind\":2,\"seat\":1,}");
        }

        [Test]
        public void RoomCodecAllowsCommentMarkersInsideJsonStrings()
        {
            byte[] payload = UARoomMessageCodec.Serialize(
                UARoomMessage.Error(1, "literal /* comment */ and ,}"));

            Assert.That(UARoomMessageCodec.TryDeserialize(payload,
                out UARoomMessage decoded), Is.True);
            Assert.That(decoded.Status, Is.EqualTo(
                "literal /* comment */ and ,}"));
        }

        [TestCase("{'version':1,'kind':2,'seat':1}")]
        [TestCase("{version:1,kind:2,seat:1}")]
        [TestCase("{\"version\":1,\"kind\":5,\"seat\":1," +
            "\"status\":NaN}")]
        [TestCase("{\"version\":1,\"kind\":5,\"seat\":1," +
            "\"status\":Infinity}")]
        [TestCase("{\"version\":1,\"kind\":5,\"seat\":1," +
            "\"status\":undefined}")]
        [TestCase("{\"version\":0x1,\"kind\":2,\"seat\":1}")]
        [TestCase("{\"version\":1,\"kind\":5,\"seat\":1," +
            "\"status\":new String(\"x\")}")]
        public void RoomCodecRejectsNonRfcJsonExtensions(string json)
        {
            AssertRejected(json);
        }

        [Test]
        public void RoomCodecAcceptsRfcWhitespaceAndEscapedString()
        {
            const string json = " \r\n{\t\"version\" : 1, " +
                "\"kind\" : 5, \"seat\" : 1, \"status\" : " +
                "\"line\\nquote\\\"slash\\\\solidus\\/unicode\\u4E2D\" }\n";

            Assert.That(UARoomMessageCodec.TryDeserialize(
                System.Text.Encoding.UTF8.GetBytes(json),
                out UARoomMessage decoded), Is.True);
            Assert.That(decoded.Status,
                Is.EqualTo("line\nquote\"slash\\solidus/unicode中"));
        }

        [Test]
        public void RoomCodecRejectsCanonicalIntegerOverflowWithoutThrowing()
        {
            AssertRejected("{\"version\":999999999999999999999," +
                "\"kind\":2,\"seat\":1}");
        }

        [TestCaseSource(nameof(ExactRoomWireShapes))]
        public void RoomCodecAcceptsExactShapeForEveryKind(string json,
            int expectedKind)
        {
            Assert.That(UARoomMessageCodec.TryDeserialize(
                System.Text.Encoding.UTF8.GetBytes(json),
                out UARoomMessage decoded), Is.True, json);
            Assert.That((int)decoded.Kind, Is.EqualTo(expectedKind));
        }

        [TestCaseSource(nameof(MissingRequiredRoomWireShapes))]
        public void RoomCodecRejectsEveryMissingRequiredMember(string json)
        {
            AssertRejected(json);
        }

        [TestCaseSource(nameof(ExplicitNullRoomWireShapes))]
        public void RoomCodecRejectsExplicitNullRequiredOrForbiddenMembers(
            string json)
        {
            AssertRejected(json);
        }

        [TestCaseSource(nameof(WrongTokenTypeRoomWireShapes))]
        public void RoomCodecRejectsWrongJTokenTypes(string json)
        {
            AssertRejected(json);
        }

        [TestCase("{\"kind\":2,\"seat\":1}")]
        [TestCase("{\"version\":1,\"kind\":2,\"seat\":1," +
            "\"accepted\":null}")]
        [TestCase("{\"version\":1,\"kind\":4}")]
        [TestCase("{\"version\":1,\"kind\":4," +
            "\"seat\":{\"nested\":0}}")]
        [TestCase("{\"version\":1,\"kind\":4,\"seat\":[0]}")]
        [TestCase("{\"version\":1,\"kind\":3,\"seat\":1," +
            "\"accepted\":true,\"status\":\"extra\"}")]
        [TestCase("{\"version\":1,\"kind\":5,\"seat\":1," +
            "\"status\":\"error\",\"accepted\":false}")]
        public void RoomCodecRejectsReviewAndAckMessageBoundaryShapes(
            string json)
        {
            AssertRejected(json);
        }

        [Test]
        public void RoomTransportReportsDeliveryAndOwnsHostSceneTransitionSeam()
        {
            MethodInfo send = typeof(IUARoomTransport).GetMethod(
                "SendRoomMessage");
            MethodInfo transition = typeof(IUARoomTransport).GetMethod(
                "TryLoadScene");

            Assert.That(send?.ReturnType, Is.EqualTo(typeof(bool)));
            Assert.That(transition, Is.Not.Null);
            Assert.That(transition?.ReturnType, Is.EqualTo(typeof(bool)));
        }

        [UnityTest]
        public IEnumerator OnlineBattleHostEndReturnsOnlyAfterCleanupAndRecreatesOneLobbyOwner()
        {
            return OnlineBattleTerminationReturnsToLobby(false, false);
        }

        [UnityTest]
        public IEnumerator OnlineBattleUnrecoverableHostLossReturnsOnlyAfterCleanupAndRecreatesOneLobbyOwner()
        {
            return OnlineBattleTerminationReturnsToLobby(true, false);
        }

        [UnityTest]
        public IEnumerator MatchResultReturnWaitsForOnlineLeaveBeforeLobbyRequest()
        {
            return OnlineBattleTerminationReturnsToLobby(false, true);
        }

        private IEnumerator OnlineBattleTerminationReturnsToLobby(bool hostLoss,
            bool viaMatchResult)
        {
            var clock = new UANetworkCoordinatorTests.FakeReconnectClock();
            var compatibility = new UAOnlineCompatibility("test", 1, "rules", "cards");
            var platform = new BattleReturnPlatform(compatibility, !hostLoss);
            var transport = new FakeRoomTransport { IsHost = !hostLoss, IsClient = true };
            UANetworkRoomSession room = CreateHostRoom(transport, clock);
            var online = new UAOnlineSession(platform, compatibility, _ => room);
            Task initialize = online.InitializeAsync("Player");
            while (!initialize.IsCompleted) yield return null;
            initialize.GetAwaiter().GetResult();
            if (hostLoss)
            {
                online.RefreshRoomsAsync().GetAwaiter().GetResult();
                online.JoinRoomAsync("room", CreateRoomDeck()).GetAwaiter().GetResult();
                transport.ReceiveReconnect(0, UAReconnectMessage.Grant(new string('a', 32)));
            }
            else
            {
                online.CreateRoomAsync("Room", CreateRoomDeck()).GetAwaiter().GetResult();
                transport.Connect(1);
                transport.ReceiveRoom(1, UARoomMessage.Deck(1,
                    new UADeckIdentity(1, DeckHash), CreateRoomDeck().CardIds));
                room.SetReady();
                transport.ReceiveRoom(1, UARoomMessage.Ready(1));
                Assert.That(room.Phase, Is.EqualTo(UARoomPhase.InMatch));
            }
            Type ownerType = Type.GetType("UAOnlineBootstrapRuntimeOwner, Assembly-CSharp", true);
            Component owner = Track(new GameObject("online-battle-return-owner")).AddComponent(ownerType);
            ((Behaviour)owner).enabled = false;
            SetField(owner, "onlineSession", online);
            string requestedScene = null;
            bool bindingReleasedBeforeLoad = false;
            object binding = null;
            SetField(owner, "loadScene", new Action<string>(name =>
            {
                requestedScene = name;
                bindingReleasedBeforeLoad = GetField<object>(owner, "battleBinding") == null &&
                    GetField<bool>(binding, "disposed");
                SceneManager.LoadScene(name);
            }));
            void DisableCloudInitialization(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != "UA Online Lobby") return;
                foreach (Component next in UnityEngine.Object.FindObjectsByType(ownerType,
                    FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>())
                {
                    ((Behaviour)next).enabled = false;
                    if (next != owner) cleanup.Add(next.gameObject);
                }
            }
            SceneManager.sceneLoaded += DisableCloudInitialization;
            try
            {
                yield return SceneManager.LoadSceneAsync(UANetworkRoomSession.BattleSceneName);
                ownerType.GetMethod("HandleSceneLoaded", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(owner, new object[] { SceneManager.GetActiveScene(), LoadSceneMode.Single });
                binding = GetField<object>(owner, "battleBinding");
                Assert.That(binding, Is.Not.Null, "必须建立真实 Battle 场景绑定");
                if (viaMatchResult)
                {
                    UABattlePresenter presenter = UnityEngine.Object
                        .FindFirstObjectByType<UABattlePresenter>();
                    Assert.That(presenter, Is.Not.Null);
                    UAMatchResultDialog dialog =
                        UAMatchResultDialogFixtureFactory.Create();
                    Track(dialog.gameObject);
                    dialog.Show("online-result", UAMatchResultKind.Victory,
                        GetField<Func<Task>>(presenter, "returnToLobby"));
                    GetField<Button>(dialog, "returnToLobbyButton")
                        .onClick.Invoke();
                }
                else
                {
                    if (hostLoss)
                    {
                        transport.Disconnect(0);
                        Assert.That(room.Coordinator.IsMatchEndedSafely, Is.False,
                            "A network interruption must allow recovery before returning to the lobby.");
                        clock.UtcNow += TimeSpan.FromSeconds(31);
                        room.Tick();
                    }
                    else room.Coordinator.EndMatch("Host ended the match");
                    Assert.That(room.Coordinator.IsMatchEndedSafely, Is.True);
                    ownerType.GetMethod("Update", BindingFlags.Instance |
                            BindingFlags.NonPublic)
                        .Invoke(owner, null);
                }
                yield return null;
                Assert.That(platform.LeaveCalls, Is.EqualTo(1), "持久 owner 必须编排终止清理");
                Assert.That(requestedScene, Is.Null, "平台离开完成前不能加载大厅");
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(UANetworkRoomSession.BattleSceneName));
                platform.LeaveGate.TrySetResult(true);
                float deadline = Time.realtimeSinceStartup + 15f;
                while ((requestedScene == null || SceneManager.GetActiveScene().name != "UA Online Lobby") &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                yield return null;
                Assert.That(requestedScene, Is.EqualTo("UA Online Lobby"));
                Assert.That(bindingReleasedBeforeLoad, Is.True);
                Assert.That(platform.HasActiveSession, Is.False);
                Assert.That(owner == null, Is.True);
                Assert.That(UnityEngine.Object.FindObjectsByType(ownerType,
                    FindObjectsInactive.Include, FindObjectsSortMode.None), Has.Length.EqualTo(1));
            }
            finally
            {
                SceneManager.sceneLoaded -= DisableCloudInitialization;
                platform.LeaveGate.TrySetResult(true);
            }
        }

        private sealed class BattleReturnPlatform : IUAOnlinePlatform
        {
            private readonly UAOnlineRoomInfo room;
            public BattleReturnPlatform(UAOnlineCompatibility compatibility, bool host)
            {
                IsHost = host;
                room = new UAOnlineRoomInfo("room", "Room", "Host", 1, 2,
                    UAOnlineRoomStatus.WaitingForPlayer, "Automatic (QoS)", compatibility, DateTimeOffset.UtcNow);
            }
            public event Action<IReadOnlyList<string>> ActivePlayerNamesChanged { add { } remove { } }
            public bool HasActiveSession { get; private set; }
            public bool IsHost { get; }
            public string ActiveSessionId => HasActiveSession ? "room" : null;
            public int LeaveCalls;
            public readonly TaskCompletionSource<bool> LeaveGate = new TaskCompletionSource<bool>();
            public Task InitializeAsync(string environment, string name, CancellationToken token) => Task.CompletedTask;
            public Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(UAOnlineCompatibility compatibility,
                CancellationToken token) => Task.FromResult<IReadOnlyList<UAOnlineRoomInfo>>(new[] { room });
            public Task<UAOnlineMembership> CreateRoomAsync(string name, string player,
                UAOnlineCompatibility compatibility, CancellationToken token)
            { HasActiveSession = true; return Task.FromResult(new UAOnlineMembership(room, true)); }
            public Task<UAOnlineMembership> JoinRoomAsync(string id, string player,
                UAOnlineCompatibility compatibility, CancellationToken token)
            { HasActiveSession = true; return Task.FromResult(new UAOnlineMembership(room, false)); }
            public Task<UAOnlineMembership> ReconnectAsync(string id, CancellationToken token) =>
                Task.FromException<UAOnlineMembership>(new UAOnlineException(UAOnlineErrorCode.HostLeft, "synthetic"));
            public Task UpdateHostRoomAsync(UAOnlineRoomStatus status, bool locked, CancellationToken token) => Task.CompletedTask;
            public async Task LeaveAsync(CancellationToken token)
            { LeaveCalls++; await LeaveGate.Task; HasActiveSession = false; }
        }

        [UnityTest]
        public System.Collections.IEnumerator BuiltSceneHasOneOwnerAndExactSettings()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                UANetworkBootstrapUI.BootstrapScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("UA Network Bootstrap");
#endif
            yield return null;
            UANetworkBootstrapUI[] ui = UnityEngine.Object
                .FindObjectsByType<UANetworkBootstrapUI>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(ui, Has.Length.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<
                Unity.Netcode.NetworkManager>(FindObjectsInactive.Include,
                FindObjectsSortMode.None), Has.Length.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<
                Unity.Netcode.Transports.UTP.UnityTransport>(
                FindObjectsInactive.Include, FindObjectsSortMode.None),
                Has.Length.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<Canvas>(
                FindObjectsInactive.Include, FindObjectsSortMode.None),
                Has.Length.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<EventSystem>(
                FindObjectsInactive.Include, FindObjectsSortMode.None),
                Has.Length.EqualTo(1));

            Type ownerType = Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp");
            Assert.That(ownerType, Is.Not.Null);
            Component[] owners = Resources.FindObjectsOfTypeAll(ownerType)
                .OfType<Component>().Where(item =>
                    item.gameObject.scene.IsValid()).ToArray();
            Assert.That(owners, Has.Length.EqualTo(1));
            UANetworkRoomSession productionRoom = GetField<
                UANetworkRoomSession>(owners[0], "roomSession");
            Assert.That(productionRoom, Is.Not.Null,
                "The runtime owner must load production Eva Red.json.");
            Assert.That(productionRoom.LocalDeckIdentity.Version, Is.EqualTo(1));
            Assert.That(productionRoom.LocalDeckIdentity.Sha256,
                Is.EqualTo(DeckHash));
            foreach (string field in new[]
            {
                "hostButton", "joinButton", "readyButton", "addressInput",
                "portInput", "statusText"
            })
            {
                Assert.That(GetField<UnityEngine.Object>(ui[0], field),
                    Is.Not.Null, field);
            }
            TMP_Text status = GetField<TMP_Text>(ui[0], "statusText");
            TMP_Text[] statusTexts = SceneManager.GetActiveScene()
                .GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<TMP_Text>(true))
                .Where(text => text.gameObject.name == "Status").ToArray();
            Assert.That(statusTexts, Has.Length.EqualTo(1),
                "Bootstrap must render connection state with one text only.");
            Assert.That(status.font, Is.Not.Null);
            Assert.That(status.font, Is.SameAs(UAModernTheme.BodyFont),
                "Connection status must retain the current UI body font.");
            Assert.That(status.font.fallbackFontAssetTable.Any(font =>
                font != null && font.name.StartsWith("NotoSansJP", StringComparison.Ordinal)), Is.True,
                "The current UI font must retain its CJK fallback for dynamic status text.");
            Component[] components = SceneManager.GetActiveScene()
                .GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Component>(true)).ToArray();
            Assert.That(components.Any(component => component == null), Is.False);
#if UNITY_EDITOR
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Settings.unity",
                "Assets/Scenes/UA/UA Tutorial Bootstrap.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, EditorBuildSettings.scenes.Select(scene => scene.path));
#endif
        }

        private UANetworkRoomSession CreateHostRoom(FakeRoomTransport transport,
            IUAReconnectClock clock = null)
        {
            return new UANetworkRoomSession(transport, CreateRoomDeck(),
                ids => ids.SequenceEqual(CreateRoomDeck().CardIds) ? CreateRoomDeck() : null,
                (host, client) => MatchSetupEngine.Create("bootstrap-test", host, client, 1414),
                () => clock == null ? new UAReconnectService() : new UAReconnectService(clock));
        }

        private UANetworkRoomSession CreateClientRoom(FakeRoomTransport transport)
        {
            return CreateHostRoom(transport);
        }

        private UiFixture CreateUi()
        {
            GameObject root = Track(new GameObject("Bootstrap UI"));
            UANetworkBootstrapUI ui = root.AddComponent<UANetworkBootstrapUI>();
            UiFixture fixture = new UiFixture
            {
                Ui = ui,
                Host = ButtonChild(root, "Host"),
                Join = ButtonChild(root, "Join"),
                Ready = ButtonChild(root, "Ready"),
                Back = ButtonChild(root, "Back"),
                DeckDropdown = DropdownChild(root, "Deck"),
                Address = InputChild(root, "Address"),
                Port = InputChild(root, "Port"),
                Status = TextChild(root, "Status"),
                Session = new FakeBootstrapSession()
            };
            SetField(ui, "hostButton", fixture.Host);
            SetField(ui, "joinButton", fixture.Join);
            SetField(ui, "readyButton", fixture.Ready);
            SetField(ui, "backButton", fixture.Back);
            SetField(ui, "deckDropdown", fixture.DeckDropdown);
            SetField(ui, "addressInput", fixture.Address);
            SetField(ui, "portInput", fixture.Port);
            SetField(ui, "statusText", fixture.Status);
            ui.Bind(fixture.Session, () => { });
            return fixture;
        }

        private GameObject Track(GameObject value)
        {
            cleanup.Add(value);
            return value;
        }

        private Component CreateOwner(string name)
        {
            return Track(new GameObject(name)).AddComponent(Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp", true));
        }

        private static T InvokeOwner<T>(Component owner, string method,
            params object[] arguments)
        {
            MethodInfo target = owner.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(target, Is.Not.Null, method);
            object result = target.Invoke(owner, arguments);
            return result == null ? default : (T)result;
        }

        private static Button ButtonChild(GameObject parent, string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            child.transform.SetParent(parent.transform);
            return child.GetComponent<Button>();
        }

        private static InputField InputChild(GameObject parent, string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(InputField));
            child.transform.SetParent(parent.transform);
            Text text = TextChild(child, "Text");
            InputField input = child.GetComponent<InputField>();
            input.textComponent = text;
            return input;
        }

        private static TMP_Dropdown DropdownChild(GameObject parent,
            string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(TMP_Dropdown));
            child.transform.SetParent(parent.transform);
            return child.GetComponent<TMP_Dropdown>();
        }

        private static Text TextChild(GameObject parent, string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text));
            child.transform.SetParent(parent.transform);
            return child.GetComponent<Text>();
        }

        private static MatchState CreateState()
        {
            var definition = new CardDefinition("UA44BT/EVA-1-001C",
                CardType.Character, 3000, 0, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                string.Empty, new[] { Keyword.Step }, "Network test", null,
                0, 1);
            string[] ids = Enumerable.Repeat(definition.CardId, 30).ToArray();
            var deck = new EvaRedDeckDefinition(ids,
                new Dictionary<string, CardDefinition>
                {
                    [definition.CardId] = definition
                }, DeckHash);
            return MatchSetupEngine.Create("bootstrap-test", deck, deck, 1414);
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            return (T)field.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private static Type DeckStoreType()
        {
            Type store = Type.GetType("UADeckFileStore, Assembly-CSharp");
            Assert.That(store, Is.Not.Null,
                "Task 3 requires the shared UA deck file store.");
            return store;
        }

        private static void SetDeckStoreFolderOverride(Type store,
            string folder)
        {
            FieldInfo overrideFolder = store.GetField(
                "FolderOverrideForTests", BindingFlags.Static |
                BindingFlags.NonPublic);
            Assert.That(overrideFolder, Is.Not.Null,
                "FolderOverrideForTests must remain non-public.");
            overrideFolder.SetValue(null, folder);
        }

        private static void ResetDeckStoreFolderOverride()
        {
            Type store = Type.GetType("UADeckFileStore, Assembly-CSharp");
            FieldInfo overrideFolder = store?.GetField(
                "FolderOverrideForTests", BindingFlags.Static |
                BindingFlags.NonPublic);
            overrideFolder?.SetValue(null, null);
        }

        private static void AssertRejected(string json)
        {
            Assert.That(UARoomMessageCodec.TryDeserialize(
                System.Text.Encoding.UTF8.GetBytes(json), out _), Is.False,
                json);
        }

        private static IEnumerable<TestCaseData> ExactRoomWireShapes()
        {
            foreach (RoomWireShape shape in RoomWireShapes())
            {
                yield return new TestCaseData(BuildWire(shape.Fields),
                    (int)shape.Kind).SetName(
                        "RoomCodec_Accepts_" + shape.Name);
            }
        }

        private static IEnumerable<TestCaseData> MissingRequiredRoomWireShapes()
        {
            foreach (RoomWireShape shape in RoomWireShapes())
            {
                foreach (string required in shape.Required)
                {
                    var fields = new Dictionary<string, string>(shape.Fields);
                    fields.Remove(required);
                    yield return new TestCaseData(BuildWire(fields)).SetName(
                        $"RoomCodec_Rejects_{shape.Name}_Missing_{required}");
                }
            }
        }

        private static IEnumerable<TestCaseData> ExplicitNullRoomWireShapes()
        {
            string[] allFields =
            {
                "version", "kind", "seat", "deckVersion", "sha256",
                "accepted", "status", "cardIds"
            };
            foreach (RoomWireShape shape in RoomWireShapes())
            {
                foreach (string field in allFields)
                {
                    var fields = new Dictionary<string, string>(shape.Fields)
                    {
                        [field] = "null"
                    };
                    yield return new TestCaseData(BuildWire(fields)).SetName(
                        $"RoomCodec_Rejects_{shape.Name}_Null_{field}");
                }
            }
        }

        private static IEnumerable<TestCaseData> WrongTokenTypeRoomWireShapes()
        {
            foreach (string field in new[] { "version", "kind", "seat" })
            {
                foreach (string value in new[] { "\"1\"", "true", "1.0" })
                {
                    yield return WrongTypeCase("Ready", field, value,
                        RoomWireShapes().Single(item => item.Name == "Ready"));
                }
            }
            RoomWireShape deck = RoomWireShapes().Single(item =>
                item.Name == "Deck");
            foreach (string value in new[] { "\"1\"", "true", "1.0" })
                yield return WrongTypeCase("Deck", "deckVersion", value, deck);
            foreach (string field in new[] { "sha256", "status" })
            {
                RoomWireShape shape = RoomWireShapes().Single(item =>
                    item.Name == (field == "sha256" ? "Deck" : "Error"));
                foreach (string value in new[] { "1", "true" })
                    yield return WrongTypeCase(shape.Name, field, value, shape);
            }
            RoomWireShape validation = RoomWireShapes().Single(item =>
                item.Name == "Validation");
            foreach (string value in new[] { "\"true\"", "1" })
                yield return WrongTypeCase("Validation", "accepted", value,
                    validation);
        }

        private static TestCaseData WrongTypeCase(string shapeName,
            string field, string value, RoomWireShape shape)
        {
            var fields = new Dictionary<string, string>(shape.Fields)
            {
                [field] = value
            };
            return new TestCaseData(BuildWire(fields)).SetName(
                $"RoomCodec_Rejects_{shapeName}_{field}_{value}");
        }

        private static RoomWireShape[] RoomWireShapes()
        {
            return new[]
            {
                new RoomWireShape("Deck", UARoomMessageKind.Deck,
                    new Dictionary<string, string>
                    {
                        ["version"] = "1", ["kind"] = "1", ["seat"] = "1",
                        ["deckVersion"] = "1", ["sha256"] = "\"" +
                            DeckHash + "\"",
                        ["cardIds"] = CardIdsJson(CreateRoomDeck().CardIds)
                    }, "version", "kind", "seat", "deckVersion", "sha256", "cardIds"),
                new RoomWireShape("Ready", UARoomMessageKind.Ready,
                    new Dictionary<string, string>
                    {
                        ["version"] = "1", ["kind"] = "2", ["seat"] = "1"
                    }, "version", "kind", "seat"),
                new RoomWireShape("Validation", UARoomMessageKind.Validation,
                    new Dictionary<string, string>
                    {
                        ["version"] = "1", ["kind"] = "3", ["seat"] = "1",
                        ["accepted"] = "true"
                    }, "version", "kind", "seat", "accepted"),
                new RoomWireShape("Start", UARoomMessageKind.Start,
                    new Dictionary<string, string>
                    {
                        ["version"] = "1", ["kind"] = "4", ["seat"] = "0"
                    }, "version", "kind", "seat"),
                new RoomWireShape("Error", UARoomMessageKind.Error,
                    new Dictionary<string, string>
                    {
                        ["version"] = "1", ["kind"] = "5", ["seat"] = "1",
                        ["status"] = "\"error\""
                    }, "version", "kind", "seat", "status")
            };
        }

        private static string BuildWire(Dictionary<string, string> fields)
        {
            return "{" + string.Join(",", fields.Select(item =>
                "\"" + item.Key + "\":" + item.Value)) + "}";
        }

        private sealed class RoomWireShape
        {
            public RoomWireShape(string name, UARoomMessageKind kind,
                Dictionary<string, string> fields, params string[] required)
            {
                Name = name;
                Kind = kind;
                Fields = fields;
                Required = required;
            }

            public string Name { get; }
            public UARoomMessageKind Kind { get; }
            public Dictionary<string, string> Fields { get; }
            public string[] Required { get; }
        }

        private sealed class FakeBootstrapSession : IUANetworkBootstrapSession
        {
            public UARoomPhase Phase => UARoomPhase.NotConnected;
            public event Action<UARoomPhase> PhaseChanged { add { } remove { } }
            public bool AttachHost() => true;
            public bool AttachClient() => true;
            public bool IsConnected { get; private set; }
            public bool CanReady { get; private set; }
            public string Status { get; private set; } = "Not connected";
            public List<ushort> HostStarts { get; } = new List<ushort>();
            public List<(string, ushort)> ClientStarts { get; } =
                new List<(string, ushort)>();
            public int ReadyCalls { get; private set; }
            public event Action<string> StatusChanged;
            public event Action MatchStarting;

            public bool StartHost(ushort port)
            {
                HostStarts.Add(port);
                return true;
            }

            public bool StartClient(string address, ushort port)
            {
                ClientStarts.Add((address, port));
                return true;
            }

            public bool SetReady()
            {
                ReadyCalls++;
                return true;
            }

            public void SetState(bool connected, bool canReady, string status)
            {
                IsConnected = connected;
                CanReady = canReady;
                Status = status;
                StatusChanged?.Invoke(status);
            }

            public void RaiseMatchStarting()
            {
                MatchStarting?.Invoke();
            }

            public void Dispose() { }
        }

        private sealed class FakeRoomTransport : IUARoomTransport
        {
            public ulong ServerClientId => 0;
            public bool IsHost { get; set; }
            public bool IsClient { get; set; }
            public ulong? ExistingRemote { get; set; }
            public int AttachHostCalls { get; private set; }
            public int StartHostCalls { get; private set; }
            public List<UAReconnectMessage> ReconnectMessages { get; } =
                new List<UAReconnectMessage>();
            public List<UARoomMessage> RoomToServer { get; } =
                new List<UARoomMessage>();
            public List<RoomDelivery> RoomToClients { get; } =
                new List<RoomDelivery>();
            public List<string> SceneLoads { get; } = new List<string>();
            public bool RoomSendSucceeds { get; set; } = true;
            public bool SceneLoadSucceeds { get; set; } = true;
            public bool Disposed { get; private set; }
            public Action<UARoomMessage> BeforeRoomSend { get; set; }

            public event Action<ulong> ClientConnected;
            public event Action<ulong> ClientDisconnected;
            public event Action<ulong, byte[]> CommandReceived;
            public event Action<ulong, byte[]> SnapshotReceived;
            public event Action<ulong, byte[]> RejectionReceived;
            public event Action<ulong, UAReconnectMessage>
                ReconnectMessageReceived;
            public event Action<ulong, UARoomMessage> RoomMessageReceived;

            public bool StartHost(ushort port)
            {
                StartHostCalls++;
                IsHost = port != 0;
                IsClient = IsHost;
                return IsHost;
            }

            public bool StartClient(string address, ushort port)
            {
                IsClient = !string.IsNullOrWhiteSpace(address) && port != 0;
                return IsClient;
            }

            public bool SendCommandToServer(byte[] payload) => true;
            public bool AttachHost()
            {
                AttachHostCalls++;
                if (!IsHost) return false;
                Connect(ServerClientId);
                if (ExistingRemote.HasValue) Connect(ExistingRemote.Value);
                return true;
            }
            public bool AttachClient()
            {
                if (!IsClient) return false;
                Connect(ServerClientId);
                return true;
            }
            public void SetExternalReconnectHandler(Func<bool> handler) { }
            public void SendSnapshot(ulong clientId, byte[] payload) { }
            public void SendRejection(ulong clientId, byte[] payload) { }
            public bool SendReconnectToServer(UAReconnectMessage message) =>
                true;
            public bool SendReconnect(ulong clientId,
                UAReconnectMessage message)
            {
                ReconnectMessages.Add(message);
                return true;
            }
            public bool RestartClient() => false;
            public void DisconnectClient(ulong clientId) { }
            public bool SendRoomMessageToServer(UARoomMessage message)
            {
                RoomToServer.Add(message);
                return true;
            }

            public bool SendRoomMessage(ulong clientId, UARoomMessage message)
            {
                BeforeRoomSend?.Invoke(message);
                RoomToClients.Add(new RoomDelivery(clientId, message));
                return RoomSendSucceeds;
            }

            public bool TryLoadScene(string sceneName)
            {
                SceneLoads.Add(sceneName);
                return SceneLoadSucceeds;
            }

            public void Connect(ulong clientId) =>
                ClientConnected?.Invoke(clientId);
            public void Disconnect(ulong clientId) =>
                ClientDisconnected?.Invoke(clientId);
            public void ReceiveRoom(ulong clientId, UARoomMessage message) =>
                RoomMessageReceived?.Invoke(clientId, message);
            public void ReceiveReconnect(ulong clientId, UAReconnectMessage message) =>
                ReconnectMessageReceived?.Invoke(clientId, message);
            public void Dispose() => Disposed = true;
        }

        private readonly struct RoomDelivery
        {
            public RoomDelivery(ulong clientId, UARoomMessage message)
            {
                ClientId = clientId;
                Message = message;
            }

            public ulong ClientId { get; }
            public UARoomMessage Message { get; }
        }

        private sealed class UiFixture
        {
            public UANetworkBootstrapUI Ui;
            public Button Host;
            public Button Join;
            public Button Ready;
            public Button Back;
            public TMP_Dropdown DeckDropdown;
            public InputField Address;
            public InputField Port;
            public Text Status;
            public FakeBootstrapSession Session;
        }

        private sealed class TemporaryDeckFolder : IDisposable
        {
            private TemporaryDeckFolder(string path)
            {
                Path = path;
            }

            public string Path { get; }

            public static TemporaryDeckFolder Create(params string[] fileNames)
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                    "fyp-ua-deck-tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                foreach (string fileName in fileNames)
                {
                    File.WriteAllText(System.IO.Path.Combine(path, fileName), "{}");
                }
                return new TemporaryDeckFolder(path);
            }

            public void Dispose()
            {
                if (Directory.Exists(Path))
                    Directory.Delete(Path, true);
            }
        }
    }
}
