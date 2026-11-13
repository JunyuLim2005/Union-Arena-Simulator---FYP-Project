using System;
using System.Globalization;
using NUnit.Framework;

namespace FYP.UA.Networking.Tests
{
    public sealed class UAOnlineModelsTests
    {
        [TestCase("  EVA-01  ", 32, "EVA-01")]
        [TestCase("玩家-1234", 20, "玩家-1234")]
        [TestCase("  Room  ", 4, "Room")]
        public void NameValidationTrimsValidPlainText(
            string source, int maximum, string expected)
        {
            Assert.That(UAOnlineInput.TryNormalizeName(source, maximum,
                out string normalized), Is.True);
            Assert.That(normalized, Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("<b>room</b>")]
        [TestCase("room<")]
        [TestCase("room>")]
        [TestCase("line\nbreak")]
        [TestCase("line\rbreak")]
        [TestCase("line\tbreak")]
        [TestCase("line\0break")]
        [TestCase("line\u007fbreak")]
        public void NameValidationRejectsEmptyRichTextAndControls(string source)
        {
            Assert.That(UAOnlineInput.TryNormalizeName(source, 32, out _),
                Is.False);
        }

        [TestCase("Room", 3)]
        [TestCase("Room", 0)]
        [TestCase("Room", -1)]
        public void NameValidationRejectsNamesOutsideLengthLimit(
            string source, int maximum)
        {
            Assert.That(UAOnlineInput.TryNormalizeName(source, maximum, out _),
                Is.False);
        }

        [Test]
        public void CompatibilityKeyIsStableAndPreservesAllFields()
        {
            UAOnlineCompatibility value = Compatibility();
            Assert.That(value.BuildVersion, Is.EqualTo("1.0.0"));
            Assert.That(value.NetworkProtocolVersion, Is.EqualTo(1));
            Assert.That(value.RulesVersion, Is.EqualTo("rules-jp-1"));
            Assert.That(value.CardCatalogVersion, Is.EqualTo("cards-2026-10"));
            Assert.That(value.Key,
                Is.EqualTo("1.0.0|1|rules-jp-1|cards-2026-10"));
            Assert.That(value.IsCompatibleWith(Compatibility()), Is.True);
            Assert.That(value.IsCompatibleWith(null), Is.False);
        }

        [TestCase("2.0.0", 1, "rules-jp-1", "cards-2026-10")]
        [TestCase("1.0.0", 2, "rules-jp-1", "cards-2026-10")]
        [TestCase("1.0.0", 1, "rules-jp-2", "cards-2026-10")]
        [TestCase("1.0.0", 1, "rules-jp-1", "cards-2026-11")]
        [TestCase("1.0.0", 1, "RULES-JP-1", "cards-2026-10")]
        public void EveryCompatibilityFieldParticipates(
            string build, int protocol, string rules, string catalog)
        {
            UAOnlineCompatibility value = Compatibility();
            var other = new UAOnlineCompatibility(build, protocol, rules, catalog);
            Assert.That(value.IsCompatibleWith(other), Is.False);
            Assert.That(other.Key, Is.Not.EqualTo(value.Key));
        }

        [Test]
        public void CompatibilityKeyDoesNotUseCurrentCulture()
        {
            CultureInfo original = CultureInfo.CurrentCulture;
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NegativeSign = "negative";
            try
            {
                CultureInfo.CurrentCulture = culture;
                var value = new UAOnlineCompatibility("build", -1, "rules", "cards");
                Assert.That(value.Key, Is.EqualTo("build|-1|rules|cards"));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [TestCase(UAOnlineRoomStatus.Creating, false)]
        [TestCase(UAOnlineRoomStatus.WaitingForPlayer, true)]
        [TestCase(UAOnlineRoomStatus.ValidatingDecks, false)]
        [TestCase(UAOnlineRoomStatus.WaitingForReady, false)]
        [TestCase(UAOnlineRoomStatus.InMatch, false)]
        [TestCase(UAOnlineRoomStatus.Closing, false)]
        public void RoomIsJoinableOnlyWhileCompatibleWaitingAndNotFull(UAOnlineRoomStatus status,
            bool expected)
        {
            Assert.That(Room(1, 2, status).CanJoin(Compatibility()),
                Is.EqualTo(expected));
            Assert.That(Room(2, 2, status).CanJoin(Compatibility()), Is.False);
            Assert.That(Room(1, 2, status).CanJoin(new UAOnlineCompatibility(
                "incompatible", 1, "rules-jp-1", "cards-2026-10")), Is.False);
        }

        [TestCase(2, 2)]
        [TestCase(3, 2)]
        public void FullRoomCannotBeJoined(int playerCount, int maximum)
        {
            Assert.That(Room(playerCount, maximum).CanJoin(Compatibility()),
                Is.False);
        }

        [Test]
        public void IncompatibleRoomCannotBeJoined()
        {
            var other = new UAOnlineCompatibility(
                "1.0.0", 2, "rules-jp-1", "cards-2026-10");
            Assert.That(Room().CanJoin(other), Is.False);
            Assert.That(Room().CanJoin(null), Is.False);
        }

        [Test]
        public void RoomPreservesItsMetadata()
        {
            UAOnlineRoomInfo room = Room();
            Assert.That(room.Id, Is.EqualTo("id"));
            Assert.That(room.Name, Is.EqualTo("Room"));
            Assert.That(room.HostName, Is.EqualTo("Host"));
            Assert.That(room.PlayerCount, Is.EqualTo(1));
            Assert.That(room.MaxPlayers, Is.EqualTo(2));
            Assert.That(room.Status, Is.EqualTo(UAOnlineRoomStatus.WaitingForPlayer));
            Assert.That(room.Region, Is.EqualTo("asia"));
            Assert.That(room.Compatibility.IsCompatibleWith(Compatibility()),
                Is.True);
            Assert.That(room.Created, Is.EqualTo(DateTimeOffset.UnixEpoch));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MembershipPreservesRoomAndHostRole(bool isHost)
        {
            UAOnlineRoomInfo room = Room();
            var membership = new UAOnlineMembership(room, isHost);
            Assert.That(membership.Room, Is.SameAs(room));
            Assert.That(membership.IsHost, Is.EqualTo(isHost));
        }

        [Test]
        public void OnlineExceptionPreservesCodeMessageAndInnerException()
        {
            var inner = new InvalidOperationException("service failed");
            var error = new UAOnlineException(
                UAOnlineErrorCode.ServiceUnavailable, "Unavailable", inner);
            Assert.That(error.Code, Is.EqualTo(UAOnlineErrorCode.ServiceUnavailable));
            Assert.That(error.Message, Is.EqualTo("Unavailable"));
            Assert.That(error.InnerException, Is.SameAs(inner));
            Assert.That(new UAOnlineException(UAOnlineErrorCode.InvalidInput,
                "Invalid").InnerException, Is.Null);
        }

        private static UAOnlineCompatibility Compatibility()
        {
            return new UAOnlineCompatibility(
                "1.0.0", 1, "rules-jp-1", "cards-2026-10");
        }

        private static UAOnlineRoomInfo Room(int playerCount = 1,
            int maximum = 2,
            UAOnlineRoomStatus status = UAOnlineRoomStatus.WaitingForPlayer)
        {
            return new UAOnlineRoomInfo("id", "Room", "Host", playerCount,
                maximum, status, "asia", Compatibility(), DateTimeOffset.UnixEpoch);
        }
    }
}
