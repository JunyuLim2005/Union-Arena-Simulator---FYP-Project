using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using FYP.UA.MatchCore;

namespace FYP.UA.Networking
{
    internal interface IUAReconnectClock
    {
        DateTimeOffset UtcNow { get; }
    }

    internal sealed class UASystemReconnectClock : IUAReconnectClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    internal readonly struct ReconnectGrant
    {
        internal ReconnectGrant(PlayerId player, string token, TimeSpan ttl)
        {
            Player = player;
            Token = token;
            Ttl = ttl;
        }

        public PlayerId Player { get; }
        public string Token { get; }
        public TimeSpan Ttl { get; }
    }

    internal readonly struct ReconnectResult
    {
        internal ReconnectResult(bool accepted, PlayerId player,
            ulong clientId, ReconnectGrant nextGrant)
        {
            Accepted = accepted;
            Player = player;
            ClientId = clientId;
            NextGrant = nextGrant;
        }

        public bool Accepted { get; }
        public PlayerId Player { get; }
        public ulong ClientId { get; }
        public ReconnectGrant NextGrant { get; }

        internal static ReconnectResult Rejected => new ReconnectResult(
            false, default, 0, default);
    }

    internal sealed class UAReconnectService
    {
        private const int TokenBytes = 16;
        private readonly IUAReconnectClock clock;
        private readonly Dictionary<int, TokenRecord> records =
            new Dictionary<int, TokenRecord>();

        public UAReconnectService()
            : this(new UASystemReconnectClock())
        {
        }

        internal UAReconnectService(IUAReconnectClock clock)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        internal DateTimeOffset UtcNow => clock.UtcNow;

        public ReconnectGrant Issue(PlayerId player, TimeSpan ttl)
        {
            if (player.Value < 0 || player.Value > 1)
                throw new ArgumentOutOfRangeException(nameof(player));
            if (ttl <= TimeSpan.Zero || ttl > TimeSpan.FromMinutes(5))
                throw new ArgumentOutOfRangeException(nameof(ttl));

            byte[] tokenBytes = new byte[TokenBytes];
            RandomNumberGenerator.Fill(tokenBytes);
            string token = ToLowerHex(tokenBytes);
            byte[] verificationHash = Hash(tokenBytes);
            if (records.TryGetValue(player.Value, out TokenRecord record))
            {
                record.PreviousVerificationHash = record.VerificationHash;
                record.VerificationHash = verificationHash;
                if (!record.Active)
                    record.Ttl = ttl;
                ttl = record.Ttl;
            }
            else
                records[player.Value] = new TokenRecord(player,
                    verificationHash, ttl);
            CryptographicOperations.ZeroMemory(tokenBytes);
            return new ReconnectGrant(player, token, ttl);
        }

        internal bool Activate(PlayerId player)
        {
            if (!records.TryGetValue(player.Value, out TokenRecord record))
                return false;
            if (!record.Active)
                record.Activate(clock.UtcNow);
            return true;
        }

        public ReconnectResult TryRebind(string token, ulong clientId)
        {
            if (!TryDecodeToken(token, out byte[] tokenBytes))
                return ReconnectResult.Rejected;
            byte[] presentedHash = Hash(tokenBytes);
            CryptographicOperations.ZeroMemory(tokenBytes);
            try
            {
                foreach (TokenRecord record in records.Values)
                {
                    bool matchesCurrent = CryptographicOperations.FixedTimeEquals(
                        presentedHash, record.VerificationHash);
                    bool matchesPrevious = record.PreviousVerificationHash != null &&
                        CryptographicOperations.FixedTimeEquals(presentedHash,
                            record.PreviousVerificationHash);
                    if (!matchesCurrent && !matchesPrevious)
                        continue;
                    if (record.Player.Value != 1 || !record.Active ||
                        clock.UtcNow > record.ExpiresAt)
                        return ReconnectResult.Rejected;

                    PlayerId player = record.Player;
                    records.Remove(player.Value);
                    ReconnectGrant next = Issue(player, record.Ttl);
                    return new ReconnectResult(true, player, clientId, next);
                }
                return ReconnectResult.Rejected;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(presentedHash);
            }
        }

        internal bool IsExpired(PlayerId player)
        {
            return records.TryGetValue(player.Value, out TokenRecord record) &&
                record.Active && clock.UtcNow > record.ExpiresAt;
        }

        private static bool TryDecodeToken(string token, out byte[] bytes)
        {
            bytes = null;
            if (token == null || token.Length != TokenBytes * 2)
                return false;
            var decoded = new byte[TokenBytes];
            for (int index = 0; index < decoded.Length; index++)
            {
                int high = LowerHexValue(token[index * 2]);
                int low = LowerHexValue(token[index * 2 + 1]);
                if (high < 0 || low < 0)
                {
                    CryptographicOperations.ZeroMemory(decoded);
                    return false;
                }
                decoded[index] = (byte)(high * 16 + low);
            }
            bytes = decoded;
            return true;
        }

        private static string ToLowerHex(byte[] bytes)
        {
            char[] characters = new char[bytes.Length * 2];
            const string alphabet = "0123456789abcdef";
            for (int index = 0; index < bytes.Length; index++)
            {
                characters[index * 2] = alphabet[bytes[index] >> 4];
                characters[index * 2 + 1] = alphabet[bytes[index] & 15];
            }
            return new string(characters);
        }

        private static byte[] Hash(byte[] bytes)
        {
            using SHA256 sha256 = SHA256.Create();
            return sha256.ComputeHash(bytes);
        }

        private static int LowerHexValue(char value)
        {
            if (value >= '0' && value <= '9')
                return value - '0';
            if (value >= 'a' && value <= 'f')
                return value - 'a' + 10;
            return -1;
        }

        private sealed class TokenRecord
        {
            internal TokenRecord(PlayerId player, byte[] verificationHash,
                TimeSpan ttl)
            {
                Player = player;
                VerificationHash = verificationHash;
                Ttl = ttl;
            }

            internal PlayerId Player;
            internal byte[] VerificationHash;
            internal byte[] PreviousVerificationHash;
            internal TimeSpan Ttl;
            internal bool Active;
            internal DateTimeOffset ExpiresAt;

            internal void Activate(DateTimeOffset now)
            {
                Active = true;
                ExpiresAt = now + Ttl;
            }
        }
    }
}
