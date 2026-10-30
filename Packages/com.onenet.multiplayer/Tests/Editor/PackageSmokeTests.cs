using NUnit.Framework;
using OneNet.Transport.Local;

namespace OneNet.Tests
{
    public class PackageSmokeTests
    {
        [Test]
        public void Core_Version_IsNotEmpty()
        {
            Assert.IsFalse(string.IsNullOrEmpty(OneNetInfo.Version));
        }

        [Test]
        public void LocalTransport_Id_IsLocal()
        {
            Assert.AreEqual("local", LocalTransportInfo.Id);
        }
    }
}