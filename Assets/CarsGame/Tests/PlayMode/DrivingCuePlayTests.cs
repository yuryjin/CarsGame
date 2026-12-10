using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RacingGame.Tests
{
    public sealed class DrivingCuePlayTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator MovingRivalPassesAndBarrierScrapeStopsOnSeparation()
        {
            GameFlow flow = null;
            GameObject barrier = null;
            RaceEventDefinition ev = null;
            float effectsVolume = -1f;
            float clock = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = SimulationDriver.FixedStep;
                yield return SceneManager.LoadSceneAsync("SampleScene");
                float until = Time.realtimeSinceStartup + 60f;
                while (!PlatformGlue.IsReady && Time.realtimeSinceStartup < until) yield return null;
                yield return null; yield return null;
                flow = Object.FindAnyObjectByType<GameFlow>();
                var race = Object.FindAnyObjectByType<RaceManager>();
                effectsVolume = SfxPlayer.Instance.volume;
                SfxPlayer.Instance.volume = 1f;
                ev = Object.Instantiate(System.Array.Find(flow.events, e => e != null && e.eventId == "e1"));
                ev.aiCountOverride = 1;
                flow.StartRace(ev, flow.tiers[0]);
                while (race.State == RaceState.Countdown) yield return null;
                var player = race.Player.Car;
                var rival = race.Participants[0].isPlayer ? race.Participants[1].Car : race.Participants[0].Car;
                // Put the two race cars above the track so a bend, ramp or weapon cannot spoil the pass.
                Vector3 origin = Vector3.up * 1000f;
                player.inputEnabled = rival.inputEnabled = false;
                player.Body.constraints = RigidbodyConstraints.FreezeAll;
                rival.Body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
                player.Teleport(origin, Quaternion.identity);
                rival.Teleport(origin + new Vector3(3.5f, 0f, -19f), Quaternion.identity);
                var motor = player.transform.Find("Audio_PassingMotor").GetComponent<AudioSource>();
                var scrape = player.transform.Find("Audio_Scrape").GetComponent<AudioSource>();
                using (var capture = new AgentAudioCapture("driving-cues"))
                {
                    if (capture.Active) { capture.Solo(motor, scrape); Time.captureDeltaTime = 0f; }
                    capture.Mark("approach-right");
                    float approachPitch = 0f, departingPitch = 0f, farGain = 0f, nearGain = 0f;
                    until = Time.time + 4f;
                    while (Time.time < until && rival.transform.position.z < 28f)
                    {
                        rival.Body.linearVelocity = Vector3.forward * 16f;
                        yield return null;
                        if (!motor.isPlaying) continue;
                        Assert.AreEqual(1f, motor.spatialBlend);
                        Assert.AreSame(SfxSynth.EngineFor(rival.GetComponent<CarBody>().Class), motor.clip);
                        Assert.Greater(motor.transform.position.x, player.transform.position.x);
                        float z = motor.transform.position.z;
                        if (z < -9f) { approachPitch = motor.pitch; farGain = motor.volume; }
                        if (Mathf.Abs(z) < 3f) nearGain = Mathf.Max(nearGain, motor.volume);
                        if (z > 9f) departingPitch = motor.pitch;
                    }
                    Assert.Greater(departingPitch, 0f);
                    Assert.Greater(approachPitch, departingPitch + .15f);
                    Assert.Greater(nearGain, farGain + .05f);
                    Assert.IsFalse(motor.isPlaying);

                    barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    barrier.transform.position = origin + Vector3.right * 2.2f;
                    barrier.transform.localScale = new Vector3(.5f, 8f, 100f);
                    player.Body.constraints = rival.Body.constraints;
                    capture.Mark("barrier-contact");
                    until = Time.time + 1.4f;
                    float highestGain = 0f;
                    while (Time.time < until)
                    {
                        player.Body.linearVelocity = new Vector3(4f, 0f, 12f);
                        yield return null;
                        if (scrape.isPlaying) highestGain = Mathf.Max(highestGain, scrape.volume);
                    }
                    Assert.Greater(highestGain, .1f);
                    Assert.AreSame(SfxSynth.BarrierScrape, scrape.clip);
                    SfxPlayer.Instance.volume = 0f;
                    yield return null;
                    Assert.AreEqual(0f, scrape.volume, "A sustained contact must respect the effects slider immediately");
                    SfxPlayer.Instance.volume = 1f;
                    capture.Mark("separation");
                    player.Teleport(origin - Vector3.right * 5f, Quaternion.identity);
                    yield return new WaitForFixedUpdate();
                    yield return null; yield return null;
                    Assert.IsFalse(scrape.isPlaying);
                }
            }
            finally
            {
                if (flow != null) flow.EnterMenu();
                if (barrier != null) Object.Destroy(barrier);
                if (ev != null) Object.Destroy(ev);
                if (effectsVolume >= 0f && SfxPlayer.Current != null) SfxPlayer.Current.volume = effectsVolume;
                Time.captureDeltaTime = clock;
            }
        }
    }
}
