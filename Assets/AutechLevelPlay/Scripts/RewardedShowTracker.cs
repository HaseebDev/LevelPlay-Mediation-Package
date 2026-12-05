#if LEVELPLAY_INSTALLED
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Services.LevelPlay;

[assembly: InternalsVisibleTo("Autech.LevelPlay.Tests.Editor")]

namespace Autech.LevelPlay
{
    /// <summary>
    /// Pairs each LevelPlay OnAdRewarded with the Show call it belongs to.
    /// A reward may arrive after OnAdClosed, by which time the game may have
    /// started another show, so every accepted show keeps waiting for its own
    /// reward, and a reward is matched by the auction its ad was displayed
    /// from. Each show is rewarded at most once, even if the native callback
    /// repeats.
    /// </summary>
    internal sealed class RewardedShowTracker
    {
        /// <summary>
        /// Shows remembered for a late or repeated reward. A reward arrives
        /// seconds after its close, so only the last few shows can still be
        /// owed one.
        /// </summary>
        internal const int MaxRecentShows = 5;

        /// <summary>One accepted Show call.</summary>
        internal sealed class TrackedShow
        {
            public TrackedShow(Action<LevelPlayReward> onRewarded, string placement)
            {
                OnRewarded = onRewarded;
                Placement = placement;
            }

            public Action<LevelPlayReward> OnRewarded { get; }

            public string Placement { get; }

            /// <summary>The auction LevelPlay displayed for this show, once known.</summary>
            public string AuctionId { get; set; }

            public bool IsRewarded { get; set; }
        }

        private readonly List<TrackedShow> recentShows = new List<TrackedShow>();
        private TrackedShow currentShow;
        private TrackedShow latestShow;

        /// <summary>Records an accepted show, from ShowAd until its close or display failure.</summary>
        public TrackedShow BeginShow(Action<LevelPlayReward> onRewarded, string placement)
        {
            TrackedShow show = new TrackedShow(onRewarded, placement);
            recentShows.Add(show);
            if (recentShows.Count > MaxRecentShows)
            {
                recentShows.RemoveAt(0);
            }

            currentShow = show;
            latestShow = show;
            return show;
        }

        /// <summary>Ties the current show to the auction LevelPlay displayed for it.</summary>
        public void RecordDisplayed(string auctionId)
        {
            if (currentShow == null)
            {
                return;
            }

            currentShow.AuctionId = auctionId;
        }

        /// <summary>The current show closed. It stays owed a reward that arrives late.</summary>
        public void EndCurrentShow()
        {
            currentShow = null;
        }

        /// <summary>The current show failed to display, so no reward can come for it.</summary>
        public void CancelCurrentShow()
        {
            if (currentShow == null)
            {
                return;
            }

            recentShows.Remove(currentShow);
            currentShow = null;
        }

        /// <summary>
        /// Returns the show a reward from the given auction belongs to and
        /// marks it rewarded, or null when no show is owed this reward (a
        /// repeated callback for a show already rewarded).
        /// </summary>
        public TrackedShow ClaimShowForReward(string auctionId)
        {
            TrackedShow show = FindShowOwedReward(auctionId);
            if (show != null)
            {
                show.IsRewarded = true;
            }

            return show;
        }

        private TrackedShow FindShowOwedReward(string auctionId)
        {
            if (string.IsNullOrEmpty(auctionId))
            {
                return FindLatestShowIfOwed();
            }

            // Oldest first: the Editor mock reuses one auction id for every
            // ad, and rewards each show before the next one can start.
            bool auctionAlreadyRewarded = false;
            foreach (TrackedShow show in recentShows)
            {
                if (show.AuctionId != auctionId)
                {
                    continue;
                }

                if (!show.IsRewarded)
                {
                    return show;
                }

                auctionAlreadyRewarded = true;
            }

            if (auctionAlreadyRewarded)
            {
                return null;
            }

            TrackedShow showWithoutAuction = FindNewestShowWithoutAuction();
            if (showWithoutAuction != null)
            {
                return showWithoutAuction;
            }

            // The reward names an auction no show was displayed under. Rather
            // than lose it, pay the latest show, as the single-slot controller
            // did before per-show pairing.
            return FindLatestShowIfOwed();
        }

        /// <summary>
        /// A reward without an auction id cannot be told apart from another
        /// show's, so only the latest show may take it, and only once.
        /// </summary>
        private TrackedShow FindLatestShowIfOwed()
        {
            if (latestShow == null)
            {
                return null;
            }

            if (latestShow.IsRewarded)
            {
                return null;
            }

            if (!recentShows.Contains(latestShow))
            {
                return null;
            }

            return latestShow;
        }

        /// <summary>
        /// A reward from an auction no show was displayed under belongs to the
        /// newest show whose display has not been reported.
        /// </summary>
        private TrackedShow FindNewestShowWithoutAuction()
        {
            for (int showIndex = recentShows.Count - 1; showIndex >= 0; showIndex--)
            {
                TrackedShow show = recentShows[showIndex];
                if (show.IsRewarded)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(show.AuctionId))
                {
                    return show;
                }
            }

            return null;
        }
    }
}
#endif // LEVELPLAY_INSTALLED
