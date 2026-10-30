using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneNet.Transport.Local
{
    internal sealed class LocalHub
    {
        public static LocalHub Shared { get; private set; } = new LocalHub();

        private readonly Dictionary<string, LocalRoom> _rooms = new Dictionary<string, LocalRoom>(StringComparer.Ordinal);

        public int RoomCount => _rooms.Count;

        public bool TryGetRoom(string name, out LocalRoom room) => _rooms.TryGetValue(name ?? string.Empty, out room);

        public Result<LocalRoom> Open(SessionStartArgs args)
        {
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

        public void Remove(LocalRoom room)
        {
            if (_rooms.TryGetValue(room.Name, out var current) && current == room)
                _rooms.Remove(room.Name);
        }

        private LocalRoom CreateRoom(SessionStartArgs args)
        {
            var room = new LocalRoom(this, args);
            _rooms.Add(room.Name, room);
            return room;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Shared = new LocalHub();
    }
}
