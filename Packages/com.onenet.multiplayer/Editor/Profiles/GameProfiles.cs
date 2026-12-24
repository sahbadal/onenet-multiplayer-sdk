namespace OneNet.Editor
{
    internal static class GameProfiles
    {
        internal enum Profile
        {
            Casual,
            Competitive,
            TurnBased,
            LargeWorld
        }

        internal static string Describe(Profile profile)
        {
            switch (profile)
            {
                case Profile.Casual: return "Up to 16 players, smooth movement, normal bandwidth.";
                case Profile.Competitive: return "Up to 10 players, faster updates and lower delay for action games.";
                case Profile.TurnBased: return "Up to 8 players, few updates; events matter more than movement.";
                case Profile.LargeWorld: return "Up to 64 players, fewer updates per object to save bandwidth.";
                default: return string.Empty;
            }
        }

        internal static void Apply(OneNetSettings settings, Profile profile)
        {
            SettingsEditing.Modify(settings, $"Apply {profile} Profile", s =>
            {
                switch (profile)
                {
                    case Profile.Casual:
                        Set(s, maxPlayers: 16, sendRate: 20, delay: 0.1f, keyframe: 1f, eventsPerSecond: 30);
                        break;
                    case Profile.Competitive:
                        Set(s, maxPlayers: 10, sendRate: 30, delay: 0.07f, keyframe: 1f, eventsPerSecond: 60);
                        break;
                    case Profile.TurnBased:
                        Set(s, maxPlayers: 8, sendRate: 5, delay: 0.4f, keyframe: 2f, eventsPerSecond: 20);
                        break;
                    case Profile.LargeWorld:
                        Set(s, maxPlayers: 64, sendRate: 10, delay: 0.2f, keyframe: 2f, eventsPerSecond: 30);
                        break;
                }
            });
        }

        private static void Set(OneNetSettings settings, int maxPlayers, int sendRate, float delay, float keyframe,
            int eventsPerSecond)
        {
            settings.session.maxPlayers = maxPlayers;
            settings.sync.sendRate = sendRate;
            settings.sync.interpolationDelay = delay;
            settings.sync.keyframeInterval = keyframe;
            settings.events.maxEventsPerSecond = eventsPerSecond;
            settings.Sanitize();
        }
    }
}
