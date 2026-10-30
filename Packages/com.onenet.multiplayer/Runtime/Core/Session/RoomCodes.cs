using System;

namespace OneNet
{
    public static class RoomCodes
    {
        public const int Length = 6;

        // No 0/O or 1/I, so codes are easy to read out loud.
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private static readonly Random Random = new Random();

        public static string Generate()
        {
            var chars = new char[Length];
            lock (Random)
            {
                for (int i = 0; i < Length; i++)
                    chars[i] = Alphabet[Random.Next(Alphabet.Length)];
            }
            return new string(chars);
        }

        public static string Normalize(string code) => code?.Trim().ToUpperInvariant() ?? string.Empty;

        public static bool IsValid(string code)
        {
            if (code == null || code.Length != Length) return false;
            foreach (char c in code)
                if (Alphabet.IndexOf(c) < 0) return false;
            return true;
        }
    }
}
