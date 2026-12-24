namespace OneNet
{
    public static class OneNetErrors
    {
        public static class Core
        {
            public static readonly OneNetError Unknown = new OneNetError(
                "ON-CORE-000", "An unknown error occurred.",
                "Enable Verbose logging and check the console. Report it with Tools > OneNet > Export Diagnostics.");

            public static readonly OneNetError NotReady = new OneNetError(
                "ON-CORE-001", "OneNet was used before it finished initializing.",
                "Wait for the OnReady event, or check IsReady first.");

            public static readonly OneNetError NoBackend = new OneNetError(
                "ON-CORE-002", "No network backend is active.",
                "Open Tools > OneNet > Setup and select a backend.");

            public static readonly OneNetError SettingsMissing = new OneNetError(
                "ON-CORE-003", "OneNet settings asset was not found.",
                "Open Tools > OneNet > Setup once; it creates the settings automatically.");

            public static readonly OneNetError InvalidArgument = new OneNetError(
                "ON-CORE-004", "An argument was invalid.",
                "Check the detail text for which argument and why.");

            public static readonly OneNetError NotSupported = new OneNetError(
                "ON-CORE-005", "This feature is not supported by the current backend.",
                "Check the backend capabilities in Tools > OneNet > Setup, or switch backend.");
        }

        public static class Session
        {
            public static readonly OneNetError AlreadyActive = new OneNetError(
                "ON-SESSION-001", "A session is already active or starting.",
                "Leave the current session before joining another.");

            public static readonly OneNetError NotInSession = new OneNetError(
                "ON-SESSION-002", "There is no active session.",
                "Join or create a session first.");

            public static readonly OneNetError InvalidName = new OneNetError(
                "ON-SESSION-003", "Session name is empty or invalid.",
                "Pass a non-empty name, or use JoinOrCreate with no name for a random one.");

            public static readonly OneNetError Timeout = new OneNetError(
                "ON-SESSION-004", "Connecting to the session timed out.",
                "Check internet, region and backend App ID. Try again.");

            public static readonly OneNetError RoomFull = new OneNetError(
                "ON-SESSION-005", "The room is full.",
                "Join a different room or increase Max Players.");

            public static readonly OneNetError RoomNotFound = new OneNetError(
                "ON-SESSION-006", "The room does not exist or is closed.",
                "Check the room name/code, or use JoinOrCreate.");

            public static readonly OneNetError ConnectionFailed = new OneNetError(
                "ON-SESSION-007", "Could not connect to the server.",
                "Check internet, firewall, region and App ID.");

            public static readonly OneNetError AuthFailed = new OneNetError(
                "ON-SESSION-008", "Authentication failed.",
                "Check the App ID and your auth provider.");

            public static readonly OneNetError Cancelled = new OneNetError(
                "ON-SESSION-009", "The operation was cancelled.",
                null);

            public static readonly OneNetError Disconnected = new OneNetError(
                "ON-SESSION-010", "Disconnected from the session.",
                "Check the detail for the reason. Reconnect is automatic if enabled in settings.");

            public static readonly OneNetError RoomExists = new OneNetError(
                "ON-SESSION-011", "A room with this name already exists.",
                "Use Join or JoinOrCreate, or pick another name.");
        }

        public static class Player
        {
            public static readonly OneNetError PrefabMissing = new OneNetError(
                "ON-PLAYER-001", "Player prefab is not assigned.",
                "Assign it in Tools > OneNet > Setup > Players.");

            public static readonly OneNetError UnknownPlayer = new OneNetError(
                "ON-PLAYER-002", "No player with this id is in the session.",
                "Use the id from player events or the player list.");
        }

        public static class Rpc
        {
            public static readonly OneNetError EmptyEventName = new OneNetError(
                "ON-RPC-001", "Event name is empty.",
                "Pass a non-empty event name.");

            public static readonly OneNetError PayloadTooLarge = new OneNetError(
                "ON-RPC-002", "Event payload is larger than the allowed size.",
                "Send less data, or raise Max Payload Size in settings.");

            public static readonly OneNetError NotAvailable = new OneNetError(
                "ON-RPC-003", "Events cannot be sent right now.",
                "Join a session first.");

            public static readonly OneNetError RateLimited = new OneNetError(
                "ON-RPC-004", "Too many events sent too quickly.",
                "Send less often, or raise the rate limit in settings.");
        }

        public static class Objects
        {
            public static readonly OneNetError PrefabNotRegistered = new OneNetError(
                "ON-OBJECT-001", "This prefab is not in the network prefab list.",
                "Add it to Tools > OneNet > Settings > Objects > Prefabs. Every client needs the same list.");

            public static readonly OneNetError MissingEntity = new OneNetError(
                "ON-OBJECT-002", "The prefab has no NetworkEntity component on its root.",
                "Add Component > OneNet > Network Entity on the prefab root.");

            public static readonly OneNetError NotOwner = new OneNetError(
                "ON-OBJECT-003", "Only the owner of this object can do that.",
                "Check IsMine first, or call RequestOwnership.");

            public static readonly OneNetError UnknownObject = new OneNetError(
                "ON-OBJECT-004", "This object is not spawned on the network.",
                "Spawn it with Multiplayer.Objects.Spawn, or join a session for scene objects.");

            public static readonly OneNetError OwnershipDenied = new OneNetError(
                "ON-OBJECT-005", "This object does not allow ownership requests.",
                "Enable Allow Ownership Requests on its NetworkEntity.");
        }

        public static class Voice
        {
            public static readonly OneNetError NotAvailable = new OneNetError(
                "ON-VOICE-001", "Voice is not available.",
                "Enable Voice in Tools > OneNet > Settings and install a voice backend (Photon Voice: Fusion Hub > Addons > Voice).");

            public static readonly OneNetError ConnectFailed = new OneNetError(
                "ON-VOICE-002", "Could not connect voice.",
                "Check the Voice App ID, the region and your internet connection.");
        }
    }
}
