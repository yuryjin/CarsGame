using UnityEngine;

namespace RacingGame
{
    public static partial class SfxSynth
    {
        private static AudioClip trainRatchet, trainLatch;

        public static AudioClip TrainRatchet => trainRatchet ??= OneShot("sfx_train_ratchet", .11f, t =>
            .68f * Noise() * Mathf.Exp(-180f * t) + .42f * Mathf.Sin(2f * Mathf.PI * 1430f * t) * Mathf.Exp(-54f * t));

        public static AudioClip TrainLatch => trainLatch ??= OneShot("sfx_train_latch", .30f, t =>
        {
            float click = (.55f * Noise() + .36f * Mathf.Sin(2f * Mathf.PI * 1480f * t)) * Mathf.Exp(-80f * t);
            float release = t - .035f;
            if (release < 0f) return click;
            float ring = .53f * Mathf.Sin(2f * Mathf.PI * 295f * release) + .24f * Mathf.Sin(2f * Mathf.PI * 785f * release);
            return click + ring * Mathf.Exp(-22f * release) + .40f * Noise() * Mathf.Exp(-85f * release);
        });
    }
}
