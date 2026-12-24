using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// The consent form is authored for portrait. On a landscape screen its
    /// reference resolution must turn with the screen, otherwise the canvas scaler
    /// shrinks the card until its text cannot be read.
    /// </summary>
    public class LocalConsentFormScalingTests
    {
        private static readonly Vector2 PortraitReference = new Vector2(1080f, 1920f);
        private static readonly Vector2 LandscapeReference = new Vector2(1920f, 1080f);

        private LocalConsentForm form;
        private CanvasScaler scaler;

        [SetUp]
        public void SetUp()
        {
            LocalConsentForm prefab = Resources.Load<LocalConsentForm>("AutechLocalConsentForm");
            form = Object.Instantiate(prefab);
            scaler = form.GetComponent<CanvasScaler>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(form.gameObject);
        }

        [TestCase(854, 480)]
        [TestCase(1920, 1080)]
        [TestCase(2316, 904)]
        [TestCase(1024, 768)]
        public void LandscapeScreenUsesLandscapeReference(int width, int height)
        {
            form.ApplyOrientation(width, height);

            Assert.AreEqual(LandscapeReference, scaler.referenceResolution);
        }

        [TestCase(480, 854)]
        [TestCase(1080, 1920)]
        [TestCase(904, 2316)]
        [TestCase(1000, 1000)]
        public void PortraitOrSquareScreenKeepsAuthoredReference(int width, int height)
        {
            form.ApplyOrientation(width, height);

            Assert.AreEqual(PortraitReference, scaler.referenceResolution);
        }

        [Test]
        public void RotatingWhileOpenFollowsTheScreen()
        {
            form.ApplyOrientation(1920, 1080);
            Assert.AreEqual(LandscapeReference, scaler.referenceResolution);

            form.ApplyOrientation(1080, 1920);
            Assert.AreEqual(PortraitReference, scaler.referenceResolution);
        }

        [TestCase(854, 480)]
        [TestCase(2316, 904)]
        [TestCase(1024, 768)]
        public void WholeCardFitsOnLandscapeScreen(int width, int height)
        {
            form.ApplyOrientation(width, height);

            Vector2 reference = scaler.referenceResolution;
            float scale = Mathf.Min(width / reference.x, height / reference.y);
            RectTransform shadow = (RectTransform)form.transform.Find("Scrim/CardShadow");
            float halfHeight = shadow.rect.height * 0.5f + Mathf.Abs(shadow.anchoredPosition.y);

            Assert.LessOrEqual(halfHeight * 2f * scale, height);
            Assert.LessOrEqual(shadow.rect.width * scale, width);
        }
    }
}
