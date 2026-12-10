using UnityEngine;

namespace RacingGame
{
    public static partial class SfxSynth
    {
        private static AudioClip heatVent, heatReady, repairRatchet, shieldUp;

        public static AudioClip HeatVent => heatVent ??= OneShot("sfx_heat_vent", .35f, t =>
            (.72f * Noise() + .2f * Mathf.Sin(2f * Mathf.PI * (1650f - 1150f * t) * t))
            * Mathf.Min(1f, 160f * t) * Mathf.Exp(-10f * t));

        public static AudioClip HeatReady => heatReady ??= OneShot("sfx_heat_ready", .12f, t =>
            LatchClick(t, 1250f) * .5f + LatchClick(t - .042f, 780f));

        private static float LatchClick(float t, float hz) => t < 0f ? 0f :
            (.55f * Mathf.Sin(2f * Mathf.PI * hz * t) + .4f * Noise()) * Mathf.Exp(-85f * t);

        public static AudioClip RepairRatchet => repairRatchet ??= OneShot("sfx_repair_ratchet", .38f, t =>
        {
            float stroke = t % .21f;
            if (stroke > .15f) return 0f;
            float tooth = stroke % .027f;
            return (.5f * Noise() + .35f * Mathf.Sin(2f * Mathf.PI * 920f * tooth))
                * Mathf.Exp(-190f * tooth) * Mathf.Clamp01((.15f - stroke) * 55f);
        });

        public static AudioClip ShieldUp => shieldUp ??= OneShot("sfx_shield_up", .32f, t =>
        {
            float phase = 2f * Mathf.PI * (270f + 420f * t) * t;
            return (.5f * Mathf.Sin(phase) + .18f * Mathf.Sin(2f * phase))
                * Mathf.Min(1f, 35f * t) * Mathf.Clamp01((.32f - t) * 12f);
        });
    }
}
