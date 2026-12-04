using System.Collections;
using System.Linq;
using NUnit.Framework;
using RacingGame.Core.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RacingGame.Tests
{
    public sealed class RaceCuesPlayTests
    {
        private static IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            float until = Time.realtimeSinceStartup + 60f;
            while (!PlatformGlue.IsReady && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(PlatformGlue.IsReady);
            yield return null; yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator PlayerHearsStatusHitsALandingAndTheRebuild()
        {
            yield return LoadScene();
            var flow = Object.FindAnyObjectByType<GameFlow>();
            var race = Object.FindAnyObjectByType<RaceManager>();
            try
            {
                flow.StartRace(flow.events.First(e => e.eventId == "e1"), flow.tiers[0]);
                float until = Time.realtimeSinceStartup + 30f;
                while (race.State == RaceState.Countdown && Time.realtimeSinceStartup < until) yield return null;
                Assert.AreEqual(RaceState.Racing, race.State);
                var player = race.Player;
                Assert.IsNotNull(player.GetComponent<PlayerRaceCues>());
                var voices = SfxPlayer.Instance.GetComponentsInChildren<AudioSource>();
                int Count(AudioClip clip) => voices.Count(v => v.clip == clip);

                var freeze = GameCues.StatusHit(StatusKind.Frozen);
                Assert.AreEqual("status_freeze", freeze.name, "The recorded clip is in Resources/Sfx");
                player.Car.Status.ApplyStatus(StatusKind.Frozen, 1f);
                Assert.AreEqual(1, Count(freeze));
                player.Car.Status.ApplyStatus(StatusKind.Frozen, 1f);
                Assert.AreEqual(1, Count(freeze), "Refreshing an active status stays quiet");
                Assert.IsNull(GameCues.StatusHit(StatusKind.Shield), "The shield keeps its own up/break sounds");
                player.Car.Status.ClearAllStatuses();   // a frozen car would hang in the air

                // Drop the car from 9 m: about 1.3 s in the air.
                var car = player.Car;
                car.Teleport(car.transform.position + Vector3.up * 9f, car.transform.rotation);
                until = Time.realtimeSinceStartup + 6f;
                while (car.IsGrounded && Time.realtimeSinceStartup < until) yield return null;
                while (!car.IsGrounded && Time.realtimeSinceStartup < until) yield return null;
                yield return null;
                Assert.GreaterOrEqual(Count(GameCues.Landing), 1, "Touching down after a jump thuds");

                var health = player.Health;
                Assume.That(health.respawnOnDeath, "e1 rebuilds a wrecked car");
                health.ApplyHit(new HitInfo { Damage = health.maxHealth * 10f, Point = car.transform.position, Normal = Vector3.up, HitType = HitType.Projectile });
                Assert.IsTrue(health.IsDead);
                until = Time.realtimeSinceStartup + 8f;
                while (health.IsDead && Time.realtimeSinceStartup < until) yield return null;
                Assert.IsFalse(health.IsDead);
                Assert.AreEqual(1, Count(GameCues.Rebuilt));
            }
            finally { flow.EnterMenu(); }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CreditsPageNamesTheCcByAuthorsWithoutClipping()
        {
            yield return LoadScene();
            var menus = Object.FindAnyObjectByType<MenuScreens>();
            menus.Show("settings"); yield return null;
            Assert.IsTrue(menus.GetComponentsInChildren<UnityEngine.UI.Button>(true).Any(b => b.name == "OpenCredits"));
            menus.Show("credits"); yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            var texts = menus.GetComponentsInChildren<TextMeshProUGUI>(true)
                .Where(t => t.name == "Text" && t.transform.parent.name.StartsWith("SoundCredit")).ToArray();
            Assert.AreEqual(MenuScreens.SoundCredits.Length, texts.Length);
            string all = string.Join("\n", texts.Select(t => t.text));
            StringAssert.Contains("Nayckron", all);
            StringAssert.Contains("Tom Haigh", all);
            StringAssert.Contains("CC BY 3.0", all);
            foreach (var t in texts)
                Assert.LessOrEqual(t.preferredHeight, ((RectTransform)t.transform).rect.height + 1f, t.transform.parent.name + " fits its card");
        }
    }
}
