using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Sounds of the results screen when a race has just ended: coin ticks while the reward counts up,
    /// one chime per star earned in this race, then a fanfare for a beaten personal best. Coming back
    /// to the results from practice stays quiet. Audio only.
    /// </summary>
    [RequireComponent(typeof(GameFlow))]
    public sealed class ResultsAudio : MonoBehaviour
    {
        // Matches MenuScreens.RewardCountSeconds, the length of the reward count-up.
        private const float CountSeconds = 0.8f, TickEvery = 0.07f;
        private const float FirstStarAt = 0.95f, StarEvery = 0.32f;

        private GameFlow flow;
        private float shownAt = -1f, nextTick;
        private int reward, starsLeft, starIndex;
        private bool fanfare;

        private void Awake() => flow = GetComponent<GameFlow>();
        private void OnEnable() => flow.StateChanged += OnState;
        private void OnDisable() => flow.StateChanged -= OnState;

        private void OnState(FlowState state)
        {
            shownAt = -1f;
            if (state != FlowState.Results || flow.ReturningToResults) return;
            shownAt = Time.unscaledTime;
            nextTick = 0f;
            reward = flow.LastTotalReward;
            starsLeft = flow.LastStarsEarned & 7;
            starIndex = 0;
            fanfare = flow.LastWasPersonalBest && flow.LastHadPreviousBest;
        }

        private void Update()
        {
            if (shownAt < 0f) return;
            float t = Time.unscaledTime - shownAt;
            var sfx = SfxPlayer.Instance;
            if (reward > 0 && t < CountSeconds && t >= nextTick)
            {
                sfx.PlayUi(GameCues.CoinTick, 0.4f, 0.9f + 0.5f * t / CountSeconds);
                nextTick = t + TickEvery;
            }
            float starAt = FirstStarAt + StarEvery * starIndex;
            if (starsLeft != 0 && t >= starAt)
            {
                starsLeft &= starsLeft - 1;   // one earned star per chime, in order
                sfx.PlayUi(GameCues.ResultStar, 0.7f, 1f + 0.12f * starIndex);
                starIndex++;
                return;
            }
            if (starsLeft != 0 || t < starAt + 0.1f) return;
            if (fanfare) sfx.PlayUi(GameCues.RecordFanfare, 0.85f);
            shownAt = -1f;
        }
    }
}
