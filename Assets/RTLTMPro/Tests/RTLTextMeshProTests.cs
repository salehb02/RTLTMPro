using NUnit.Framework;
using UnityEngine;

namespace RTLTMPro.Tests
{
    public class RTLTextMeshProTests
    {
        [TestCase("سلام\\nدنیا")]
        [TestCase("سلام\\r\\nدنیا")]
        public void TypedLineBreak_BecomesALineBreak_InRightToLeftText(string typed)
        {
            var go = new GameObject("text", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<RTLTextMeshPro>();
                text.text = typed;

                Assert.AreEqual(1, text.text.Split('\n').Length - 1);
                StringAssert.DoesNotContain("\\", text.text);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
