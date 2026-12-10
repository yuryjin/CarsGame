using RacingGame.Core.Economy;
using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// The garage blips the engine of the car on the turntable: the class's own motor loop, pitched up and
    /// back down over about a second and a half. It lives next to <see cref="SfxPlayer"/>, not on the preview,
    /// because every menu rebuild replaces the preview and would cut the sound off mid-rev.
    /// </summary>
    public sealed class MenuEngineRev : MonoBehaviour
    {
        public const float Seconds = 1.6f;
        private AudioSource source;
        private float started = -1f;

        public static MenuEngineRev Instance
        {
            get
            {
                var player = SfxPlayer.Instance;
                var rev = player.GetComponent<MenuEngineRev>();
                return rev != null ? rev : player.gameObject.AddComponent<MenuEngineRev>();
            }
        }

        /// <summary>The menu closed for a race: cut a blip still running, without creating the player for it.</summary>
        public static void StopAny()
        {
            var player = SfxPlayer.Current;
            var rev = player != null ? player.GetComponent<MenuEngineRev>() : null;
            if (rev != null) rev.Stop();
        }

        /// <summary>A blip is under way (true even where audio output is off, as in batch tests).</summary>
        public bool Active => started >= 0f;
        public AudioClip Clip => source != null ? source.clip : null;

        public void Rev(BodyClass body)
        {
            var clip = SfxSynth.EngineFor(body);
            if (clip == null) return;
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f;
            }
            source.clip = clip;
            source.time = 0f;
            started = Time.unscaledTime;
            Apply(0f);
            source.Play();
        }

        public void Stop()
        {
            started = -1f;
            if (source != null) source.Stop();
        }

        private void Update()
        {
            if (started < 0f || source == null) return;
            float t = (Time.unscaledTime - started) / Seconds;
            if (t >= 1f) { Stop(); return; }
            Apply(t);
        }

        /// <summary>Throttle blip: quick rise to a peak at a quarter, slow fall back to idle, fade at the end.</summary>
        private void Apply(float t)
        {
            float throttle = t < .25f ? Mathf.SmoothStep(0f, 1f, t / .25f) : Mathf.Exp(-4f * (t - .25f));
            source.pitch = .85f + .65f * throttle;
            float fade = Mathf.Clamp01(t / .05f) * Mathf.Clamp01((1f - t) / .3f);
            source.volume = (.22f + .2f * throttle) * fade * Mathf.Clamp01(SfxPlayer.Instance.volume);
        }

        private void OnDisable() => Stop();
    }
}
