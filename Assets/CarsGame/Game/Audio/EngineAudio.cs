using UnityEngine;
using RacingGame.Core.Economy;

namespace RacingGame
{
    /// <summary>
    /// The player car's continuous sound: engine with four virtual gears (pitch climbs through each
    /// gear, dips on the shift), load from the throttle, a nitro lift; tyre squeal from side slip; wind
    /// that grows with speed, barrier scrapes and the nearest passing motor. Visual/audio only.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public sealed class EngineAudio : MonoBehaviour
    {
        public int gears = 4;
        public float idlePitch = 0.7f, redlinePitch = 1.9f;
        public float shiftDip = 0.12f, shiftDipSeconds = 0.08f;
        public float nitroPitch = 1.15f;
        [Tooltip("Side slip (m/s) where the squeal starts and where it is at full volume.")]
        public float screechFrom = 1.5f, screechFull = 5f;
        [Tooltip("Impact speed along the contact normal (m/s): a light knock from here, the heavy crunch from the second value.")]
        public float crashFrom = 3f, crashHeavy = 10f;

        private CarController car;
        private PlayerDriverInput input;
        private AudioSource engine, screech, wind;
        private AudioSource asphalt, sand, bridge, passingMotor, scrape;
        private const float PassRange = 24f;
        private BarrierScrapeContact scrapeContact;
        private float roomScrapeSpeed, roomScrapeUntil;
        private CarController rival;
        private Vector3 contacts, rollingMix;
        private float nextSurfaceSample;
        private int gear;
        private float dipUntil;
        private bool wasBoosting, running;
        private int pickupBoostUntilTick = -1;
        private float nextCrash;
        private float screechGain;

        public float EnginePitch => engine != null ? engine.pitch : 0f;
        public float ScreechVolume => screech != null ? screech.volume : 0f;
        public int Gear => gear;

        private void Awake()
        {
            car = GetComponent<CarController>();
            input = GetComponent<PlayerDriverInput>();
            var body = GetComponent<CarBody>();
            engine = MakeSource("Engine", SfxSynth.EngineFor(body != null ? body.Class : BodyClass.Sport));
            screech = MakeSource("Screech", SfxSynth.Screech);
            wind = MakeSource("Wind", SfxSynth.Wind);
            asphalt = MakeSource("Asphalt", SfxSynth.TireRoll(TireSurface.Asphalt));
            sand = MakeSource("Sand", SfxSynth.TireRoll(TireSurface.Sand));
            bridge = MakeSource("Bridge", SfxSynth.TireRoll(TireSurface.Bridge));
            scrape = MakeSource("Scrape", SfxSynth.BarrierScrape);
            passingMotor = MakeSource("PassingMotor", null);
            passingMotor.spatialBlend = 1f;
            passingMotor.rolloffMode = AudioRolloffMode.Linear;
            passingMotor.minDistance = 10f;
            passingMotor.maxDistance = PassRange + 12f; // allow for the chase camera behind the driver
            passingMotor.dopplerLevel = 0f; // pitch uses car velocities even on kinematic room replicas
        }

        private AudioSource MakeSource(string name, AudioClip clip)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
            return s;
        }

        /// <summary>Start/stop all loops (race start, results).</summary>
        public void SetRunning(bool on)
        {
            running = on;
            if (!on)
            {
                asphalt.Stop(); sand.Stop(); bridge.Stop();
                passingMotor.Stop(); scrape.Stop();
                roomScrapeSpeed = 0f;
                rival = null;
                contacts = rollingMix = Vector3.zero;
            }
            if (on)
            {
                if (!GameFlow.RoomReplica && scrapeContact == null)
                    scrapeContact = GetComponent<BarrierScrapeContact>() ?? gameObject.AddComponent<BarrierScrapeContact>();
                var body = GetComponent<CarBody>();
                var clip = SfxSynth.EngineFor(body != null ? body.Class : BodyClass.Sport);
                if (engine.clip != clip) { engine.Stop(); engine.clip = clip; }
            }
            foreach (var s in new[] { engine, screech, wind })
            {
                if (s == null) continue;
                if (on && !s.isPlaying) s.Play();
                else if (!on && s.isPlaying) s.Stop();
            }
        }

        /// <summary>Bumps and crashes of the player's car (walls, other cars, landings); shots and mines have their own sounds.</summary>
        private void OnCollisionEnter(Collision c)
        {
            if (!running || Time.unscaledTime < nextCrash || c.contactCount == 0) return;
            if (c.collider.GetComponentInParent<Projectile>() != null || c.collider.GetComponentInParent<MineHazard>() != null) return;
            var contact = c.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(c.relativeVelocity, contact.normal));
            if (speed < crashFrom) return;
            nextCrash = Time.unscaledTime + 0.15f;
            bool heavy = speed >= crashHeavy;
            var clip = SfxLibrary.Get(heavy ? "crash_heavy" : "crash_light") ?? SfxSynth.HitVariant(heavy ? 0 : 2);
            float vol = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(crashFrom, crashHeavy * 1.5f, speed));
            SfxPlayer.Instance.Play(clip, contact.point, vol, heavy ? 0.9f : 1f + 0.1f * (Time.frameCount % 3));
        }

        private void Update()
        {
            if (!running || car == null) return;
            float master = SfxPlayer.Instance.volume;
            float speed = Mathf.Abs(car.SpeedKmh);
            float speedNorm = Mathf.Clamp01(speed / Mathf.Max(1f, car.maxSpeed));
            float throttle = car.inputEnabled ? Mathf.Max(0f, car.LastCommand.Throttle) : (input != null ? input.ThrottleLevel : 0f);

            // Virtual gearbox: each gear sweeps idle→redline over its share of the speed range.
            float g = speedNorm * gears;
            int newGear = Mathf.Min(gears - 1, (int)g);
            float rpm = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(g - newGear));
            if (speed < 3f) rpm = Mathf.Lerp(0.3f, 0.9f, throttle);            // standing (countdown): rev with the pedal
            if (newGear != gear) { if (newGear > gear) dipUntil = Time.unscaledTime + shiftDipSeconds; gear = newGear; }
            float pitch = Mathf.Lerp(idlePitch, redlinePitch, rpm);
            if (Time.unscaledTime < dipUntil) pitch -= shiftDip;
            bool boosting = car.IsBoosting;
            if (boosting) pitch *= nitroPitch;
            if (boosting && !wasBoosting && SimulationDriver.Instance.Tick >= pickupBoostUntilTick)
                SfxPlayer.Instance.PlayUi(SfxSynth.NitroHiss, 0.7f);
            wasBoosting = boosting;
            engine.pitch = Mathf.Lerp(engine.pitch, pitch, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            engine.volume = (Mathf.Lerp(0.22f, 0.5f, throttle) + (boosting ? 0.08f : 0f)) * master;

            float slip = car.IsGrounded && speed > 15f ? car.SideSlipSpeed : 0f;
            float s01 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(screechFrom, screechFull, slip));
            // Smooth the tyre movement, then apply the user's master level immediately.
            screechGain = Mathf.Lerp(screechGain, s01 * 0.45f, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            screech.volume = screechGain * master;
            screech.pitch = 0.9f + 0.2f * s01;

            if (Time.unscaledTime >= nextSurfaceSample)
            {
                nextSurfaceSample = Time.unscaledTime + .06f;
                contacts = car.TireContactMix();
                SelectPassingMotor();
            }
            rollingMix = Vector3.Lerp(rollingMix, contacts, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
            float rolling = Mathf.InverseLerp(3f, 70f, speed) * master;
            float tirePitch = Mathf.Lerp(.65f, 1.65f, speedNorm);
            Roll(asphalt, rollingMix.x * rolling * .19f, tirePitch);
            Roll(sand, rollingMix.y * rolling * .29f, tirePitch);
            Roll(bridge, rollingMix.z * rolling * .34f, tirePitch);
            float scrapeSpeed = Time.time < roomScrapeUntil ? roomScrapeSpeed : 0f;
            if (scrapeContact != null) scrapeSpeed = scrapeContact.Speed;
            Roll(scrape, Mathf.Clamp01(scrapeSpeed / 18f) * .55f * master, Mathf.Lerp(.78f, 1.28f, scrapeSpeed / 25f));
            UpdatePassingMotor(master);
            wind.volume = speedNorm * speedNorm * speedNorm * 0.3f * master;
            wind.pitch = 0.8f + 0.4f * speedNorm;
        }

        // The nitro pickup plays its own hiss before the next simulated boost and rendered engine update.
        public void OnNitroPickedUp(float seconds) =>
            pickupBoostUntilTick = Mathf.Max(pickupBoostUntilTick, SimulationDriver.Instance.Tick + SimulationDriver.SecondsToTicks(seconds));

        // Replicas have kinematic bodies. Stop the loop even if the host's separation packet is lost.
        public void ApplyRoomScrape(float speed)
        {
            if (!GameFlow.RoomReplica || !running) return;
            roomScrapeSpeed = speed;
            roomScrapeUntil = Time.time + .2f;
        }

        private void SelectPassingMotor()
        {
            CarController nearest = null;
            float best = PassRange * PassRange;
            var cars = RaceDirector.Instance.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var other = cars[i];
                if (other == null || other == car || !other.isActiveAndEnabled || Mathf.Abs(other.SpeedKmh) < 6f) continue;
                float distance = (other.transform.position - transform.position).sqrMagnitude;
                if (distance >= best || !Teams.Hostile(gameObject, other.gameObject)) continue;
                if (other.TryGetComponent<CarHealth>(out var health) && health.IsDead) continue;
                nearest = other;
                best = distance;
            }
            rival = nearest;
            if (rival == null) return;
            var body = rival.GetComponent<CarBody>();
            var clip = SfxSynth.EngineFor(body != null ? body.Class : BodyClass.Sport);
            if (passingMotor.clip != clip) { passingMotor.Stop(); passingMotor.clip = clip; }
        }

        private void UpdatePassingMotor(float master)
        {
            if (rival == null || !rival.isActiveAndEnabled)
            {
                if (passingMotor.isPlaying) passingMotor.Stop();
                return;
            }
            passingMotor.transform.position = rival.transform.position;
            Vector3 offset = rival.transform.position - transform.position;
            Vector3 relativeVelocity = GameFlow.RoomReplica
                ? (transform.forward * car.SpeedKmh - rival.transform.forward * rival.SpeedKmh) / 3.6f
                : car.Body.linearVelocity - rival.Body.linearVelocity;
            float closing = Vector3.Dot(relativeVelocity, offset.normalized);
            float pitch = Mathf.Lerp(.83f, 1.58f, Mathf.Abs(rival.SpeedKmh) / Mathf.Max(1f, rival.maxSpeed));
            float gain = Mathf.Clamp01(1f - offset.magnitude / PassRange);
            Roll(passingMotor, gain * .62f * master, pitch * Mathf.Clamp(1f + closing * .014f, .75f, 1.28f));
        }

        private static void Roll(AudioSource source, float gain, float pitch)
        {
            source.volume = gain;
            source.pitch = pitch;
            if (gain > .001f) { if (!source.isPlaying) source.Play(); }
            else if (source.isPlaying) source.Stop();
        }
    }
}
