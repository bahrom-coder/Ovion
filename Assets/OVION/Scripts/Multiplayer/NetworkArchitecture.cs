using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    // ---------------------------------------------------------------------------------------------
    // MULTIPLAYER PREPARATION (NOT A WORKING MULTIPLAYER IMPLEMENTATION)
    //
    // V1 is single-player. These types define the seams a 2–4 player co-op implementation will use:
    //  * NetworkSession.Role tells gameplay code whether it is authoritative (Offline/Host) or a client.
    //  * Gameplay-changing actions are expressed as commands (PlayerCommand) so a client can send them
    //    to the host instead of executing them locally.
    //  * INetworkTransport abstracts the wire (Netcode for GameObjects, Steam, etc. can implement it).
    //  * OfflineTransport loops commands straight back, which is what V1 uses.
    // Nothing here opens sockets or claims to synchronise anything.
    // ---------------------------------------------------------------------------------------------

    public enum NetworkRole { Offline, Host, Client }

    public enum PlayerCommandType : byte { None, PlaceBuilding, RemoveBuilding, CastSpell, HitResource, PickupItem, Craft }

    /// <summary>Serializable description of a gameplay action, the unit of future network replication.</summary>
    [Serializable]
    public struct PlayerCommand
    {
        public int playerId;
        public PlayerCommandType type;
        public string id;          // spell id, recipe id, piece id…
        public Vector3 position;
        public Quaternion rotation;
        public long target;        // node key / building instance id
        public uint sequence;
    }

    public interface INetworkTransport
    {
        NetworkRole Role { get; }
        bool IsConnected { get; }
        /// <summary>Sends a command to the authority (host). Offline transport executes it immediately.</summary>
        void SendToAuthority(in PlayerCommand command);
        event Action<PlayerCommand> CommandReceived;
        void Shutdown();
    }

    /// <summary>Single-player transport: every command is "received" by the local authority at once.</summary>
    public sealed class OfflineTransport : INetworkTransport
    {
        public NetworkRole Role => NetworkRole.Offline;
        public bool IsConnected => true;
        public event Action<PlayerCommand> CommandReceived;
        public void SendToAuthority(in PlayerCommand command) => CommandReceived?.Invoke(command);
        public void Shutdown() => CommandReceived = null;
    }

    /// <summary>Session-wide network facade.</summary>
    public static class NetworkSession
    {
        public static INetworkTransport Transport { get; private set; } = new OfflineTransport();
        public static NetworkRole Role => Transport.Role;
        /// <summary>True when this process owns the simulation (offline or host).</summary>
        public static bool IsAuthority => Role != NetworkRole.Client;
        public const int LocalPlayerId = 0;
        public const int MaxPlayers = 4;

        private static uint _sequence;
        private static readonly List<PlayerCommand> RecentLog = new List<PlayerCommand>(64);

        /// <summary>Last commands (debugging aid and a future basis for rollback/replay).</summary>
        public static IReadOnlyList<PlayerCommand> Recent => RecentLog;

        public static void UseTransport(INetworkTransport transport)
        {
            Transport?.Shutdown();
            Transport = transport ?? new OfflineTransport();
        }

        /// <summary>Records a locally executed command (in offline mode the action already ran).</summary>
        public static void Record(PlayerCommandType type, string id, Vector3 position, long target = 0)
        {
            var cmd = new PlayerCommand
            {
                playerId = LocalPlayerId,
                type = type,
                id = id,
                position = position,
                rotation = Quaternion.identity,
                target = target,
                sequence = ++_sequence
            };
            if (RecentLog.Count >= 64) RecentLog.RemoveAt(0);
            RecentLog.Add(cmd);
            Transport.SendToAuthority(cmd);
        }

        public static void Reset()
        {
            UseTransport(new OfflineTransport());
            RecentLog.Clear();
            _sequence = 0;
        }
    }
}
