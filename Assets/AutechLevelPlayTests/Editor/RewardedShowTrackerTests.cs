#if LEVELPLAY_INSTALLED
using NUnit.Framework;

namespace Autech.LevelPlay.Tests
{
    public class RewardedShowTrackerTests
    {
        private const string EditorMockAuctionId = "editor_mock_auction";

        private RewardedShowTracker tracker;

        [SetUp]
        public void CreateTracker()
        {
            tracker = new RewardedShowTracker();
        }

        [Test]
        public void LateRewardIsPaidToItsOwnShowAfterTheNextShowStarted()
        {
            RewardedShowTracker.TrackedShow firstShow = BeginDisplayedShow("first", "auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow secondShow = BeginDisplayedShow("second", "auction-b");

            Assert.AreSame(firstShow, tracker.ClaimShowForReward("auction-a"));
            Assert.AreSame(secondShow, tracker.ClaimShowForReward("auction-b"));
        }

        [Test]
        public void SkippedShowDoesNotTakeTheNextShowsReward()
        {
            BeginDisplayedShow("skipped", "auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow watchedShow = BeginDisplayedShow("watched", "auction-b");

            Assert.AreSame(watchedShow, tracker.ClaimShowForReward("auction-b"));
        }

        [Test]
        public void RepeatedRewardForARewardedShowIsIgnored()
        {
            BeginDisplayedShow("first", "auction-a");
            tracker.ClaimShowForReward("auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow secondShow = BeginDisplayedShow("second", "auction-b");

            Assert.IsNull(tracker.ClaimShowForReward("auction-a"));
            Assert.AreSame(secondShow, tracker.ClaimShowForReward("auction-b"));
        }

        [Test]
        public void RepeatedRewardBeforeTheNextShowIsDisplayedIsIgnored()
        {
            BeginDisplayedShow("first", "auction-a");
            tracker.ClaimShowForReward("auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow secondShow = tracker.BeginShow(null, "second");

            Assert.IsNull(tracker.ClaimShowForReward("auction-a"));

            tracker.RecordDisplayed("auction-b");
            Assert.AreSame(secondShow, tracker.ClaimShowForReward("auction-b"));
        }

        [Test]
        public void RewardFromAnUnrecordedAuctionGoesToTheShowNotYetDisplayed()
        {
            BeginDisplayedShow("first", "auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow secondShow = tracker.BeginShow(null, "second");

            Assert.AreSame(secondShow, tracker.ClaimShowForReward("auction-b"));
        }

        [Test]
        public void RewardFromAnUnknownAuctionStillPaysTheLatestShowOnce()
        {
            BeginDisplayedShow("skipped", "auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow latestShow = BeginDisplayedShow("latest", "auction-b");

            Assert.AreSame(latestShow, tracker.ClaimShowForReward("auction-x"));
            Assert.IsNull(tracker.ClaimShowForReward("auction-y"));
        }

        [Test]
        public void RewardWithoutAuctionIdGoesToTheLatestShowOnlyOnce()
        {
            BeginDisplayedShow("first", "auction-a");
            tracker.EndCurrentShow();
            RewardedShowTracker.TrackedShow secondShow = BeginDisplayedShow("second", "auction-b");

            Assert.AreSame(secondShow, tracker.ClaimShowForReward(null));
            Assert.IsNull(tracker.ClaimShowForReward(string.Empty));
        }

        [Test]
        public void ShowThatFailedToDisplayIsNeverRewarded()
        {
            tracker.BeginShow(null, "failed");
            tracker.CancelCurrentShow();

            Assert.IsNull(tracker.ClaimShowForReward(null));
            Assert.IsNull(tracker.ClaimShowForReward("auction-a"));
        }

        [Test]
        public void DisplayFailureKeepsAnEarlierShowOwedItsLateReward()
        {
            RewardedShowTracker.TrackedShow firstShow = BeginDisplayedShow("first", "auction-a");
            tracker.EndCurrentShow();
            tracker.BeginShow(null, "failed");
            tracker.CancelCurrentShow();

            Assert.AreSame(firstShow, tracker.ClaimShowForReward("auction-a"));
        }

        [Test]
        public void EditorMockSharedAuctionIdPaysEachShowInTurn()
        {
            RewardedShowTracker.TrackedShow firstShow = BeginDisplayedShow("first", EditorMockAuctionId);
            tracker.EndCurrentShow();
            Assert.AreSame(firstShow, tracker.ClaimShowForReward(EditorMockAuctionId));

            RewardedShowTracker.TrackedShow secondShow = BeginDisplayedShow("second", EditorMockAuctionId);
            tracker.EndCurrentShow();
            Assert.AreSame(secondShow, tracker.ClaimShowForReward(EditorMockAuctionId));
        }

        [Test]
        public void ShowOlderThanTheTrackedWindowIsNoLongerOwedAReward()
        {
            RewardedShowTracker.TrackedShow oldestShow = BeginDisplayedShow("oldest", "auction-0");
            tracker.EndCurrentShow();
            for (int showNumber = 1; showNumber <= RewardedShowTracker.MaxRecentShows; showNumber++)
            {
                BeginDisplayedShow("show-" + showNumber, "auction-" + showNumber);
                tracker.EndCurrentShow();
            }

            Assert.AreNotSame(oldestShow, tracker.ClaimShowForReward("auction-0"));
        }

        private RewardedShowTracker.TrackedShow BeginDisplayedShow(string placement, string auctionId)
        {
            RewardedShowTracker.TrackedShow show = tracker.BeginShow(null, placement);
            tracker.RecordDisplayed(auctionId);
            return show;
        }
    }
}
#endif // LEVELPLAY_INSTALLED
