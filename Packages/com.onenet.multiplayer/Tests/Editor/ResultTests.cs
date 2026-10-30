using NUnit.Framework;

namespace OneNet.Tests
{
    public class ResultTests
    {
        [Test]
        public void Ok_IsSuccess_WithNoError()
        {
            var r = Result.Ok();
            Assert.IsTrue(r.IsSuccess);
            Assert.IsTrue(r.Error.IsNone);
        }

        [Test]
        public void Fail_CarriesError()
        {
            var r = Result.Fail(OneNetErrors.Session.Timeout);
            Assert.IsTrue(r.IsFailure);
            Assert.AreEqual(OneNetErrors.Session.Timeout, r.Error);
        }

        [Test]
        public void Fail_WithNone_BecomesUnknown()
        {
            var r = Result.Fail(OneNetError.None);
            Assert.AreEqual(OneNetErrors.Core.Unknown, r.Error);
        }

        [Test]
        public void ImplicitFromError_IsFailure()
        {
            Result r = OneNetErrors.Rpc.EmptyEventName;
            Assert.IsTrue(r.IsFailure);
        }

        [Test]
        public void GenericOk_TryGetValue_ReturnsValue()
        {
            var r = Result<int>.Ok(42);
            Assert.IsTrue(r.TryGetValue(out int v));
            Assert.AreEqual(42, v);
        }

        [Test]
        public void GenericFail_ValueIsDefault()
        {
            Result<string> r = OneNetErrors.Player.UnknownPlayer;
            Assert.IsFalse(r.TryGetValue(out var v));
            Assert.IsNull(v);
        }

        [Test]
        public void Generic_ConvertsToPlainResult()
        {
            Result plain = Result<int>.Fail(OneNetErrors.Session.RoomFull);
            Assert.AreEqual(OneNetErrors.Session.RoomFull, plain.Error);
        }
    }
}