using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace OneNet.Tests
{
    public class ErrorTests
    {
        private static IEnumerable<OneNetError> AllCatalogErrors()
        {
            foreach (var area in typeof(OneNetErrors).GetNestedTypes(BindingFlags.Public))
                foreach (var field in area.GetFields(BindingFlags.Public | BindingFlags.Static))
                    if (field.FieldType == typeof(OneNetError))
                        yield return (OneNetError)field.GetValue(null);
        }

        [Test]
        public void Catalog_CodesAreUnique()
        {
            var seen = new HashSet<string>();
            foreach (var e in AllCatalogErrors())
                Assert.IsTrue(seen.Add(e.Code), $"Duplicate error code: {e.Code}");
        }

        [Test]
        public void Catalog_CodesMatchFormat_AndHaveMessage()
        {
            var pattern = new Regex(@"^ON-[A-Z]+-\d{3}$");
            foreach (var e in AllCatalogErrors())
            {
                Assert.IsTrue(pattern.IsMatch(e.Code), $"Bad code format: {e.Code}");
                Assert.IsFalse(string.IsNullOrEmpty(e.Message), $"{e.Code} has no message");
            }
        }

        [Test]
        public void With_KeepsCode_AddsDetail()
        {
            var e = OneNetErrors.Session.RoomFull.With("room_abc");

            Assert.AreEqual("ON-SESSION-005", e.Code);
            Assert.AreEqual("room_abc", e.Detail);
            Assert.AreEqual(OneNetErrors.Session.RoomFull, e); // equality ignores detail
        }

        [Test]
        public void ToString_ContainsCodeDetailAndHint()
        {
            string text = OneNetErrors.Session.RoomFull.With("room_abc").ToString();

            StringAssert.Contains("ON-SESSION-005", text);
            StringAssert.Contains("room_abc", text);
            StringAssert.Contains("Fix:", text);
        }

        [Test]
        public void None_IsNone()
        {
            Assert.IsTrue(OneNetError.None.IsNone);
            Assert.AreEqual("None", OneNetError.None.ToString());
        }
    }
}