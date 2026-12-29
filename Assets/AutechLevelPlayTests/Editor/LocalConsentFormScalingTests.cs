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

        [TestCase("AcceptButton", false, false, true, true)]
        [TestCase("DeclineButton", true, true, false, false)]
        [TestCase("SaveButton", true, false, true, false)]
        [TestCase("SaveButton", false, true, false, true)]
        [TestCase("SaveButton", false, false, false, false)]
        [TestCase("SaveButton", true, true, true, true)]
        public void ActionsSubmitOnce(string button, bool ads, bool analytics, bool expectedAds, bool expectedAnalytics)
        {
            Assert.IsTrue(form.IsAnswerable);
            int calls = 0;
            form.Present(false, false, (a, b) =>
            {
                calls++;
                Assert.AreEqual(expectedAds, a);
                Assert.AreEqual(expectedAnalytics, b);
            });
            foreach (var toggle in form.GetComponentsInChildren<Toggle>())
            {
                Assert.IsFalse(toggle.isOn);
                toggle.isOn = toggle.name == "AdsToggle" ? ads : analytics;
            }
            var controls = form.GetComponentsInChildren<Button>();
            Assert.AreEqual(3, controls.Length);
            System.Array.Find(controls, b => b.name == button).onClick.Invoke();
            foreach (var control in controls) control.onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.IsFalse(form.gameObject.activeSelf);
        }

        [Test]
        public void CheckedDefaultsDoNotSubmitWithoutAnExplicitChoice()
        {
            var toggles = form.GetComponentsInChildren<Toggle>(true);
            Assert.AreEqual(2, toggles.Length);
            foreach (var toggle in toggles) Assert.IsTrue(toggle.isOn);
            int calls = 0;
            form.Present(true, true, (ads, analytics) =>
            {
                Assert.AreNotEqual(ads, analytics);
                calls++;
            });
            form.RequireExplicitSelection();
            var save = System.Array.Find(form.GetComponentsInChildren<Button>(), b => b.name == "SaveButton");
            Assert.IsFalse(save.interactable);
            save.onClick.Invoke();
            Assert.AreEqual(0, calls);
            toggles[0].isOn = false;
            Assert.IsTrue(save.interactable);
            save.onClick.Invoke();
            Assert.AreEqual(1, calls);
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
