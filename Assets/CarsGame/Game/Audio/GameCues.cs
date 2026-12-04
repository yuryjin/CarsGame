using RacingGame.Core.Combat;
using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Recorded cues for race, combat, results and mode events (Tools/audio/race-combat-sfx, built into
    /// Resources/Sfx by make_sfx.py). Each falls back to an existing synth sound, so a missing clip never
    /// silences the event.
    /// </summary>
    public static class GameCues
    {
        public static AudioClip PositionGained => SfxLibrary.Get("pos_gain") ?? SfxSynth.Beep;
        public static AudioClip PositionLost => SfxLibrary.Get("pos_loss") ?? SfxSynth.Beep;
        public static AudioClip DriftBoost => SfxLibrary.Get("drift_boost") ?? SfxSynth.Go;
        public static AudioClip Landing => SfxLibrary.Get("land_thud") ?? SfxSynth.HitVariant(0);
        public static AudioClip WrongWay => SfxLibrary.Get("wrong_way") ?? SfxSynth.Beep;
        public static AudioClip Eliminated => SfxLibrary.Get("eliminated") ?? SfxSynth.Wreck;

        public static AudioClip WallHit => SfxLibrary.Get("hit_wall") ?? SfxSynth.HitVariant(2);
        public static AudioClip Ricochet => SfxLibrary.Get("ricochet") ?? SfxSynth.HitVariant(1);
        public static AudioClip LockOn => SfxLibrary.Get("lock_on") ?? SfxSynth.Beep;
        public static AudioClip EmptyTrigger => SfxLibrary.Get("ammo_empty") ?? SfxSynth.Beep;
        public static AudioClip MineBeep => SfxLibrary.Get("mine_beep") ?? SfxSynth.Beep;
        public static AudioClip Rebuilt => SfxLibrary.Get("respawn") ?? SfxSynth.Go;

        public static AudioClip StatusHit(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Frozen: return SfxLibrary.Get("status_freeze") ?? SfxSynth.HitMetal;
                case StatusKind.Jammed: return SfxLibrary.Get("status_emp") ?? SfxSynth.HitMetal;
                case StatusKind.Punctured: return SfxLibrary.Get("status_puncture") ?? SfxSynth.HitMetal;
                case StatusKind.Slowed: return SfxLibrary.Get("status_slow") ?? SfxSynth.HitMetal;
                default: return null;   // the shield has its own up/break sounds
            }
        }

        public static AudioClip ResultStar => SfxLibrary.Get("result_star") ?? SfxSynth.LapDing;
        public static AudioClip CoinTick => SfxLibrary.Get("coin_tick") ?? SfxSynth.Beep;
        public static AudioClip RecordFanfare => SfxLibrary.Get("record_fanfare") ?? SfxSynth.Finish;

        public static AudioClip Siren => SfxLibrary.Get("siren_loop");
        public static AudioClip TrainClatter => SfxLibrary.Get("train_clatter");
        public static AudioClip BossRoar => SfxLibrary.Get("boss_roar") ?? SfxSynth.Wreck;
        public static AudioClip BossCharge => SfxLibrary.Get("boss_charge");
        public static AudioClip CrowdCheer => SfxLibrary.Get("crowd_cheer");
    }
}
