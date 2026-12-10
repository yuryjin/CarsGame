using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using RacingGame.Core.Economy;

namespace RacingGame.Tests
{
    /// <summary>Menu sounds and the orbiting garage preview.</summary>
    public sealed class MenuFeelPlayTests
    {
        private static IEnumerator Boot()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            float until = Time.realtimeSinceStartup + 60f;
            while (!PlatformGlue.IsReady && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(PlatformGlue.IsReady);
            yield return null;
            yield return null;
        }

        private static bool UiVoiceHolds(AudioClip clip)
        {
            foreach (var source in SfxPlayer.Instance.GetComponentsInChildren<AudioSource>())
                if (source.name.StartsWith("UiVoice_") && source.clip == clip) return true;
            return false;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ScreensButtonsAndBodiesHaveTheirOwnCues()
        {
            yield return Boot();
            var menu = Object.FindAnyObjectByType<MenuScreens>();
            string saved = JsonUtility.ToJson(PlatformGlue.Save.Data);
            menu.Show("main");
            yield return null;

            menu.Show("settings");
            Assert.IsTrue(UiVoiceHolds(SfxSynth.UiForward), "Opening a screen sweeps up");
            yield return null;
            menu.Show("main");
            Assert.IsTrue(UiVoiceHolds(SfxSynth.UiBack), "Returning to the main menu sweeps down");
            yield return null;

            menu.PreviewBody("mammoth");
            yield return null;
            var rev = MenuEngineRev.Instance;
            Assert.IsTrue(rev.Active, "A car put on the turntable blips its engine");
            Assert.AreEqual(SfxSynth.EngineFor(BodyClass.Tank), rev.Clip);
            rev.Stop();
            menu.Show("garage");
            yield return null;
            Assert.IsFalse(rev.Active, "Rebuilding the garage around the same car stays quiet");
            menu.PreviewBody(CarBodies.OfClass(BodyClass.Buggy)[0].Id);
            yield return null;
            Assert.IsTrue(rev.Active);
            Assert.AreEqual(SfxSynth.EngineFor(BodyClass.Buggy), rev.Clip);

            // An action without its own cue clicks; a button that cannot act knocks.
            yield return null;
            GameObject.Find("RotateLeft").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(UiVoiceHolds(SfxSynth.UiClick));
            var locked = System.Array.Find(Object.FindObjectsByType<Button>(FindObjectsSortMode.None), b => !b.interactable && b.GetComponent<UiButtonFx>() != null);
            Assert.NotNull(locked, "The garage shows at least one button that cannot act");
            locked.GetComponent<UiButtonFx>().OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            Assert.IsTrue(UiVoiceHolds(SfxSynth.UiDead));

            menu.Show("main");
            yield return null;
            Assert.AreEqual(saved, JsonUtility.ToJson(PlatformGlue.Save.Data), "Sounds and previews must not change the save");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator PreviewOrbitsZoomsAndKeepsTheViewAcrossRebuilds()
        {
            yield return Boot();
            var menu = Object.FindAnyObjectByType<MenuScreens>();
            menu.Show("main");
            yield return null;
            menu.PreviewBody("rhino");
            yield return null;
            var preview = Object.FindAnyObjectByType<GaragePreview>();
            var camera = GameObject.Find("GarageCamera").transform;
            Assert.AreEqual(GaragePreview.DefaultPitch, preview.Pitch, 0.01f);
            Assert.AreEqual(GaragePreview.DefaultDistance, preview.Distance, 0.01f);
            float startHeight = camera.localPosition.y;

            // Dragging down lifts the camera over the roof; the sideways part turns the car.
            var data = new PointerEventData(EventSystem.current) { pointerId = 7, position = new Vector2(400f, 300f) };
            preview.OnPointerDown(data);
            preview.OnBeginDrag(data);
            var yawBefore = preview.Model.transform.localRotation;
            data.delta = new Vector2(-60f, -50f); data.position += data.delta;
            preview.OnDrag(data);
            Assert.Greater(preview.Pitch, GaragePreview.DefaultPitch + 5f);
            Assert.Greater(camera.localPosition.y, startHeight);
            Assert.Greater(Quaternion.Angle(yawBefore, preview.Model.transform.localRotation), 5f);
            data.delta = new Vector2(0f, -5000f);
            preview.OnDrag(data);
            Assert.AreEqual(GaragePreview.MaxPitch, preview.Pitch, 0.01f, "Tilt stops above the roof");
            data.delta = Vector2.zero;
            preview.OnPointerUp(data);
            preview.OnEndDrag(data);

            // Wheel zoom, both ways, clamped.
            float near = preview.Distance;
            preview.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, 1f) });
            Assert.Less(preview.Distance, near);
            for (int i = 0; i < 40; i++) preview.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -1f) });
            Assert.AreEqual(GaragePreview.MaxDistance, preview.Distance, 0.01f);

            // Two fingers spreading apart zoom in.
            var a = new PointerEventData(EventSystem.current) { pointerId = 1, position = new Vector2(300f, 300f) };
            var b = new PointerEventData(EventSystem.current) { pointerId = 2, position = new Vector2(500f, 300f) };
            preview.OnPointerDown(a); preview.OnPointerDown(b);
            float pitchBeforePinch = preview.Pitch;
            b.delta = new Vector2(100f, 0f); b.position += b.delta;
            preview.OnDrag(b);
            Assert.Less(preview.Distance, GaragePreview.MaxDistance - 1f);
            Assert.AreEqual(pitchBeforePinch, preview.Pitch, 0.01f, "A pinch does not tilt");
            preview.OnPointerUp(a); preview.OnPointerUp(b);

            // Buying or equipping rebuilds the garage: the view stays where the player left it.
            float pitch = preview.Pitch, distance = preview.Distance;
            menu.Show("garage");
            yield return null;
            preview = Object.FindAnyObjectByType<GaragePreview>();
            Assert.AreEqual(pitch, preview.Pitch, 0.01f);
            Assert.AreEqual(distance, preview.Distance, 0.01f);

            preview.ResetView();
            float until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until && Mathf.Abs(preview.Pitch - GaragePreview.DefaultPitch) > 0.01f) yield return null;
            Assert.AreEqual(GaragePreview.DefaultPitch, preview.Pitch, 0.01f);
            Assert.AreEqual(GaragePreview.DefaultDistance, preview.Distance, 0.01f);

            preview.Tilt(20f);
            menu.Show("main");
            yield return null;
            menu.Show("garage");
            yield return null;
            preview = Object.FindAnyObjectByType<GaragePreview>();
            Assert.AreEqual(GaragePreview.DefaultPitch, preview.Pitch, 0.01f, "A new garage visit starts at the showroom angle");
            menu.Show("main");
            yield return null;
        }
    }
}
