using System;
using System.Globalization;

namespace FYP.UA.Networking
{
    public enum UAOnlineSessionState
    {
        Uninitialized, Initializing, Browsing, Creating, Joining,
        InRoom, Reconnecting, Leaving
    }

    public enum UAOnlineRoomStatus
    {
        Creating, WaitingForPlayer, ValidatingDecks,
        WaitingForReady, InMatch, Closing
    }

    public enum UAOnlineErrorCode
    {
        InitializationFailed, SignInFailed, QueryFailed, RoomClosed,
        RoomFull, IncompatibleVersion, RelayFailed, ConnectionFailed,
        Timeout, HostLeft, ServiceUnavailable, InvalidInput
    }

    public sealed class UAOnlineCompatibility
    {
        public UAOnlineCompatibility(string buildVersion,
            int networkProtocolVersion, string rulesVersion,
            string cardCatalogVersion)
        {
            BuildVersion = buildVersion;
            NetworkProtocolVersion = networkProtocolVersion;
            RulesVersion = rulesVersion;
            CardCatalogVersion = cardCatalogVersion;
            Key = buildVersion + "|" +
                networkProtocolVersion.ToString(CultureInfo.InvariantCulture) +
                "|" + rulesVersion + "|" + cardCatalogVersion;
        }

        public string BuildVersion { get; }
        public int NetworkProtocolVersion { get; }
        public string RulesVersion { get; }
        public string CardCatalogVersion { get; }
        public string Key { get; }

        public bool IsCompatibleWith(UAOnlineCompatibility other)
        {
            return other != null &&
                string.Equals(BuildVersion, other.BuildVersion,
                    StringComparison.Ordinal) &&
                NetworkProtocolVersion == other.NetworkProtocolVersion &&
                string.Equals(RulesVersion, other.RulesVersion,
                    StringComparison.Ordinal) &&
                string.Equals(CardCatalogVersion, other.CardCatalogVersion,
                    StringComparison.Ordinal);
        }
    }

    public sealed class UAOnlineRoomInfo
    {
        public UAOnlineRoomInfo(string id, string name, string hostName,
            int playerCount, int maxPlayers, UAOnlineRoomStatus status,
            string region, UAOnlineCompatibility compatibility,
            DateTimeOffset created)
        {
            Id = id;
            Name = name;
            HostName = hostName;
            PlayerCount = playerCount;
            MaxPlayers = maxPlayers;
            Status = status;
            Region = region;
            Compatibility = compatibility;
            Created = created;
        }

        public string Id { get; }
        public string Name { get; }
        public string HostName { get; }
        public int PlayerCount { get; }
        public int MaxPlayers { get; }
        public UAOnlineRoomStatus Status { get; }
        public string Region { get; }
        public UAOnlineCompatibility Compatibility { get; }
        public DateTimeOffset Created { get; }

        public bool CanJoin(UAOnlineCompatibility local)
        {
            return Status == UAOnlineRoomStatus.WaitingForPlayer &&
                PlayerCount < MaxPlayers && Compatibility != null &&
                Compatibility.IsCompatibleWith(local);
        }
    }

    public sealed class UAOnlineMembership
    {
        public UAOnlineMembership(UAOnlineRoomInfo room, bool isHost)
        {
            Room = room;
            IsHost = isHost;
        }

        public UAOnlineRoomInfo Room { get; }
        public bool IsHost { get; }
    }

    public sealed class UAOnlineException : Exception
    {
        public UAOnlineException(UAOnlineErrorCode code, string message,
            Exception innerException = null) : base(message, innerException)
        {
            Code = code;
        }

        public UAOnlineErrorCode Code { get; }
    }

    public static class UAOnlineInput
    {
        public static bool TryNormalizeName(
            string value, int maximumLength, out string normalized)
        {
            normalized = string.Empty;
            if (value == null)
                return false;

            string candidate = value.Trim();
            if (candidate.Length == 0 || candidate.Length > maximumLength)
                return false;

            foreach (char character in candidate)
            {
                if (char.IsControl(character) || character == '<' ||
                    character == '>')
                    return false;
            }

            normalized = candidate;
            return true;
        }
    }
}
