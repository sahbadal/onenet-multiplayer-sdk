using System.Collections.Generic;
using System.Text;

namespace OneNet
{
    public static class RoomProperties
    {
        // Kept under Photon's limits (10 properties, 500 bytes) so every backend accepts them.
        public const int MaxCount = 10;
        public const int MaxKeyLength = 32;
        public const int MaxTotalBytes = 400;

        internal static OneNetError Validate(IReadOnlyDictionary<string, string> properties)
        {
            if (properties == null || properties.Count == 0) return OneNetError.None;

            if (properties.Count > MaxCount)
                return OneNetErrors.Core.InvalidArgument.With($"A room can have at most {MaxCount} properties.");

            int totalBytes = 0;
            foreach (var pair in properties)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Key.Length > MaxKeyLength)
                    return OneNetErrors.Core.InvalidArgument.With($"Room property keys must be 1-{MaxKeyLength} characters.");

                if (pair.Value == null)
                    return OneNetErrors.Core.InvalidArgument.With($"Room property '{pair.Key}' has a null value.");

                totalBytes += Encoding.UTF8.GetByteCount(pair.Key) + Encoding.UTF8.GetByteCount(pair.Value);
            }

            return totalBytes > MaxTotalBytes
                ? OneNetErrors.Core.InvalidArgument.With($"Room properties are {totalBytes} bytes, the limit is {MaxTotalBytes}.")
                : OneNetError.None;
        }

        internal static bool Matches(IReadOnlyDictionary<string, string> roomProperties,
            IReadOnlyDictionary<string, string> filters)
        {
            if (filters == null || filters.Count == 0) return true;
            if (roomProperties == null) return false;

            foreach (var filter in filters)
                if (!roomProperties.TryGetValue(filter.Key, out var value) || value != filter.Value) return false;

            return true;
        }
    }
}
