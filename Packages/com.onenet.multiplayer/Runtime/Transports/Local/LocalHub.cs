using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneNet.Transport.Local
{
    internal sealed class LocalHub
    {
        public static LocalHub Shared { get; private set; } = new LocalHub();

        private readonly Dictionary<string, LocalRoom> _rooms = new Dictionary<string, LocalRoom>(StringComparer.Ordinal);

        public event Action Changed;

        public int RoomCount => _rooms.Count;

        public bool TryGetRoom(string name, out LocalRoom room) => _rooms.TryGetValue(name ?? string.Empty, out room);

        public Result<LocalRoom> Open(SessionStartArgs args)
        {
            bool random = args.JoinMode == SessionJoinMode.Random || args.JoinMode == SessionJoinMode.RandomOrCreate;
            if (random && string.IsNullOrWhiteSpace(args.SessionName)) return OpenRandom(args);
            if (string.IsNullOrWhiteSpace(args.SessionName)) return OneNetErrors.Session.InvalidName;

            string name = args.SessionName;
            bool exists = _rooms.TryGetValue(name, out var room);

            switch (args.JoinMode)
            {
                case SessionJoinMode.Create:
                    if (exists) return OneNetErrors.Session.RoomExists.With(name);
                    return Result<LocalRoom>.Ok(CreateRoom(args));

                case SessionJoinMode.Join:
                    if (!exists) return OneNetErrors.Session.RoomNotFound.With(name);
                    break;

                default:
                    if (!exists) return Result<LocalRoom>.Ok(CreateRoom(args));
                    break;
            }

            if (!room.IsOpen) return OneNetErrors.Session.RoomNotFound.With($"{name} is closed");
            if (room.IsFull) return OneNetErrors.Session.RoomFull.With(name);
            return Result<LocalRoom>.Ok(room);
        }

        public List<RoomInfo> ListRooms()
        {
            var list = new List<RoomInfo>();
            foreach (var room in _rooms.Values)
                if (room.IsOpen && room.IsVisible && !room.IsFull) list.Add(room.ToInfo());

            list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return list;
        }

        public void Remove(LocalRoom room)
        {
            if (!_rooms.TryGetValue(room.Name, out var current) || current != room) return;

            _rooms.Remove(room.Name);
            NotifyChanged();
        }

        internal void NotifyChanged() => Changed?.Invoke();

        private Result<LocalRoom> OpenRandom(SessionStartArgs args)
        {
            LocalRoom best = null;
            foreach (var room in _rooms.Values)
            {
                if (!room.IsOpen || !room.IsVisible || room.IsFull) continue;
                if (!RoomProperties.Matches(room.Properties, args.Properties)) continue;

                // Fill the fullest room first so players meet quickly.
                if (best == null ||
                    room.PlayerCount > best.PlayerCount ||
                    room.PlayerCount == best.PlayerCount && string.CompareOrdinal(room.Name, best.Name) < 0)
                {
                    best = room;
                }
            }

            if (best != null) return Result<LocalRoom>.Ok(best);
            if (args.JoinMode == SessionJoinMode.Random)
                return OneNetErrors.Session.RoomNotFound.With("No open room matches the filters.");

            args.SessionName = "room-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            return Result<LocalRoom>.Ok(CreateRoom(args));
        }

        private LocalRoom CreateRoom(SessionStartArgs args)
        {
            var room = new LocalRoom(this, args);
            _rooms.Add(room.Name, room);
            NotifyChanged();
            return room;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Shared = new LocalHub();
    }
}
