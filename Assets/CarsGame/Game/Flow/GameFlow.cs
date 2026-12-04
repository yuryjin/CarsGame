using UnityEngine;
using UnityEngine.InputSystem;
using RacingGame.Core.Economy;
using RacingGame.Core.Platform;
using RacingGame.World;
using RacingGame.Core.Daily;

namespace RacingGame
{
    public enum FlowState { Menu, Racing, Results }
    public enum FirstSessionStage { Loading, MenuReady, FirstStart, FirstResults, NextStart }

    /// <summary>
    /// Top-level game loop of the single scene: menu → race (event + tier from the menu) →
    /// results → menu/garage. Applies event rules (laps, reverse, night, damage, pickups),
    /// upgrades to the player car, pause key, audio cues and payouts.
    /// </summary>
    [RequireComponent(typeof(RaceManager))]
    public sealed partial class GameFlow : MonoBehaviour
    {
        public RaceEventDefinition[] events;
        public DifficultyTier[] tiers;

        public FlowState State { get; private set; } = FlowState.Menu;
        public FirstSessionStage SessionStage { get; private set; }
        public RaceEventDefinition CurrentEvent => RaceSetup.Event;
        public int LastReward { get; private set; }
        public RacePayout LastPayout { get; private set; }
        public int LastTurretReward { get; private set; }
        public int LastFirstFinishBonus { get; private set; }
        public int LastTotalReward => LastReward * (LastRewardDoubled ? 2 : 1) + LastDailyBonus;
        public int LastStarsEarned { get; private set; }
        /// <summary>Finish time minus the previous best (ms); negative = new record. Valid when <see cref="LastHadPreviousBest"/>.</summary>
        public long LastBestDeltaMs { get; private set; }
        public bool LastHadPreviousBest { get; private set; }
        public bool LastWasPersonalBest { get; private set; }
        public int[] LastSectorDeltaMs { get; private set; }
        public Core.Save.SectorBest LastTrainingSectors { get; private set; }
        private GhostSectorTimes.Run personalGhostSectors, playerSectors;
        private int shownSectorCount;
        public bool LastBestComparable { get; private set; }
        public bool LastBestSetupKnown { get; private set; }
        private Core.Save.RecordSetup raceRecordSetup;
        private DifficultyTier tierBeforeDaily;
        /// <summary>Events this race unlocked (for the "Unlocked: …" toast and the Next button).</summary>
        public readonly System.Collections.Generic.List<RaceEventDefinition> LastUnlocked = new System.Collections.Generic.List<RaceEventDefinition>();
        public bool LastRewardDoubled { get; private set; }
        /// <summary>Daily race: first-finish bonus paid by the last race (0 = none) and the streak after it.</summary>
        public int LastDailyBonus { get; private set; }
        public int LastDailyStreak { get; private set; }
        /// <summary>True while the one-life "continue?" choice is open.</summary>
        public bool ContinueOpen { get; private set; }
        private bool continueUsed;
        private SpeedFx speedFx;
        private RaceOverlays overlays;
        public bool IsDoublingReward => doubling;
        public event System.Action<FlowState> StateChanged;

        private RaceManager race;
        private InputAction pauseAction;
        private CarController playerCar;
        private EngineAudio playerEngine;
        private SkyDirector sky;
        private TrackPath track;
        private AbyssTrack abyssTrack;
        private SpaceTrack spaceTrack;
        private StarRingTrack starRing;
        private WastelandTrack wasteland;
        private BrakingBoards brakingBoards;
        private MissionDirector mission;
        private TrainMission trainMission;
        private SettlementMission settlementMission;
        private TrackFork trackFork;
        private HotBombRace hotBomb;
        private PickupSpawner pickups;
        private HudScreen hud;
        private MenuScreens menus;
        private GhostRecorder recorder;
        private readonly System.Collections.Generic.List<GhostCar> ghosts = new System.Collections.Generic.List<GhostCar>();
        private int raceGeneration;               // invalidates async work (ghost loads, ads) from an earlier race
        private bool doubling;
        [System.Serializable] private class GhostSession { public string ghost; public string name; public int laps; }
        private static readonly Color GhostTint = new Color(0.6f, 0.8f, 1f, 0.35f);

        private void Awake()
        {
            race = GetComponent<RaceManager>();
            race.autoStart = false;
            hud = GetComponent<HudScreen>();
            menus = GetComponent<MenuScreens>();
            pickups = GetComponent<PickupSpawner>();
            recorder = GetComponent<GhostRecorder>() ?? gameObject.AddComponent<GhostRecorder>();
            if (GetComponent<DebugBus>() == null) gameObject.AddComponent<DebugBus>();   // QA channel; idle until the page sends a command
            if (GetComponent<OnboardingHints>() == null) gameObject.AddComponent<OnboardingHints>();
            if (GetComponent<PerfectStart>() == null) gameObject.AddComponent<PerfectStart>();
            if (GetComponent<ResultsAudio>() == null) gameObject.AddComponent<ResultsAudio>();
            speedFx = GetComponent<SpeedFx>() ?? gameObject.AddComponent<SpeedFx>();
            overlays = GetComponent<RaceOverlays>() ?? gameObject.AddComponent<RaceOverlays>();
            events = MergeResourceEvents(events);
            track = TrackPath.Instance;
            var map = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Driving") : null;
            pauseAction = map != null ? map.FindAction("Pause") : null;
            if (map != null && !map.enabled) map.Enable();
            sky = GetComponent<SkyDirector>() ?? FindFirstObjectByType<SkyDirector>();
            if (RaceSetup.Tier == null && tiers != null && tiers.Length > 0) RaceSetup.Tier = tiers[Mathf.Min(1, tiers.Length - 1)];
            if (RaceSetup.Event == null && events != null && events.Length > 0) RaceSetup.Event = events[0];
        }

        private void Start() { EnterMenu(); }

        // Events added after the scene was authored live in Resources/Events; the scene list stays the source for e1–e5.
        private static RaceEventDefinition[] MergeResourceEvents(RaceEventDefinition[] authored)
        {
            var list = new System.Collections.Generic.List<RaceEventDefinition>(authored ?? new RaceEventDefinition[0]);
            list.RemoveAll(e => e == null);
            foreach (var e in Resources.LoadAll<RaceEventDefinition>("Events"))
                if (e != null && !list.Exists(x => x.eventId == e.eventId)) list.Add(e);
            list.Sort((a, b) => a.order.CompareTo(b.order));
            return list.ToArray();
        }

        /// <summary>Today's daily race (built from the date; not part of <see cref="events"/>).</summary>
        public RaceEventDefinition DailyEvent => DailyRace.TodayEvent(events);

        private void OnEnable()
        {
            PlatformGlue.Ready += ObserveSessionMenu;
            StateChanged += ObserveSessionState;
            race.OnFieldSpawned += OnFieldSpawned;
            race.OnCountdownTick += OnCountdown;
            race.OnRaceStarted += OnStarted;
            race.OnRaceFinished += OnFinished;
            race.OnParticipantFinished += OnParticipantFinished;
        }

        private void OnDisable()
        {
            PlatformGlue.Ready -= ObserveSessionMenu;
            StateChanged -= ObserveSessionState;
            race.OnFieldSpawned -= OnFieldSpawned;
            race.OnCountdownTick -= OnCountdown;
            race.OnRaceStarted -= OnStarted;
            race.OnRaceFinished -= OnFinished;
            race.OnParticipantFinished -= OnParticipantFinished;
            Teardown();
            RestoreDailyTier();
            RestoreYesterdayPractice();
            RestoreFriendChallenge();
            RestoreTestDrive();
            RestoreRoomEvent();
        }

        /// <summary>Idempotent: undo every race-time rule and drop async work in flight.</summary>
        private void Teardown()
        {
            raceGeneration++;
            ReleaseReplayCar();
            if (recorder != null) recorder.Stop();
            ClearGhosts();
            if (hotBomb != null) { hotBomb.Stop(); Destroy(hotBomb); hotBomb = null; }
            if (race != null && race.State != RaceState.Idle) race.AbortRace();
            // A transition owns only the local menus. Visibility, ads and host overlays
            // must keep the next countdown/audio paused until their own resume callback.
            PauseController.Set(PauseReason.User | PauseReason.Menu, false);
            if (mission != null) { mission.Dispose(); Destroy(mission.gameObject); mission = null; }
            if (trainMission != null) { trainMission.Dispose(); Destroy(trainMission.gameObject); trainMission = null; }
            if (settlementMission != null) { settlementMission.Dispose(); Destroy(settlementMission.gameObject); settlementMission = null; }
            if (pickups != null) pickups.Clear();
            if (trackFork != null) { trackFork.Restore(); Destroy(trackFork.gameObject); trackFork = null; }
            if (spaceTrack != null) { spaceTrack.Restore(); Destroy(spaceTrack.gameObject); spaceTrack = null; }
            if (starRing != null) { starRing.Restore(); Destroy(starRing.gameObject); starRing = null; }
            if (wasteland != null) { wasteland.Restore(); Destroy(wasteland.gameObject); wasteland = null; }
            if (brakingBoards != null) { brakingBoards.gameObject.SetActive(false); Destroy(brakingBoards.gameObject); brakingBoards = null; }
            CarController.RamPushScale = 1f;
            if (abyssTrack != null) { abyssTrack.Restore(); Destroy(abyssTrack.gameObject); abyssTrack = null; }
            var director = RaceDirector.Current; if (director != null) director.ResetRace();   // no shell survives into the next race
            if (sky != null) sky.ApplyDefault();
            CarHealth.GlobalDamageMultiplier = 1f;
            if (track != null && track.reversed) { track.reversed = false; track.Build(); }
            continueUsed = false;
            ContinueOpen = false;
            if (speedFx != null) speedFx.SetVisible(false);
            if (overlays != null) overlays.SetVisible(false);
        }

        private void Update()
        {
            bool pausePressed = pauseAction != null ? pauseAction.WasPressedThisFrame()
                : (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
            if (State == FlowState.Racing && race.State >= RaceState.Countdown && race.State < RaceState.Finished && !(menus != null && menus.HandlingDrivingKey))
            {
                if (pausePressed)
                {
                    if (menus != null && menus.CloseRaceSettingsIfOpen()) return;
                    if (hud == null || !hud.CloseHelpIfOpen()) PauseController.Toggle(PauseReason.User);
                }
                else if (Gamepad.current?.buttonEast.wasPressedThisFrame == true)
                {
                    if (menus == null || !menus.CloseRaceSettingsIfOpen()) hud?.CloseHelpIfOpen();
                }
            }
            TickReplay();
            TickTestDrive();
            if (playerSectors != null && recorder.Recording)
            {
                playerSectors.Advance(recorder.Record);
                ShowCompletedSectors();
            }
        }

        // ---------- transitions ----------
        public void EnterMenu()
        {
            ReturningFromPractice = IsPractice && !IsGarageDrill && !IsBodyMeasurement || yesterdayPractice != null;
            ReturningFromTestDrive = IsTestDrive;
            bool resumeResult = IsPractice && practiceReturnResults != null;
            if (!resumeResult) practiceReturnResults = null;
            Teardown();
            RestoreDailyTier();
            RestoreYesterdayPractice();
            RestoreFriendChallenge();
            RestoreTestDrive();
            RestoreRoomEvent();
            if (hud != null) hud.SetVisible(false);
            SetState(resumeResult ? FlowState.Results : FlowState.Menu);
        }

        public void StartRace(RaceEventDefinition ev, DifficultyTier tier)
        {
            ev = ev != null ? ev : RaceSetup.Event;
            tier = tier != null ? tier : tierBeforeDaily != null ? tierBeforeDaily : RaceSetup.Tier;
            // A daily button, Retry or Next built before midnight must start today's race, not yesterday's.
            if (ev != yesterdayPractice && DailyRace.IsDaily(ev) && DailyRace.DayOf(ev) != DailyRace.Today) ev = DailyEvent;
            if (!PlatformGlue.IsReady) { MenuScreens.Toast(Loc.Get("common.loading")); return; }
            if (PlatformGlue.Save.LocalVersionTooNew) return;
            if (ev != null && !IsUnlocked(ev)) { MenuScreens.Toast(Loc.Get("events.locked")); return; }
            // A rejected request must leave the current race and any test-drive snapshot intact.
            if (IsTestDrive && ev != testDriveEvent) RestoreTestDrive();
            if (customEvent != null && ev != customEvent) { Destroy(customEvent); customEvent = null; }
            if (!IsTestDrive) practiceReturnResults = null;
            if (yesterdayPractice != null && ev != yesterdayPractice) RestoreYesterdayPractice();
            if (friendChallenge != null && ev != friendEvent)
            {
                if (tier == RaceSetup.Tier && tierBeforeChallenge != null) tier = tierBeforeChallenge;
                RestoreFriendChallenge();
            }
            bool standardEquipment = DailyRace.IsDaily(ev);
            if (standardEquipment)
            {
                if (tierBeforeDaily == null) tierBeforeDaily = tier;
                tier = tiers != null ? System.Array.Find(tiers, t => t != null && t.tierId == "normal") : null;
            }
            else tierBeforeDaily = null;
            RaceSetup.Event = ev;
            RaceSetup.Tier = tier;
            Teardown();
            int generation = raceGeneration;
            var tierSave = PlatformGlue.Save;   // remember the difficulty actually raced (direct PLAY, Next and Retry too)
            if (privateEvent == null && !IsTestDrive && friendChallenge == null && !standardEquipment && tier != null && tierSave != null && tierSave.Data.settings.tier != tier.tierId) { tierSave.Data.settings.tier = tier.tierId; tierSave.MarkDirty(); }

            // Event rules
            race.tier = tier;
            race.laps = ev != null ? ev.laps : 3;
            race.aiCountOverride = ev != null ? ev.aiCountOverride : -1;
            ConfigureCircuit(ev, false);
            if (ev != null && ev.mode == EventMode.Mission)
            {
                if (ev.eventId == TrainMission.EventId) trainMission = TrainMission.Create(race);
                else if (SettlementMission.Supports(ev.eventId)) settlementMission = SettlementMission.Create(race);
                else mission = MissionDirector.Create(race);
            }
            bool onCircuit = ev == null || ev.mode == EventMode.Race;
            CarHealth.GlobalDamageMultiplier = ev != null ? ev.damageMultiplier : 1f;
            CarController.RamPushScale = ev != null ? ev.ramPush : 1f;

            if (practiceReturnResults == null)
            {
                LastReward = 0; LastStarsEarned = 0; LastRewardDoubled = false; LastDailyBonus = 0; LastDailyStreak = 0;
                LastPayout = default; LastTurretReward = LastFirstFinishBonus = 0;
                LastBestDeltaMs = 0; LastHadPreviousBest = false; LastWasPersonalBest = false; LastUnlocked.Clear();
                LastBestComparable = LastBestSetupKnown = false;
            }
            // The daily race is the same race for everyone that day: AI and weapon streams from the day's seed.
            if (DailyRace.IsDaily(ev)) { var director = RaceDirector.Current ?? RaceDirector.Instance; if (director != null) director.Reseed(DailyChallenge.For(DailyRace.DayOf(ev)).Seed); }
            raceRecordSetup = null;
            if (MenuCameraDirector.Instance != null) MenuCameraDirector.Instance.Activate(false);   // camera hand-over before cars exist
            race.StartRace();
            if (race.State == RaceState.Idle) { EnterMenu(); return; }
            if (abyssTrack != null && spaceTrack == null && race.Player != null) abyssTrack.Follow(race.Player.Progress);
            if (starRing != null) starRing.Follow(race);
            if (trackFork != null) trackFork.FollowVolcano(race, hud);
            if (onCircuit && pickups != null) pickups.Spawn(ev != null ? ev.pickupCount : 9);
            LayMineField(ev);
            if (hud != null) hud.SetVisible(true);
            if (speedFx != null) speedFx.SetVisible(true);
            if (overlays != null) overlays.SetVisible(true);
            SetState(FlowState.Racing);
            if (privateEvent == null && onCircuit && !IsTestDrive && yesterdayPractice == null && (ev == null || !ev.IsCustom)) SpawnGhosts(ev, generation);
        }

        private void RestoreDailyTier()
        {
            if (tierBeforeDaily == null) return;
            RaceSetup.Tier = tierBeforeDaily;
            tierBeforeDaily = null;
        }

        private void ConfigureCircuit(RaceEventDefinition ev, bool viewing)
        {
            bool onCircuit = ev == null || ev.mode == EventMode.Race;
            var preset = sky != null ? sky.PresetFor(ev != null ? ev.sky : null, ev != null && ev.night) : null;
            var signMaterial = onCircuit && track != null && !IsTestDrive ? AbyssTrack.SceneryMaterial() : null;
            if (track != null) { track.reversed = ev != null && ev.reversed; track.Build(); }
            if (ev != null && ev.wastelandTrack && track != null) wasteland = WastelandTrack.Create(track);
            else if (ev != null && ev.starRingTrack && track != null) starRing = StarRingTrack.Create(track, race, viewing || ev.IsPractice);
            else if (ev != null && (ev.abyssTrack || ev.spaceTrack) && track != null)
            {
                abyssTrack = AbyssTrack.Create(track);
                if (ev.spaceTrack) spaceTrack = SpaceTrack.Create(track, abyssTrack);
            }
            if (track != null && TrackFork.AppliesTo(ev))
            {
                trackFork = TrackFork.Create(track, !viewing && pickups != null && (ev == null || ev.pickupCount > 0),
                    ev != null ? ev.mountainFork : MountainFork.Bridge);
                if (!viewing && trackFork != null && ev != null && ev.format == CircuitFormat.Relay) trackFork.gameObject.AddComponent<RelayRace>().Build(race, track, hud, signMaterial, ev);
                if (!viewing && trackFork != null && ev != null && ev.format == CircuitFormat.Pursuit) trackFork.gameObject.AddComponent<PursuitRace>().Follow(race);
                if (!viewing && !IsTestDrive && trackFork != null) trackFork.gameObject.AddComponent<GrandstandReaction>().Watch(race, track);
                if (!viewing && trackFork != null) trackFork.gameObject.AddComponent<DriftTireMarks>().Follow(race);
                if (trackFork != null && preset != null && preset.lampsOn && signMaterial != null)
                    trackFork.gameObject.AddComponent<CornerReflectors>().Build(track, signMaterial);
            }
            if (signMaterial != null) brakingBoards = BrakingBoards.Create(track, signMaterial);
            if (sky != null) sky.Apply(preset);
        }

        // Arena: the fight zone; a race: slalom gates on the straights. Seeded from the race, so the daily race matches for everyone.
        private void LayMineField(RaceEventDefinition ev)
        {
            int count = ev != null ? ev.MineFieldCount : 0;
            var director = RaceDirector.Current ?? RaceDirector.Instance;
            if (count <= 0 || director == null) return;
            var arena = race.spawner != null ? race.spawner.Arena : null;
            IMineFieldSite site = arena != null ? arena : track != null ? new TrackMineSite(track) : null;
            director.Field.Lay(director, site, count, director.raceSeed ^ 0x6d696e65, arena != null ? 10f : 20f);
        }

        // ---------- ghosts (async multiplayer) ----------
        // Stable across builds/runtimes (string.GetHashCode is not): FNV-1a over event id, direction and layout version.
        private const int LayoutVersion = 2;
        private int TrackHash(RaceEventDefinition ev)
        {
            unchecked
            {
                uint h = 2166136261u;
                int version = track != null && track.Fork != null ? TrackFork.LayoutVersion
                    : spaceTrack != null ? SpaceTrack.LayoutVersion
                    : abyssTrack != null ? AbyssTrack.LayoutVersion
                    : starRing != null ? StarRingTrack.LayoutVersion
                    : wasteland != null ? WastelandTrack.LayoutVersion : LayoutVersion;
                string s = (ev != null ? ev.eventId : "e1") + "|" + (track != null && track.reversed ? "R" : "F") + "|" + version + "|" + (track != null ? Mathf.RoundToInt(track.Length) : 0);
                foreach (char c in s) h = (h ^ c) * 16777619u;
                return (int)h;
            }
        }

        private void ClearGhosts()
        {
            foreach (var g in ghosts) if (g != null) Destroy(g.gameObject);
            ghosts.Clear();
            personalGhostSectors = playerSectors = null;
            if (practiceReturnResults == null)
            {
                LastSectorDeltaMs = null;
                LastTrainingSectors = null;
            }
            shownSectorCount = 0;
        }

        private async void SpawnGhosts(RaceEventDefinition ev, int generation)
        {
            if (track != null) playerSectors = new GhostSectorTimes.Run(track, race.laps);
            var prefab = race.spawner != null ? race.spawner.raceCarPrefab : null;
            if (prefab == null) return;
            int hash = TrackHash(ev);
            var save = PlatformGlue.Save;
            string eventId = ev != null ? ev.eventId : "e1";
            var personal = save?.Data.personalGhosts;
            if (personal != null && personal.ResolveLegacy(eventId, hash, race.laps,
                record => GhostSectorTimes.Measure(track, record, race.laps) != null)) save.MarkDirty();
            var own = personal?.Find(eventId, hash, race.laps);
            if (own != null)
            {
                AddGhost(GhostCar.Spawn(prefab, own, GhostTint, race.Player != null ? race.Player.transform : null));
                personalGhostSectors = GhostSectorTimes.MeasureLaps(track, own, race.laps);
            }

            if (ev != null && ev.twist == RaceTwist.TimeTrial) return;
            long target = RivalTarget(ev, hash, race.laps, own);
            var choice = preparedRival;
            preparedRival = null;
            if (choice != null && choice.Replay.TrackHash == hash && choice.Laps == race.laps && choice.TargetMs == target && choice.EventId == ev?.eventId)
            {
                AddGhost(GhostCar.Spawn(prefab, choice.Replay, GhostTint));
                return;
            }
            var sessions = PlatformGlue.Platform?.Sessions;
            if (sessions == null) return;
            // Yandex sessions filter by numeric meta1..meta3: meta1 = event/layout hash, meta2 = finish time (ms).
            var r = await sessions.LoadOpponentsAsync(3, "{\"meta1\":" + EventMeta(ev) + "}");
            if (this == null || generation != raceGeneration || State != FlowState.Racing || !r.Ok) return;   // race changed meanwhile
            if (target > 0)
            {
                var match = ChooseRival(r.Value, ev, hash, race.laps, target);
                if (match != null) AddGhost(GhostCar.Spawn(prefab, match.Replay, GhostTint));
                return;
            }
            if (r.Value == null) return;
            foreach (var payload in r.Value)
            {
                var session = ParseSession(payload);
                var rec = session != null ? Core.Ghost.GhostRecord.FromBase64(session.ghost) : null;
                if (rec == null || rec.TrackHash != hash || session.laps != 0 && session.laps != race.laps || ghosts.Count >= 4) continue;
                if (!string.IsNullOrEmpty(session.name)) rec.PlayerName = UiFactory.Escape(session.name);
                AddGhost(GhostCar.Spawn(prefab, rec, GhostTint));
            }
        }

        /// <summary>Positive, stable numeric id for the event + direction (Yandex session meta fields are numbers).</summary>
        private int EventMeta(RaceEventDefinition ev) => SessionMeta(TrackHash(ev));

        // A ghost that arrives after GO starts from the elapsed race time instead of frozen at the line.
        private void AddGhost(GhostCar g)
        {
            ghosts.Add(g);
            if (race.State == RaceState.Racing || race.State == RaceState.Finishing) g.Begin(race.RaceStartTime);
        }

        // The template JS normalises each opponent session to {"ghost": base64, "name": "..."}.
        private static GhostSession ParseSession(string payload)
        {
            try { return string.IsNullOrEmpty(payload) ? null : JsonUtility.FromJson<GhostSession>(payload); } catch { return null; }
        }

        public void RetryRace()
        {
            if (maneuverApproach.HasValue) { RetryManeuver(maneuverApproach.Value); return; }
            if (IsTestDrive)
            {
                string body = race.spawner.playerBodyId;
                var lesson = CurrentPractice;
                EnterMenu();
                StartDrive(body, lesson);
            }
            else StartRace(RaceSetup.Event, RaceSetup.Tier);
        }

        private void SetState(FlowState s) { State = s; StateChanged?.Invoke(s); }

        private void ObserveSessionMenu()
        {
            if (SessionStage == FirstSessionStage.Loading && State == FlowState.Menu && PlatformGlue.IsReady)
                SessionStage = FirstSessionStage.MenuReady;
        }

        private void ObserveSessionState(FlowState state)
        {
            if (state == FlowState.Menu) ObserveSessionMenu();
            else if (state == FlowState.Results && SessionStage == FirstSessionStage.FirstStart && !IsTestDrive)
                SessionStage = FirstSessionStage.FirstResults;
        }

        // ---------- race events ----------
        private void OnFieldSpawned()
        {
            var player = race.Player;
            if (player == null) return;
            playerCar = player.Car;
            var save = PlatformGlue.Save;
            if (save != null)
            {
                bool standardEquipment = privateEvent != null || DailyRace.IsDaily(RaceSetup.Event);
                var equipment = standardEquipment ? new Core.Save.ProgressData() : friendChallenge != null ? ChallengeEquipment() : save.Data.progress;
                if (standardEquipment || friendChallenge != null) RewardedOffers.ClearLastRaceTrial();
                // Selecting the primary resets its base stats, so upgrades and tuning follow it.
                PlayerProgression.ApplyWeapons(player.Weapons, equipment.weapons, equipment.equippedSecondary, equipment.equippedPrimary);
                player.Weapons.ConfigureLoadout(!equipment.fullArsenal,
                    (PrimaryWeaponType)equipment.equippedPrimary, (PrimaryWeaponType)equipment.reservePrimary);
                // A rewarded "try it for one race" level rides on top of the saved levels and is used up here.
                var appliedUpgrades = IsTestDrive || RaceSetup.Event != null && RaceSetup.Event.IsCustom || standardEquipment || friendChallenge != null ? equipment.upgrades : RewardedOffers.ConsumeTrial(equipment.upgrades);
                PlayerProgression.ApplyTo(playerCar, player.Health, playerCar.GetComponent<CarCannon>(), appliedUpgrades,
                    (Core.Economy.CarBuild)equipment.buildPreset);
                if (!IsTestDrive)
                    raceRecordSetup = new Core.Save.RecordSetup
                    {
                        captured = true,
                        tier = RaceSetup.Tier != null ? RaceSetup.Tier.tierId : "normal",
                        body = player.GetComponent<CarBody>()?.BodyId ?? CarBodies.DefaultId,
                        trackHash = TrackHash(RaceSetup.Event), laps = race.laps, build = equipment.buildPreset,
                        upgrades = appliedUpgrades == null ? null : (int[])appliedUpgrades.Clone(),
                        weapons = equipment.weapons == null ? null : (int[])equipment.weapons.Clone(),
                        primary = (int)player.Weapons.LoadoutFirst, reserve = (int)player.Weapons.LoadoutSecond,
                        secondary = (int)player.Weapons.secondaryType, fullArsenal = !player.Weapons.CompactLoadout
                    };
                if (privateEvent == null) PlayerCosmetics.Apply(playerCar.gameObject, save.Data.progress);
            }
            else if (!IsTestDrive) RewardedOffers.ConsumeTrial(null);

            // Brake + steer drifts and charges a boost (player only; the AI keeps the plain brake).
            playerCar.driftEnabled = true;
            playerCar.DriftBoosted += OnDriftBoost;
            var ev = RaceSetup.Event;
            EventRules.Apply(ev != null ? ev.twist : RaceTwist.None, race);
            if (raceRecordSetup != null)
            {
                raceRecordSetup.primary = (int)player.Weapons.LoadoutFirst;
                raceRecordSetup.reserve = (int)player.Weapons.LoadoutSecond;
                raceRecordSetup.secondary = (int)player.Weapons.secondaryType;
                raceRecordSetup.fullArsenal = !player.Weapons.CompactLoadout;
            }
            if (ev != null && ev.twist == RaceTwist.HotBomb)
            {
                hotBomb = gameObject.AddComponent<HotBombRace>();
                hotBomb.Initialize(race);
            }
            // AI gunners line up a shot before firing, so the target sees the warning; longer on easier tiers.
            // A lane change stretches this base inside BotAim. Hard still keeps a window long enough to dodge.
            float telegraph = BotAim.BaseTelegraph(RaceSetup.TierId);
            bool hard = RaceSetup.TierId == "hard";
            foreach (var p in race.Participants)
            {
                if (p == null || p.isPlayer) continue;
                var gunner = p.GetComponent<AiGunner>();
                if (gunner != null) { gunner.telegraphSeconds = telegraph; gunner.hardTier = hard; }
            }

            if (playerCar.GetComponent<PlayerEffects>() == null) playerCar.gameObject.AddComponent<PlayerEffects>();
            if (playerCar.GetComponent<PlayerRaceCues>() == null) playerCar.gameObject.AddComponent<PlayerRaceCues>();
            // Engine, tyres and wind for the player; revs with the pedal during the countdown.
            playerEngine = playerCar.GetComponent<EngineAudio>() ?? playerCar.gameObject.AddComponent<EngineAudio>();
            playerEngine.SetRunning(true);
            foreach (var p in race.Participants)
            {
                var health = p.Health; var participant = p;
                if (health == null) continue;
                health.HitResolved += (hit, result) => { if (hud != null) hud.ShowCombatHit(participant, hit, result); };
                float lastHp = health.Health;
                int hitIndex = 0;
                health.OnHealthChanged += (cur, max) =>
                {
                    // Only real HP loss sounds like a hit (heals and max-HP changes also raise this event).
                    if (cur < lastHp - 0.01f)
                    {
                        hitIndex++;
                        var clip = participant.isPlayer ? SfxSynth.HitMetal : SfxSynth.HitVariant(hitIndex);
                        SfxPlayer.Instance.Play(clip, participant.transform.position, participant.isPlayer ? 0.85f : 0.7f, 0.92f + 0.08f * (hitIndex % 3));
                    }
                    lastHp = cur;
                };
                health.OnDied += attacker => { SfxPlayer.Instance.Play(SfxSynth.Wreck, participant.transform.position, 1f); OnWreck(participant, attacker); };
                p.Progress.LapCompleted += (lap, t) => {
                    if (!participant.isPlayer) return;
                    SfxPlayer.Instance.PlayUi(SfxSynth.LapDing);
                    if (RaceSetup.Event != null && RaceSetup.Event.abyssTrack && !RaceSetup.Event.spaceTrack && lap < race.laps && lap <= 2)
                        hud?.ShowHint(Loc.Get(lap == 1 ? "abyss.open" : "abyss.narrow"), 6f);
                };
            }
        }

        private static readonly Color KillColor = new Color(1f, 0.85f, 0.25f), DeathColor = new Color(1f, 0.35f, 0.25f);

        // Kill confirmation for the player's own kills, and who got the player.
        private void OnWreck(RaceParticipant victim, GameObject attacker)
        {
            if (hud == null || race.Player == null) return;
            var player = race.Player;
            if (!victim.isPlayer && attacker != null && attacker == player.gameObject)
            {
                hud.ShowEvent(Loc.Format("hud.kill", "name", UiFactory.Escape(HudScreen.GetLocalizedRacerName(victim.displayName, victim.isPlayer))), KillColor);
                SfxPlayer.Instance.PlayUi(SfxSynth.KillSting, 0.8f);
                var impulse = Camera.main != null ? Camera.main.GetComponent<CameraImpulse>() : null;
                if (impulse != null) impulse.AddImpulse(0.2f);
            }
            else if (victim.isPlayer)
            {
                var killer = attacker != null ? attacker.GetComponent<RaceParticipant>() : null;
                hud.ShowEvent(killer != null ? Loc.Format("hud.killed_by", "name", UiFactory.Escape(HudScreen.GetLocalizedRacerName(killer.displayName, killer.isPlayer))) : Loc.Get("hud.wrecked"), DeathColor);
                if (victim.Health != null && !victim.Health.respawnOnDeath && !race.HasFinished(victim)) OfferContinue(victim);
            }
        }

        private static readonly Color[] DriftColors = { Color.white, new Color(0.35f, 0.75f, 1f), new Color(1f, 0.65f, 0.15f), new Color(1f, 0.3f, 0.85f) };

        private void OnDriftBoost(int stage, float seconds)
        {
            if (hud != null) hud.ShowEvent(Loc.Format("hud.drift_boost", "n", stage), DriftColors[Mathf.Clamp(stage, 0, 3)]);
            SfxPlayer.Instance.PlayUi(GameCues.DriftBoost, 0.35f + 0.15f * stage, 0.95f + 0.05f * stage);
            var impulse = Camera.main != null ? Camera.main.GetComponent<CameraImpulse>() : null;
            if (impulse != null) impulse.AddImpulse(0.05f * stage);
        }

        // ---------- one-life: continue with a rewarded ad, once per race ----------
        private void OfferContinue(RaceParticipant player)
        {
            int generation = raceGeneration;
            bool canWatch = yesterdayPractice == null && !continueUsed && RewardedOffers.Available;
            if (!canWatch || overlays == null)
            {
                if (hud != null) hud.ShowEvent(Loc.Get("hud.eliminated"), DeathColor);
                StartCoroutine(EndAfter(2.5f, generation));
                return;
            }
            ContinueOpen = true;
            overlays.ShowContinuePrompt(6f, () => WatchToContinue(player, generation), () => GiveUp(generation));
        }

        private async void WatchToContinue(RaceParticipant player, int generation)
        {
            bool Valid() => this != null && generation == raceGeneration && player != null && player.Health != null && player.Health.IsDead
                            && (race.State == RaceState.Racing || race.State == RaceState.Finishing);
            if (!Valid()) { GiveUp(generation); return; }   // never start an ad that could not be rewarded
            bool granted = await RewardedOffers.ShowAsync(() => { continueUsed = true; player.Health.ReviveNow(); }, Valid);
            if (this == null || generation != raceGeneration) return;
            ContinueOpen = false;
            if (overlays != null) overlays.HideContinuePrompt();
            if (!granted) GiveUp(generation);
        }

        private void GiveUp(int generation)
        {
            if (generation != raceGeneration) return;
            ContinueOpen = false;
            if (overlays != null) overlays.HideContinuePrompt();
            race.EndForPlayerOut();
        }

        private System.Collections.IEnumerator EndAfter(float seconds, int generation)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (generation == raceGeneration) race.EndForPlayerOut();
        }

        private void OnCountdown(int value)
        {
            SfxPlayer.Instance.PlayUi(value > 0 ? SfxSynth.Beep : SfxSynth.Go);
            if (value == 0)
            {
                var impulse = Camera.main != null ? Camera.main.GetComponent<CameraImpulse>() : null;
                if (impulse != null) impulse.AddImpulse(0.15f);
            }
        }
        private void OnStarted()
        {
            if (!IsTestDrive)
            {
                if (SessionStage == FirstSessionStage.MenuReady) SessionStage = FirstSessionStage.FirstStart;
                else if (SessionStage == FirstSessionStage.FirstResults) SessionStage = FirstSessionStage.NextStart;
            }
            if (playerEngine != null) playerEngine.SetRunning(true);
            if (friendChallenge != null) hud?.ShowHint(Loc.Format("challenge.target", "t", UiFactory.FormatMilliseconds(FriendTargetMs)), 8f);
            foreach (var g in ghosts) if (g != null) g.Begin(race.RaceStartTime);
            if (privateEvent == null && !IsTestDrive && yesterdayPractice == null && (RaceSetup.Event == null || !RaceSetup.Event.IsCustom) && trainMission == null && settlementMission == null && race.Player != null)
                recorder.Begin(race.Player, TrackHash(RaceSetup.Event), UiFactory.Escape(PlatformGlue.Platform != null ? PlatformGlue.Platform.Player.Name : "You"));
        }
        private void OnParticipantFinished(RaceParticipant p)
        {
            if (privateEvent != null || IsTestDrive || yesterdayPractice != null) return;
            if (!p.isPlayer) return;
            SfxPlayer.Instance.PlayUi(SfxSynth.Finish);
            if (!recorder.Recording) return;
            var rec = recorder.Stop(race.PlayerElapsedTime);
            if (rec == null || rec.Samples.Count < 10) return;
            if (playerSectors != null && playerSectors.Finish(rec) && personalGhostSectors != null)
            {
                ShowCompletedSectors();
                LastSectorDeltaMs = new int[3];
                for (int i = 0; i < playerSectors.Count; i++)
                    LastSectorDeltaMs[i % 3] += playerSectors.Duration(i) - personalGhostSectors.Duration(i);
            }
            string encoded = rec.ToBase64();
            if (string.IsNullOrEmpty(encoded)) return; // An incomplete or oversized replay cannot replace a valid best.
            var save = PlatformGlue.Save;
            var ev = RaceSetup.Event;
            if (save != null && (ev == null || ev.mode == EventMode.Race) && save.Data.personalGhosts.KeepBest(
                ev != null ? ev.eventId : "e1", race.laps, encoded, System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
                save.MarkDirty();
            if (ev != null && ev.twist == RaceTwist.TimeTrial) return;
            var sessions = PlatformGlue.Platform?.Sessions;
            if (sessions != null)
            {
                sessions.Commit(encoded);
                _ = sessions.PushAsync("{\"meta1\":" + EventMeta(RaceSetup.Event) + ",\"meta2\":" + rec.DurationMilliseconds + ",\"meta3\":" + race.laps + "}");
            }
        }

        private void ShowCompletedSectors()
        {
            if (personalGhostSectors == null) return;
            for (; shownSectorCount < playerSectors.Count; shownSectorCount++)
                hud?.ShowSectorDelta(track, shownSectorCount % 3,
                    playerSectors.Duration(shownSectorCount) - personalGhostSectors.Duration(shownSectorCount));
        }

        private void OnFinished(RaceResults results)
        {
            if (privateEvent != null)
            {
                playerEngine?.SetRunning(false);
                if (Room?.Seat == 0) Room.ReportFinish(results);
                return;
            }
            if (IsTestDrive) { EnterMenu(); return; }
            if (yesterdayPractice != null) { EndYesterdayPractice(results.Player); return; }
            results.LastHits = hud != null ? hud.SnapshotLastHits() : null;
            if (hotBomb != null) hotBomb.Stop();
            if (playerEngine != null) playerEngine.SetRunning(false);
            recorder.Stop();                                   // DNF path never reached OnParticipantFinished
            if (ContinueOpen) { ContinueOpen = false; if (overlays != null) overlays.HideContinuePrompt(); }
            var me = results.Player;
            if (me != null && !me.Finished) playerSectors?.Advance(recorder.Record, stopped: true);
            var save = PlatformGlue.Save;
            var ev = RaceSetup.Event;
            if (ev != null && ev.IsCustom)
            {
                PlatformGlue.Platform?.SetGameplayActive(false);
                if (hud != null) hud.SetVisible(false);
                SetState(FlowState.Results);
                return;
            }
            float mult = RaceSetup.Tier != null ? RaceSetup.Tier.rewardMultiplier : 1f;
            // A tied arena place pays the same kill bonus regardless of which rivals were hit.
            int[] killsPerVictim = results.IsArena && me != null ? new[] { me.Kills } : me?.KillsPerVictim;
            LastPayout = me != null ? Economy.Payout(me.Position, me.Finished, me.Laps, race.laps, killsPerVictim, mult) : default;
            if (mission != null) LastPayout = mission.Payout(me, mult);
            LastTurretReward = me != null && starRing != null ? Mathf.RoundToInt(me.TurretPoints * mult) : 0;
            LastReward = LastPayout.Total + LastTurretReward;
            bool firstFinish = save != null && !save.Data.progress.bests.Exists(b => b != null && (b.bestTimeMs > 0 || b.hasArenaScore));
            LastFirstFinishBonus = me != null && save != null ? Economy.WithFirstRaceFloor(LastReward, me.Finished, firstFinish) - LastReward : 0;
            LastReward += LastFirstFinishBonus;
            LastRewardFinished = me != null && me.Finished;

            string featuredId = ev != null && ev.mode == EventMode.Race && ev.featuredRival != null ? ev.featuredRival.rivalId : null;
            var featured = string.IsNullOrEmpty(featuredId) ? null : results.Entries.Find(entry => entry.RivalId == featuredId);
            LastChallengeBody = null;
            int runStars = 0;
            bool daily = DailyRace.IsDaily(ev);
            if (ev != null && me != null && !daily)   // the daily race has no stars (they count towards the event total)
            {
                runStars = ev.StarMask(me);
                LastStarsEarned = runStars;
            }

            if (save != null && me != null)
            {
                int previousStars = save.Data.TotalStars;
                var row = save.Local;
                row.coinsEarned += LastReward;
                row.races++;
                row.kills += me.Kills; row.deaths += me.Deaths;
                var actualBody = race.Player != null ? race.Player.GetComponent<CarBody>() : null;
                if (actualBody != null) Core.Save.BodyMastery.Record(row, actualBody.Class, me.Shortcuts, me.DriftBoosts, me.Kills, me.BombPasses);
                if (me.Finished)
                {
                    if (actualBody != null)
                    {
                        Core.Save.DriverProfile.Finish(row, actualBody.BodyId);
                        if (ev != null && ev.mode == EventMode.Race)
                            LastChallengeBody = CarBodies.GrantChallenge(save.Data.progress.cosmetics, actualBody.Class, me.Shortcuts, me.Rams, true);
                    }
                    if (ev != null && ev.mode == EventMode.Race && me.TotalTime > 0)
                    {
                        var progress = save.Data.progress;
                        foreach (var rival in results.Entries)
                            if (!rival.IsPlayer && rival.Finished && rival.TotalTime > 0)
                                progress.closestFinish = Core.Save.DriverProfile.Closest(progress.closestFinish, new Core.Save.FinishGap
                                {
                                    eventId = ev.eventId, rival = rival.Name,
                                    driverMs = (long)System.Math.Round(me.TotalTime * 1000), rivalMs = (long)System.Math.Round(rival.TotalTime * 1000)
                                });
                    }
                    if (featured != null && featured.Finished) Core.Save.RivalScore.Record(row, featured.RivalId, me.Position < featured.Position);
                    if (me.Position == 1) row.wins++;
                }
                if (ev != null)
                {
                    var best = save.Data.progress.bests.Find(b => b.eventId == ev.eventId);
                    if (raceRecordSetup != null) raceRecordSetup.continued = continueUsed;
                    bool timed = ev.mode != EventMode.Arena;
                    if (me.Finished)
                        Core.Save.RecentAttempts.Record(save.Data.progress, row.deviceId + "/" + row.races.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ev.eventId, (long)(me.TotalTime * 1000d), DailyRace.NowUnixMs, raceRecordSetup, timed ? (int?)null : me.ArenaPoints.Total);
                    if (timed && me.Finished && best != null && best.bestTimeMs > 0)
                    {
                        LastHadPreviousBest = true;
                        LastBestDeltaMs = (long)(me.TotalTime * 1000.0) - best.bestTimeMs;
                        LastBestSetupKnown = best.setup != null && best.setup.IsKnown;
                        LastBestComparable = Core.Save.RecordSetup.Same(best.setup, raceRecordSetup);
                    }
                    LastWasPersonalBest = me.Finished && (!LastHadPreviousBest || LastBestDeltaMs < 0);
                    if (best == null)
                    {
                        best = new Core.Save.EventBest { eventId = ev.eventId, bestTimeMs = timed && me.Finished ? (long)(me.TotalTime * 1000.0) : 0, stars = runStars };
                        save.Data.progress.bests.Add(best);
                    }
                    else
                    {
                        if (timed && me.Finished)
                        {
                            long ms = (long)(me.TotalTime * 1000.0);
                            if (ms < best.bestTimeMs || best.bestTimeMs <= 0) best.bestTimeMs = ms;
                        }
                        best.stars |= runStars;
                    }
                    if (!timed && me.Finished)
                    {
                        LastHadPreviousBest = best.hasArenaScore;
                        LastWasPersonalBest = !best.hasArenaScore || me.ArenaPoints.Total > best.arenaPoints;
                        if (LastWasPersonalBest) best.arenaPoints = me.ArenaPoints.Total;
                        best.hasArenaScore = true;
                    }
                    if (timed && (LastWasPersonalBest || me.Finished && LastHadPreviousBest && LastBestDeltaMs == 0 && !LastBestSetupKnown))
                        best.setup = raceRecordSetup?.Copy();
                    if (playerSectors != null)
                        LastTrainingSectors = best.KeepSectors(TrackHash(ev), race.laps, playerSectors.BestDurations());
                    if (!daily) UnlockNext(ev, me.Finished && me.Position <= 3, previousStars, save);
                    if (ev.eventId == Core.Economy.RaceCups.ChapterEvents[2])
                        Core.Economy.RaceCups.FinishChapter(save.Data.progress, ev.eventId, me.Finished && featured != null && me.Position < featured.Position);
                    if (daily) RecordDaily(ev, me, save, row);
                    var discipline = ev.mode == EventMode.Race ? Core.Save.WeeklyDiscipline.Circuit
                        : ev.mode == EventMode.Arena ? Core.Save.WeeklyDiscipline.Arena : Core.Save.WeeklyDiscipline.Mission;
                    Core.Save.WeeklyGoals.Record(save.Data.progress, DailyRace.NowUnixMs, discipline, me.Finished, me.Position, me.Kills, me.Deaths);
                }
                Core.Economy.RaceCups.GrantCompleted(save.Data.progress);
                save.MarkDirty();
            }
            GetComponent<PlatformGlue>()?.AfterRaceRecorded();   // flush → leaderboards → interstitial, in that order
            if (hud != null) hud.SetVisible(false);
            SetState(FlowState.Results);
        }

        public string LastChallengeBody { get; private set; }
        public bool LastRewardFinished { get; private set; }

        /// <summary>Daily race finish: streak, the once-a-day bonus, and pruning of old daily bests.</summary>
        private void RecordDaily(RaceEventDefinition ev, RaceResultEntry me, Core.Save.SaveService save, Core.Save.DeviceLedger row)
        {
            int day = DailyRace.DayOf(ev);
            var d = save.Data.progress.daily ??= new Core.Save.DailyData();
            d.finishDays ??= new System.Collections.Generic.List<int>();
            d.claims ??= new System.Collections.Generic.List<Core.Save.DailyClaim>();
            if (me.Finished)
            {
                if (!d.finishDays.Contains(day)) { d.finishDays.Add(day); d.finishDays.Sort(); }
                d.finishDays.RemoveAll(x => x < day - Core.Save.DailyData.KeepDays);
                // One bonus per day, kept as a day-keyed claim (not in this device's ledger row), so merged saves
                // of two devices that both finished today pay it once.
                if (!d.Claimed(day))
                {
                    LastDailyBonus = DailyChallenge.FirstFinishReward(DailyChallenge.StreakEndingAt(d.finishDays, day));
                    d.claims.Add(new Core.Save.DailyClaim { day = day, coins = LastDailyBonus });
                }
            }
            LastDailyStreak = DailyChallenge.CurrentStreak(d.finishDays, day);
            // Keep a week of daily bests; the board has the rest.
            save.Data.progress.bests.RemoveAll(b => b != null && b.eventId != null && b.eventId.Length > 1 && b.eventId[0] == 'd' && char.IsDigit(b.eventId[1])
                && int.TryParse(b.eventId.Substring(1), out int bd) && bd < day - 7);
        }


        private void UnlockNext(RaceEventDefinition finished, bool podium, int previousStars, Core.Save.SaveService save)
        {
            if (events == null) return;
            int stars = save.Data.TotalStars;
            foreach (var e in events)
            {
                if (e == null || string.IsNullOrEmpty(e.unlockAfterEventId) || save.Data.progress.unlockedEvents.Contains(e.eventId)) continue;
                bool openedByPlace = podium && e.unlockAfterEventId == finished.eventId;
                if (!openedByPlace && !e.OpenedByStars(stars)) continue;
                save.Data.progress.unlockedEvents.Add(e.eventId);
                if (!e.OpenedByStars(previousStars)) LastUnlocked.Add(e);
            }
        }

        /// <summary>The event the results screen's "Next" starts: the first unlocked one after <paramref name="current"/> in menu order, else the current one again.</summary>
        public RaceEventDefinition NextEvent(RaceEventDefinition current)
        {
            if (events == null || events.Length == 0) return current;
            var ordered = new System.Collections.Generic.List<RaceEventDefinition>(events);
            ordered.RemoveAll(e => e == null);
            ordered.Sort((a, b) => a.order.CompareTo(b.order));
            if (DailyRace.IsDaily(current)) return current;   // "Next" after the daily race is another go at it
            int at = current != null ? ordered.IndexOf(current) : -1;
            for (int i = at + 1; i < ordered.Count; i++) if (IsUnlocked(ordered[i])) return ordered[i];
            return current != null ? current : ordered[0];
        }

        public bool IsUnlocked(RaceEventDefinition e)
        {
            if (e == null) return false;
            if (string.IsNullOrEmpty(e.unlockAfterEventId)) return true;
            var save = PlatformGlue.Save;
            return save != null && (save.Data.progress.unlockedEvents.Contains(e.eventId) || e.OpenedByStars(save.Data.TotalStars));
        }

        /// <summary>Rewarded ad on the results screen: doubles the payout once.</summary>
        public async void DoubleReward()
        {
            if (doubling || LastRewardDoubled || LastReward <= 0 || !LastRewardFinished || RewardedOffers.Busy || PlatformGlue.InterstitialBusy) return;
            var ads = PlatformGlue.Platform?.Ads;
            if (ads == null || !ads.IsRewardedAvailable) { MenuScreens.Toast(Loc.Get("ads.unavailable")); return; }
            doubling = true;
            int reward = LastReward, generation = raceGeneration;   // snapshot: a later race must not be credited
            try
            {
                var r = await ads.ShowRewardedAsync();
                if (this == null) return;
                if (r.Ok && r.Value && generation == raceGeneration && !LastRewardDoubled)
                {
                    LastRewardDoubled = true;
                    PlatformGlue.Save.Local.coinsEarned += reward;
                    PlatformGlue.Save.MarkDirty();
                    PlatformGlue.Pacer.OnRewardedShown(Time.realtimeSinceStartup);
                    MenuScreens.Toast(Loc.Get("results.ad_received") + " · " + Loc.Format("results.reward", "n", reward));
                    StateChanged?.Invoke(State);
                }
                else if (!(r.Ok && r.Value)) MenuScreens.Toast(Loc.Get(r.Ok ? "ads.no_reward" : "ads.unavailable"));
            }
            finally { doubling = false; }
        }
    }
}
