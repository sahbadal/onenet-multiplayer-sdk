using System;

namespace OneNet
{
    public sealed class NetReadException : Exception
    {
        public NetReadException(string message) : base(message) { }
        public NetReadException(string message, Exception inner) : base(message, inner) { }
    }
}
