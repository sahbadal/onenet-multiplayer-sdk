using System.Net;

namespace OneNet.Netcode
{
    public static class NgoAddress
    {
        public const string DefaultHost = "127.0.0.1";
        public const ushort DefaultPort = 7777;

        // Change these from game code to point "Join Or Create" at another machine.
        public static string Host { get; set; } = DefaultHost;
        public static ushort Port { get; set; } = DefaultPort;

        // Accepts "1.2.3.4:7777" or "1.2.3.4" as a session name; anything else uses Host and Port.
        public static void Resolve(string sessionName, out string host, out ushort port)
        {
            host = Host;
            port = Port;
            if (string.IsNullOrWhiteSpace(sessionName)) return;

            string text = sessionName.Trim();
            int colon = text.LastIndexOf(':');
            string hostPart = colon > 0 ? text.Substring(0, colon) : text;

            if (!IPAddress.TryParse(hostPart, out _)) return;

            host = hostPart;
            if (colon > 0 && ushort.TryParse(text.Substring(colon + 1), out ushort parsed) && parsed > 0) port = parsed;
        }
    }
}
