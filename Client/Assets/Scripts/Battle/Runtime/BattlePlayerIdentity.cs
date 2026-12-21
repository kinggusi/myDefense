using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fusion;

namespace MyDefense.Battle.Runtime
{
    public sealed class BattlePlayerIdentity
    {
        public PlayerRef PlayerRef { get; }
        public string UserId { get; }
        public int PlayerSlot { get; }

        internal BattlePlayerIdentity(PlayerRef playerRef, string userId, int playerSlot)
        {
            PlayerRef = playerRef;
            UserId = userId;
            PlayerSlot = playerSlot;
        }
    }

    public sealed class BattlePlayerRoster
    {
        private readonly Dictionary<PlayerRef, BattlePlayerIdentity> _byPlayer = new();
        private readonly Dictionary<string, BattlePlayerIdentity> _byUser = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _reservedSlots = new(StringComparer.Ordinal);
        internal bool AlphaClientAbandoned { get; private set; }

        internal void BlockAlphaClient() => AlphaClientAbandoned = true;

        public int Count => _byPlayer.Count;
        public IReadOnlyList<BattlePlayerIdentity> Players => _byPlayer.Values.OrderBy(identity => identity.PlayerSlot).ToList();
        public event Action PlayersChanged;

        internal void ReserveAlphaSlots(string host, string client)
        {
            if (_byPlayer.Count != 0 || _reservedSlots.Count != 0 || string.IsNullOrWhiteSpace(host)
                || string.IsNullOrWhiteSpace(client) || host == client)
                throw new InvalidOperationException("Expected two distinct matched identities and an empty roster.");
            _reservedSlots.Add(host, 1);
            _reservedSlots.Add(client, 2);
        }

        public bool TryAdd(PlayerRef playerRef, string userId, out BattlePlayerIdentity identity)
        {
            identity = null;
            if (!playerRef.IsRealPlayer || string.IsNullOrWhiteSpace(userId))
                return false;
            userId = userId.Trim();
            if (_byPlayer.ContainsKey(playerRef) || _byUser.ContainsKey(userId) || !CanAddUser(userId))
                return false;

            int playerSlot = _reservedSlots.TryGetValue(userId, out int reservedSlot)
                ? reservedSlot
                : AvailableUnreservedSlot();
            if (playerSlot == 0)
                return false;
            identity = new BattlePlayerIdentity(playerRef, userId, playerSlot);
            _byPlayer.Add(playerRef, identity);
            _byUser.Add(userId, identity);
            PlayersChanged?.Invoke();
            return true;
        }

        public bool Disconnect(PlayerRef playerRef)
        {
            if (!_byPlayer.Remove(playerRef, out BattlePlayerIdentity identity))
                return false;
            _byUser.Remove(identity.UserId);
            _reservedSlots[identity.UserId] = identity.PlayerSlot;
            PlayersChanged?.Invoke();
            return true;
        }

        public bool CanAddUser(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return false;
            userId = userId.Trim();
            if (_byUser.ContainsKey(userId)) return false;
            if (_reservedSlots.TryGetValue(userId, out int reservedSlot))
                return !(reservedSlot == 2 && AlphaClientAbandoned)
                    && !_byPlayer.Values.Any(player => player.PlayerSlot == reservedSlot);
            return AvailableUnreservedSlot() != 0;
        }

        public bool Remove(PlayerRef playerRef)
        {
            if (!_byPlayer.Remove(playerRef, out BattlePlayerIdentity identity))
                return false;
            _byUser.Remove(identity.UserId);
            PlayersChanged?.Invoke();
            return true;
        }

        public void Clear()
        {
            AlphaClientAbandoned = false;
            if (_byPlayer.Count == 0 && _reservedSlots.Count == 0) return;
            _byPlayer.Clear();
            _byUser.Clear();
            _reservedSlots.Clear();
            PlayersChanged?.Invoke();
        }

        public bool TryGet(PlayerRef playerRef, out BattlePlayerIdentity identity) => _byPlayer.TryGetValue(playerRef, out identity);

        public bool TryGetByUserId(string userId, out BattlePlayerIdentity identity)
            => _byUser.TryGetValue(userId ?? string.Empty, out identity);

        public bool TryGetByUserIdForSlot(int playerSlot, out BattlePlayerIdentity identity)
        {
            identity = _byPlayer.Values.FirstOrDefault(player => player.PlayerSlot == playerSlot);
            return identity != null;
        }

        private int AvailableUnreservedSlot()
        {
            for (int slot = 1; slot <= 2; slot++)
            {
                if (_byPlayer.Values.Any(player => player.PlayerSlot == slot)) continue;
                if (_reservedSlots.Values.Contains(slot)) continue;
                return slot;
            }
            return 0;
        }
    }

    public static class BattlePlayerIdentityToken
    {
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private const int MaxTokenBytes = 256;

        public static byte[] Encode(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new ArgumentException("A non-empty user ID is required.", nameof(userId));
            byte[] token = StrictUtf8.GetBytes(userId.Trim());
            if (token.Length > MaxTokenBytes)
                throw new ArgumentException("User ID token is too long.", nameof(userId));
            return token;
        }

        public static bool TryDecode(byte[] token, out string userId)
        {
            userId = null;
            if (token == null || token.Length == 0)
                return false;
            try
            {
                if (token.Length > MaxTokenBytes)
                    return false;
                userId = StrictUtf8.GetString(token).Trim();
                return !string.IsNullOrWhiteSpace(userId);
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
        }
    }
}
