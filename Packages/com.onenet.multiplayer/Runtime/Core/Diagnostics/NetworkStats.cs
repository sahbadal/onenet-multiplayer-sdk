namespace OneNet
{
    public sealed class NetworkStats
    {
        private long _windowBytesSent;
        private long _windowBytesReceived;
        private long _windowMessagesSent;
        private long _windowMessagesReceived;
        private float _windowTime;

        public long BytesSent { get; private set; }
        public long BytesReceived { get; private set; }
        public long MessagesSent { get; private set; }
        public long MessagesReceived { get; private set; }

        public float BytesSentPerSecond { get; private set; }
        public float BytesReceivedPerSecond { get; private set; }
        public float MessagesSentPerSecond { get; private set; }
        public float MessagesReceivedPerSecond { get; private set; }

        internal void RecordSent(int bytes)
        {
            BytesSent += bytes;
            MessagesSent++;
            _windowBytesSent += bytes;
            _windowMessagesSent++;
        }

        internal void RecordReceived(int bytes)
        {
            BytesReceived += bytes;
            MessagesReceived++;
            _windowBytesReceived += bytes;
            _windowMessagesReceived++;
        }

        internal void Update(float deltaTime)
        {
            _windowTime += deltaTime;
            if (_windowTime < 1f) return;

            BytesSentPerSecond = _windowBytesSent / _windowTime;
            BytesReceivedPerSecond = _windowBytesReceived / _windowTime;
            MessagesSentPerSecond = _windowMessagesSent / _windowTime;
            MessagesReceivedPerSecond = _windowMessagesReceived / _windowTime;

            _windowBytesSent = 0;
            _windowBytesReceived = 0;
            _windowMessagesSent = 0;
            _windowMessagesReceived = 0;
            _windowTime = 0f;
        }
    }
}
