using RacingGame.Core.Combat;
using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Cues for what happens to the player's car during a race: places won and lost, landings, driving the
    /// wrong way, status hits, an empty trigger, armed mines close by, the rebuild after a wreck, eliminations,
    /// the boss's phase roar, the pursuers' siren and the train's wheels. It reads state the race already
    /// keeps, so gameplay code stays free of audio. Audio only.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public sealed class PlayerRaceCues : MonoBehaviour
    {
        [Tooltip("A new place must hold this long before it is announced (cars side by side swap places every tick).")]
        public float placeSettleSeconds = 0.3f;
        [Tooltip("Airtime (s) from which touching down plays the landing thud.")]
        public float landingAirtime = 0.4f;
        [Tooltip("Armed mines closer than this (m) beep, faster as the car closes in.")]
        public float mineHearRange = 9f;

        private CarController car;
        private RaceParticipant self;
        private CarHealth health;
        private CarStatus status;
        private RaceManager race;
        private BossCrawler boss;
        private int shownPlace, pendingPlace;
        private float pendingSince, nextPlaceCue;
        private float airTime;
        private float nextWrongWay;
        private bool wasWrongWay, firePrev, secondaryPrev;
        private float nextEmpty, nextMineScan, nextMineBeep;
        private MineHazard nearMine;
        private float nearMineDistance;
        private AudioSource siren, clatter;

        private void Awake()
        {
            car = GetComponent<CarController>();
            self = GetComponent<RaceParticipant>();
            health = GetComponent<CarHealth>();
            status = car.Status;
            status.OnStatusChanged += OnStatus;
            if (health != null) health.OnRespawned += OnRebuilt;
        }

        // The race event is held from Start to OnDestroy: an eliminated player's car is deactivated before it is raised.
        private void Start()
        {
            race = FindAnyObjectByType<RaceManager>();
            if (race != null) race.OnStageEliminated += OnEliminated;
        }

        private void OnDestroy()
        {
            if (status != null) status.OnStatusChanged -= OnStatus;
            if (health != null) health.OnRespawned -= OnRebuilt;
            if (race != null) race.OnStageEliminated -= OnEliminated;
            if (boss != null) boss.PhaseChanged -= OnBossPhase;
            if (clatter != null) Destroy(clatter.gameObject);   // it rides on the locomotive
        }

        private void OnDisable()
        {
            if (siren != null) siren.Stop();
            if (clatter != null) clatter.Stop();
        }

        private void OnStatus(StatusKind kind, bool active)
        {
            var clip = active ? GameCues.StatusHit(kind) : null;
            if (clip != null) SfxPlayer.Instance.PlayUi(clip, 0.8f);
        }

        private void OnRebuilt() => SfxPlayer.Instance.PlayUi(GameCues.Rebuilt, 0.75f);

        private void OnEliminated(RaceParticipant gone) => SfxPlayer.Instance.PlayUi(GameCues.Eliminated, gone == self ? 1f : 0.55f);

        private void OnBossPhase(int phase) => SfxPlayer.Instance.Play(GameCues.BossRoar, boss.transform.position, 1f);

        private void Update()
        {
            bool racing = race != null && race.State == RaceState.Racing && !PauseController.IsPaused;
            if (!racing)
            {
                shownPlace = 0; airTime = 0f; nearMine = null;
                if (siren != null && siren.isPlaying) siren.Stop();
                if (clatter != null && clatter.isPlaying) clatter.Stop();
                return;
            }
            float now = Time.unscaledTime, master = SfxPlayer.Instance.volume;
            WatchBoss();
            Places(now);
            Landing();
            WrongWay(now);
            EmptyTrigger(now);
            Mines(now);
            Siren(master);
            TrainWheels(master);
        }

        private void WatchBoss()
        {
            var director = MissionDirector.Current;
            if (boss != null || director == null || director.Boss == null) return;
            boss = director.Boss;
            boss.PhaseChanged += OnBossPhase;
        }

        // Circuit places only: arena and mission ranks are points and can be shared.
        private void Places(float now)
        {
            if (self == null || race.HasFinished(self) || (RaceSetup.Event != null && RaceSetup.Event.mode != EventMode.Race)) return;
            int place = race.PositionOf(self);
            if (shownPlace == 0) { shownPlace = pendingPlace = place; return; }
            if (place != pendingPlace) { pendingPlace = place; pendingSince = now; }
            if (pendingPlace == shownPlace || now - pendingSince < placeSettleSeconds || now < nextPlaceCue) return;
            bool gained = pendingPlace < shownPlace;
            SfxPlayer.Instance.PlayUi(gained ? GameCues.PositionGained : GameCues.PositionLost, gained ? 0.6f : 0.45f);
            shownPlace = pendingPlace;
            nextPlaceCue = now + 0.6f;
        }

        private void Landing()
        {
            if (!car.IsGrounded) { airTime += Time.deltaTime; return; }
            if (airTime >= landingAirtime)
            {
                float vol = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(landingAirtime, 1.6f, airTime));
                SfxPlayer.Instance.Play(GameCues.Landing, transform.position, vol, 0.95f + 0.1f * (Time.frameCount % 3) / 2f);
            }
            airTime = 0f;
        }

        private void WrongWay(float now)
        {
            bool wrong = self != null && self.Progress != null && self.Progress.isActiveAndEnabled && self.Progress.WrongWay;
            if (wrong && (!wasWrongWay || now >= nextWrongWay))
            {
                SfxPlayer.Instance.PlayUi(GameCues.WrongWay, 0.55f);
                nextWrongWay = now + 2.5f;
            }
            wasWrongWay = wrong;
        }

        // A fresh press that cannot fire: the magazine is reloading or empty, or no secondary is fitted / it is spent.
        private void EmptyTrigger(float now)
        {
            var cmd = car.LastCommand;
            if (car.inputEnabled && now >= nextEmpty)
            {
                var cannon = car.Cannon;
                bool primaryDry = cmd.Fire && !firePrev && cannon != null && cannon.enabled && (cannon.IsReloading || cannon.Ammo <= 0);
                var weapons = car.Weapons;
                bool secondaryDry = cmd.Secondary && !secondaryPrev && (weapons.SecondaryType == SecondaryWeaponType.None
                    || (weapons.SecondaryAmmoMax > 0 && weapons.SecondaryAmmo <= 0));
                if (primaryDry || secondaryDry)
                {
                    SfxPlayer.Instance.PlayUi(GameCues.EmptyTrigger, 0.6f, secondaryDry ? 0.85f : 1f);
                    nextEmpty = now + 0.3f;
                }
            }
            firePrev = cmd.Fire;
            secondaryPrev = cmd.Secondary;
        }

        // Someone else's armed mine near the car beeps from where it lies; the closer, the faster.
        private void Mines(float now)
        {
            if (now >= nextMineScan)
            {
                nextMineScan = now + 0.1f;
                nearMine = null;
                nearMineDistance = mineHearRange;
                var director = RaceDirector.Current;
                var sim = SimulationDriver.Current;
                if (director != null && sim != null)
                {
                    var mines = director.LiveMineHazards;
                    for (int i = 0; i < mines.Count; i++)
                    {
                        var mine = mines[i];
                        if (mine == null || mine.Owner == gameObject || mine.TriggerRadius <= 0f || !mine.IsArmed(sim.Tick)) continue;
                        float d = Vector3.Distance(mine.transform.position, transform.position);
                        if (d < nearMineDistance) { nearMine = mine; nearMineDistance = d; }
                    }
                }
            }
            if (nearMine == null || now < nextMineBeep) return;
            float closeness = 1f - nearMineDistance / mineHearRange;
            SfxPlayer.Instance.Play(GameCues.MineBeep, nearMine.transform.position, Mathf.Lerp(0.35f, 0.75f, closeness), 1f + 0.15f * closeness);
            nextMineBeep = now + Mathf.Lerp(0.55f, 0.14f, closeness);
        }

        // Pursuit: one siren on the nearest hunter.
        private void Siren(float master)
        {
            if (RaceSetup.Event == null || RaceSetup.Event.format != CircuitFormat.Pursuit || GameCues.Siren == null) return;
            RaceParticipant hunter = null;
            float best = float.MaxValue;
            foreach (var p in race.Participants)
            {
                if (p == null || p == self || !p.isActiveAndEnabled || RaceManager.IsOut(p)) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; hunter = p; }
            }
            if (siren == null) siren = MakeLoop("Audio_Siren", transform, GameCues.Siren, 12f, 110f);
            if (hunter == null) { if (siren.isPlaying) siren.Stop(); return; }
            siren.transform.position = hunter.transform.position;
            siren.volume = 0.45f * master;
            if (!siren.isPlaying) siren.Play();
        }

        // Train mission: wheel clatter on the locomotive, quicker with its speed.
        private void TrainWheels(float master)
        {
            var route = TrainMission.Current != null ? TrainMission.Current.Route : null;
            if (route == null || route.Locomotive == null || GameCues.TrainClatter == null) return;
            if (clatter == null) clatter = MakeLoop("Audio_TrainClatter", route.Locomotive, GameCues.TrainClatter, 15f, 220f);
            float speed = route.Velocity.magnitude;
            clatter.volume = Mathf.Clamp01(speed / 6f) * 0.7f * master;
            clatter.pitch = Mathf.Lerp(0.75f, 1.25f, speed / 30f);
            if (speed > 0.3f) { if (!clatter.isPlaying) clatter.Play(); }
            else if (clatter.isPlaying) clatter.Stop();
        }

        private static AudioSource MakeLoop(string name, Transform parent, AudioClip clip, float min, float max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.playOnAwake = false; s.volume = 0f;
            s.spatialBlend = 0.85f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = min; s.maxDistance = max;
            s.dopplerLevel = 0f;
            return s;
        }
    }
}
