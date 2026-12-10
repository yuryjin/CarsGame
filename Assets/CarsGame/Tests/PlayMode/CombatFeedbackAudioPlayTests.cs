using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RacingGame.Tests
{
    public sealed class CombatFeedbackAudioPlayTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator DriverHearsHeatTransitionsAndTheActualPickupReward()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            float until = Time.realtimeSinceStartup + 60f;
            while (!PlatformGlue.IsReady && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(PlatformGlue.IsReady);
            yield return null;
            var flow = Object.FindAnyObjectByType<GameFlow>();
            var race = Object.FindAnyObjectByType<RaceManager>();
            try
            {
                flow.StartRace(flow.events.First(e => e.eventId == "e1"), flow.tiers[0]);
                while (race.State == RaceState.Countdown && Time.realtimeSinceStartup < until) yield return null;
                Assert.AreEqual(RaceState.Racing, race.State);
                var player = race.Player;
                var rival = race.Participants.First(p => !p.isPlayer);
                var voices = SfxPlayer.Instance.GetComponentsInChildren<AudioSource>();
                int Count(AudioClip clip) => voices.Count(v => v.clip == clip);
                rival.Weapons.AddHeat(100f);
                rival.Weapons.CoolHeat(6f);
                Assert.AreEqual(0, Count(SfxSynth.HeatVent) + Count(SfxSynth.HeatReady));
                player.Weapons.AddHeat(100f);
                player.Weapons.AddHeat(5f);
                Assert.AreEqual(1, Count(SfxSynth.HeatVent));

                void Collect(PickupKind kind, bool taken = true)
                {
                    var box = new GameObject("TestPickup");
                    box.transform.position = player.transform.position;
                    try
                    {
                        var pickup = box.AddComponent<Pickup>();
                        pickup.kind = kind;
                        pickup.OnTriggerEnter(player.GetComponentInChildren<Collider>());
                        Assert.AreEqual(taken, pickup.Taken);
                    }
                    finally { Object.DestroyImmediate(box); }
                }

                Collect(PickupKind.Ammo);
                Assert.AreEqual(1, Count(SfxSynth.PickupFor(PickupKind.Ammo)));
                Assert.IsFalse(player.Weapons.IsOverheated);
                Assert.AreEqual(0, Count(SfxSynth.HeatReady), "Ammo reset has its own sound");
                player.Weapons.AddHeat(100f);
                player.Weapons.CoolHeat(6f);
                player.Weapons.CoolHeat(1f);
                Assert.AreEqual(1, Count(SfxSynth.HeatReady));
                Assert.AreEqual(0f, voices.Single(v => v.clip == SfxSynth.HeatReady).spatialBlend);

                player.Health.SetMaxHealth(100f, true);
                Collect(PickupKind.Health, taken: false);
                Assert.AreEqual(0, Count(SfxSynth.PickupFor(PickupKind.Health)));
                Collect(PickupKind.Item);
                Assert.AreEqual(1, Count(SfxSynth.ShieldUp));
                player.Health.SetMaxHealth(30f, true);
                player.Health.SetMaxHealth(100f, false);
                Collect(PickupKind.Item);
                Assert.AreEqual(1, Count(SfxSynth.RepairRatchet));
                Collect(PickupKind.Health);
                Assert.AreEqual(1, Count(SfxSynth.PickupFor(PickupKind.Health)));
                int hissCount = Count(SfxSynth.NitroHiss);
                Collect(PickupKind.Nitro);
                Assert.AreEqual(1, Count(SfxSynth.PickupFor(PickupKind.Nitro)));
                yield return new WaitForFixedUpdate();
                yield return null;
                Assert.IsTrue(player.Car.IsBoosting);
                Assert.AreEqual(hissCount, Count(SfxSynth.NitroHiss), "The recorded nitro pickup already contains a hiss");
            }
            finally { flow.EnterMenu(); }
        }
    }
}
