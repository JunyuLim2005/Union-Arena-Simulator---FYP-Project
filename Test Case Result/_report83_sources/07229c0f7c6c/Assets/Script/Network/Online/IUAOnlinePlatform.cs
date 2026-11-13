using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FYP.UA.Networking
{
    public interface IUAOnlinePlatform
    {
        event Action<IReadOnlyList<string>> ActivePlayerNamesChanged;
        bool HasActiveSession { get; }
        bool IsHost { get; }
        string ActiveSessionId { get; }
        Task InitializeAsync(string environmentName, string displayName,
            CancellationToken token);
        Task<IReadOnlyList<UAOnlineRoomInfo>> QueryRoomsAsync(
            UAOnlineCompatibility compatibility, CancellationToken token);
        Task<UAOnlineMembership> CreateRoomAsync(string roomName,
            string displayName, UAOnlineCompatibility compatibility,
            CancellationToken token);
        Task<UAOnlineMembership> JoinRoomAsync(string roomId,
            string displayName, UAOnlineCompatibility compatibility,
            CancellationToken token);
        Task<UAOnlineMembership> ReconnectAsync(
            string roomId, CancellationToken token);
        Task UpdateHostRoomAsync(UAOnlineRoomStatus status,
            bool isLocked, CancellationToken token);
        Task LeaveAsync(CancellationToken token);
    }
}
