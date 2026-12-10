using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using RacingGame.Core.Economy;
using RacingGame.Core.Save;

namespace RacingGame
{
    /// <summary>
    /// One small offscreen camera; the displayed car contains meshes, paint and livery only. The player orbits it:
    /// a horizontal drag spins the turntable (a flick keeps it coasting), a vertical drag tilts the camera, the
    /// wheel or a two-finger pinch zooms and a double click or tap returns to the showroom angle. The view
    /// survives the screen rebuilds that every garage button causes and resets when the garage closes.
    /// </summary>
    public sealed class GaragePreview : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public const float DefaultYaw = 145f, DefaultPitch = 16f, DefaultDistance = 8f;
        public const float MinPitch = 3f, MaxPitch = 62f, MinDistance = 5f, MaxDistance = 11.5f;
        private static readonly Vector3 Target = Vector3.up * 0.8f;
        // Camera azimuth around the car; the turntable carries the yaw.
        private const float CameraAzimuth = 38.7f;

        private static float yaw = DefaultYaw, pitch = DefaultPitch, distance = DefaultDistance;
        private static string revvedBody;

        private GameObject stage, model;
        private Transform cameraTransform;
        private RenderTexture texture;
        private readonly Dictionary<int, Vector2> pointers = new Dictionary<int, Vector2>();
        private float spin, resumeAt, resetting = -1f;
        private bool pinched;
        private float resetFromYaw, resetFromPitch, resetFromDistance;
        public GameObject Model => model;
        public float Pitch => pitch;
        public float Distance => distance;

        /// <summary>The garage closed: the next visit starts at the showroom angle and blips the engine again.</summary>
        public static void ForgetView()
        {
            yaw = DefaultYaw; pitch = DefaultPitch; distance = DefaultDistance;
            revvedBody = null;
        }

        public void Initialize(GameObject prefab, BodyDef body, ProgressData progress)
        {
            if (prefab == null) return;
            stage = new GameObject("GarageStage");
            stage.transform.position = new Vector3(0f, -1500f, 0f);
            // The template never becomes active: no car registers with the simulation or starts its engine.
            var templateRoot = new GameObject("GarageTemplate");
            templateRoot.SetActive(false);
            var template = Instantiate(prefab, templateRoot.transform, false);
            template.GetComponent<CarCannon>()?.EnsureTurretVisuals();
            CarBody.Apply(template, body);
            PlayerProgression.ApplyWeapons(template.GetComponent<CarWeapons>(), progress.weapons, progress.equippedSecondary, progress.equippedPrimary);
            model = CopyVisuals(template.transform, stage.transform);
            model.name = "Preview_" + body.Id;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            model.AddComponent<CarPaint>();
            PlayerCosmetics.Apply(model, progress);
            Destroy(templateRoot);

            var cameraObject = new GameObject("GarageCamera", typeof(Camera));
            cameraTransform = cameraObject.transform;
            cameraTransform.SetParent(stage.transform, false);
            PlaceCamera();
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.055f, 0.085f);
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.1f; camera.farClipPlane = 30f;
            camera.cullingMask = 1 << 2;
            camera.allowHDR = false; camera.allowMSAA = false;
            texture = new RenderTexture(768, 512, 24) { name = "GaragePreview", antiAliasing = 1 };
            texture.Create(); camera.targetTexture = texture;
            var image = gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = true;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Turntable";
            floor.transform.SetParent(model.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.13f, 0f);
            floor.transform.localScale = new Vector3(5.4f, 0.1f, 5.4f);
            floor.GetComponent<Collider>().enabled = false;
            Destroy(floor.GetComponent<Collider>());
            floor.GetComponent<Renderer>().sharedMaterial = WeaponArt.Material(new Color(0.13f, 0.18f, 0.25f));
            foreach (var t in stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;

            // A new car on the turntable announces itself with its own motor; a rebuild around the same car stays quiet.
            if (body.Id != revvedBody)
            {
                revvedBody = body.Id;
                MenuEngineRev.Instance.Rev(body.Class);
            }
        }

        private void PlaceCamera()
        {
            if (cameraTransform == null) return;
            var direction = Quaternion.Euler(pitch, CameraAzimuth + 180f, 0f) * Vector3.forward;
            cameraTransform.localPosition = Target - direction * distance;
            cameraTransform.localRotation = Quaternion.LookRotation(direction);
        }

        private static GameObject CopyVisuals(Transform source, Transform parent)
        {
            var copy = new GameObject(source.name);
            copy.transform.SetParent(parent, false);
            copy.transform.localPosition = source.localPosition;
            copy.transform.localRotation = source.localRotation;
            copy.transform.localScale = source.localScale;
            var filter = source.GetComponent<MeshFilter>();
            var renderer = source.GetComponent<MeshRenderer>();
            if (filter != null && renderer != null && renderer.enabled)
            {
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var target = copy.AddComponent<MeshRenderer>();
                target.sharedMaterials = renderer.sharedMaterials;
                target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (Transform child in source) if (child.gameObject.activeSelf) CopyVisuals(child, copy.transform);
            return copy;
        }

        private void Update()
        {
            if (model == null) return;
            float dt = Time.unscaledDeltaTime;
            if (resetting >= 0f)
            {
                resetting = Mathf.Min(1f, resetting + dt / 0.35f);
                float k = Mathf.SmoothStep(0f, 1f, resetting);
                yaw = Mathf.LerpAngle(resetFromYaw, DefaultYaw, k);
                pitch = Mathf.Lerp(resetFromPitch, DefaultPitch, k);
                distance = Mathf.Lerp(resetFromDistance, DefaultDistance, k);
                if (resetting >= 1f) resetting = -1f;
            }
            else if (pointers.Count == 0)
            {
                // A flick coasts and slows down; the slow showroom spin returns a few seconds after the last touch.
                yaw += spin * dt;
                spin *= Mathf.Exp(-3.5f * dt);
                if (Mathf.Abs(spin) < 2f) spin = 0f;
                if (spin == 0f && Time.unscaledTime >= resumeAt) yaw += 12f * dt;
            }
            ApplyView();
        }

        private void ApplyView()
        {
            yaw = Mathf.Repeat(yaw, 360f);
            pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
            if (model != null) model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            PlaceCamera();
        }

        private void Hold() { resetting = -1f; resumeAt = Time.unscaledTime + 3f; }

        public void Rotate(float degrees) { Hold(); spin = 0f; yaw += degrees; ApplyView(); }
        public void Tilt(float degrees) { Hold(); pitch += degrees; ApplyView(); }
        public void Zoom(float factor) { Hold(); distance *= factor; ApplyView(); }

        public void ResetView()
        {
            spin = 0f; resumeAt = Time.unscaledTime + 3f;
            resetFromYaw = yaw; resetFromPitch = pitch; resetFromDistance = distance; resetting = 0f;
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (pointers.Count == 0) pinched = false;
            pointers[data.pointerId] = data.position; spin = 0f; Hold();
        }

        public void OnPointerUp(PointerEventData data) { pointers.Remove(data.pointerId); Hold(); }
        public void OnPointerClick(PointerEventData data) { if (data.clickCount == 2 && !data.dragging) ResetView(); }
        public void OnBeginDrag(PointerEventData data) { pointers[data.pointerId] = data.position; }
        public void OnEndDrag(PointerEventData data)
        {
            pointers.Remove(data.pointerId);
            // Keep turning at the speed of the last drag frames, so a flick sends the car round.
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1f / 120f);
            if (pointers.Count == 0 && !pinched) spin = Mathf.Clamp(-data.delta.x * DragDegrees / dt, -540f, 540f);
            Hold();
        }

        public void OnDrag(PointerEventData data)
        {
            if (!pointers.TryGetValue(data.pointerId, out var previous)) previous = data.position - data.delta;
            pointers[data.pointerId] = data.position;
            if (pointers.Count >= 2)
            {
                // Pinch: compare the spread of the two fingers before and after this one moved.
                pinched = true;
                Vector2 other = default;
                foreach (var pair in pointers) if (pair.Key != data.pointerId) { other = pair.Value; break; }
                float before = Vector2.Distance(previous, other), after = Vector2.Distance(data.position, other);
                if (before > 1f && after > 1f) Zoom(before / after);
                return;
            }
            Hold();
            yaw -= data.delta.x * DragDegrees;
            pitch -= data.delta.y * DragDegrees * 0.6f;
            ApplyView();
        }

        public void OnScroll(PointerEventData data)
        {
            if (Mathf.Abs(data.scrollDelta.y) > 0.01f) Zoom(Mathf.Pow(0.9f, Mathf.Sign(data.scrollDelta.y)));
        }

        // Screen pixels to degrees, scaled so a drag across the preview turns the car about the same on any display.
        private float DragDegrees => 0.45f * 720f / Mathf.Max(360f, Mathf.Min(Screen.width, Screen.height));

        private void OnDisable()
        {
            pointers.Clear();
            if (stage != null) stage.SetActive(false);
        }
        private void OnDestroy()
        {
            if (stage != null) Destroy(stage);
            if (texture != null) { texture.Release(); Destroy(texture); }
        }
    }
}
