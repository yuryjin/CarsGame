using UnityEngine;

namespace RacingGame
{
    /// <summary>Menu cues: short, quiet and synthesized, so they cost nothing in the build.</summary>
    public static partial class SfxSynth
    {
        private static AudioClip uiHover, uiClick, uiDead, uiForward, uiBack;

        /// <summary>Pointer or focus lands on a button: a soft high tick.</summary>
        public static AudioClip UiHover => uiHover ??= OneShot("sfx_ui_hover", .05f, t =>
            .35f * Mathf.Sin(2f * Mathf.PI * 2100f * t) * Mathf.Exp(-110f * t));

        /// <summary>A button press: a metal toggle, a click with a low body under it.</summary>
        public static AudioClip UiClick => uiClick ??= OneShot("sfx_ui_click", .09f, t =>
            (.45f * Noise() * Mathf.Exp(-260f * t) + .5f * Mathf.Sin(2f * Mathf.PI * (520f - 1600f * t) * t) * Mathf.Exp(-45f * t))
            * Mathf.Min(1f, 900f * t));

        /// <summary>A press on a button that cannot act now (locked, not enough coins): a dull knock.</summary>
        public static AudioClip UiDead => uiDead ??= OneShot("sfx_ui_dead", .12f, t =>
            (.55f * Mathf.Sin(2f * Mathf.PI * 140f * t) + .2f * Noise()) * Mathf.Min(1f, 600f * t) * Mathf.Exp(-38f * t));

        /// <summary>Into a deeper screen: an air sweep that rises.</summary>
        public static AudioClip UiForward => uiForward ??= Sweep("sfx_ui_forward", 380f, 1150f);

        /// <summary>Back towards the main menu: the same sweep falling.</summary>
        public static AudioClip UiBack => uiBack ??= Sweep("sfx_ui_back", 900f, 320f);

        private static AudioClip Sweep(string name, float from, float to) => OneShot(name, .22f, t =>
        {
            float x = t / .22f;
            float hz = Mathf.Lerp(from, to, x * x * (3f - 2f * x));
            float env = Mathf.Sin(Mathf.PI * x);
            return (.32f * Noise() * env * env + .22f * Mathf.Sin(2f * Mathf.PI * hz * t) * env) * .8f;
        });
    }
}
