#if LEVELPLAY_INSTALLED
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// The value LevelPlay receives so the dashboard can switch off networks that
    /// ignore the consent flag, such as Meta, for players who declined.
    /// </summary>
    public class ConsentSegmentTests
    {
        private const string StoredKey = "Autech.LevelPlay.LocalConsent.Stored";
        private const string AdsKey = "Autech.LevelPlay.LocalConsent.Ads";
        private const string AnsweredAtKey = "Autech.LevelPlay.LocalConsent.AnsweredAtUtc";
        private const string PolicyVersionKey = "Autech.LevelPlay.LocalConsent.PolicyVersion";

        // Literals on purpose: the dashboard rule is typed by hand and must match.
        private const string PropertyName = "adsConsent";

        private static readonly string[] IntKeys = { StoredKey, AdsKey, PolicyVersionKey };

        private readonly Dictionary<string, int> savedInts = new Dictionary<string, int>();
        private string savedAnsweredAt;
        private AdConfiguration config;
        private LocalConsentManager consent;

        [SetUp]
        public void SetUp()
        {
            savedInts.Clear();
            foreach (string key in IntKeys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    savedInts[key] = PlayerPrefs.GetInt(key);
                }
            }

            savedAnsweredAt = null;
            if (PlayerPrefs.HasKey(AnsweredAtKey))
            {
                savedAnsweredAt = PlayerPrefs.GetString(AnsweredAtKey);
            }

            ClearAnswer();
            config = new AdConfiguration();
            consent = new LocalConsentManager(config);
        }

        [TearDown]
        public void TearDown()
        {
            ClearAnswer();
            foreach (KeyValuePair<string, int> saved in savedInts)
            {
                PlayerPrefs.SetInt(saved.Key, saved.Value);
            }

            if (savedAnsweredAt != null)
            {
                PlayerPrefs.SetString(AnsweredAtKey, savedAnsweredAt);
            }
        }

        [Test]
        public void UnansweredSendsNothing()
        {
            Assert.IsNull(ConsentSegment.ValueFor(consent));
        }

        [Test]
        public void DeclineIsSentAsDeclined()
        {
            StoreAnswer(0);

            Assert.AreEqual("declined", ConsentSegment.ValueFor(consent));
        }

        [Test]
        public void AcceptIsSentAsGranted()
        {
            StoreAnswer(1);

            Assert.AreEqual("granted", ConsentSegment.ValueFor(consent));
        }

        [Test]
        public void OldRefusalStillCountsAfterAPolicyUpdate()
        {
            StoreAnswer(0);
            config.ConsentPolicyVersion = 2;

            Assert.AreEqual("declined", ConsentSegment.ValueFor(consent));
        }

        [Test]
        public void OldAcceptanceStopsCountingAfterAPolicyUpdate()
        {
            StoreAnswer(1);
            config.ConsentPolicyVersion = 2;

            Assert.IsNull(ConsentSegment.ValueFor(consent));
        }

        [Test]
        public void ConsentIsAddedToTheGamesOwnSegment()
        {
            LevelPlaySegment game = new LevelPlaySegment();
            game.Level = 7;
            game.SetCustom("whale", "yes");

            Dictionary<string, string> sent = ConsentSegment.Build(game, "declined").GetSegmentAsDictionary();

            Assert.AreEqual("7", sent["level"]);
            Assert.AreEqual("yes", sent["whale"]);
            Assert.AreEqual("declined", sent[PropertyName]);
        }

        [Test]
        public void WithoutAGameSegmentOnlyConsentIsSent()
        {
            Dictionary<string, string> sent = ConsentSegment.Build(null, "declined").GetSegmentAsDictionary();

            Assert.AreEqual(1, sent.Count);
            Assert.AreEqual("declined", sent[PropertyName]);
        }

        [Test]
        public void NoAnswerRemovesAnEarlierValue()
        {
            LevelPlaySegment game = new LevelPlaySegment();
            game.SetCustom(PropertyName, "granted");

            Dictionary<string, string> sent = ConsentSegment.Build(game, null).GetSegmentAsDictionary();

            Assert.IsFalse(sent.ContainsKey(PropertyName));
        }

        [Test]
        public void NothingToSendBuildsNoSegment()
        {
            Assert.IsNull(ConsentSegment.Build(null, null));
        }

        private static void StoreAnswer(int adsGranted)
        {
            PlayerPrefs.SetInt(StoredKey, 1);
            PlayerPrefs.SetInt(AdsKey, adsGranted);
            PlayerPrefs.SetInt(PolicyVersionKey, 1);
            PlayerPrefs.SetString(AnsweredAtKey, "2026-12-24T15:00:00.0000000Z");
        }

        private static void ClearAnswer()
        {
            foreach (string key in IntKeys)
            {
                PlayerPrefs.DeleteKey(key);
            }

            PlayerPrefs.DeleteKey(AnsweredAtKey);
        }
    }
}
#endif // LEVELPLAY_INSTALLED
