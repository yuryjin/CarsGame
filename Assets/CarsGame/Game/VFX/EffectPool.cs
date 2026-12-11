using System.Collections.Generic;
using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Pre-built cheap flashes (expanding unlit sphere, additive muzzle star, optional point light
    /// on desktop) for shots, impacts and wrecks. Nothing is allocated per effect: shared materials,
    /// one MaterialPropertyBlock per flash, objects are toggled, never created or destroyed.
    /// </summary>
    public sealed class EffectPool : MonoBehaviour
    {
        private static EffectPool instance;
        public static EffectPool Current => instance;
        public static EffectPool Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<EffectPool>();
                    if (instance == null) instance = new GameObject("EffectPool").AddComponent<EffectPool>();
                }
                return instance;
            }
        }

        [Tooltip("Flashes available at once; the oldest is recycled when exhausted.")]
        public int poolSize = 16;
        [Tooltip("Star flashes available at once; the oldest is recycled when exhausted.")]
        public int starPoolSize = 6;
        [Tooltip("Point lights are skipped on mobile: too costly for the forward mobile renderer.")]
        public bool useLights = true;
        [Tooltip("Assigned in the scene to avoid Shader.Find in builds. Falls back to URP/Unlit at runtime.")]
        public Material flashMaterial;
        [Tooltip("Additive material for muzzle stars and tracer trails. Ships in Resources (FX_FlashAdditive).")]
        public Material additiveFlashMaterial;

        private sealed class Flash
        {
            public Transform Transform;
            public Renderer Renderer;
            public Light Light;
            public MaterialPropertyBlock Block;
            public float Time, Duration, MaxRadius, StartIntensity;
            public Color Color;
            public bool Active;
        }

        private sealed class Star
        {
            public Transform Transform;
            public Renderer Renderer;
            public MaterialPropertyBlock Block;
            public float Time, Duration, MaxScale, Spin;
            public Color Color;
            public bool Active;
        }

        private readonly List<Flash> flashes = new List<Flash>();
        private readonly List<Star> stars = new List<Star>();
        private int nextIndex, nextStarIndex;
        private static Mesh starMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            // WebGL on a phone reports isMobilePlatform; the device type covers browsers that do not.
            if (Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld) useLights = false;
            if (flashMaterial == null) flashMaterial = BuildFallbackMaterial();
            if (flashMaterial != null) for (int i = 0; i < poolSize; i++) flashes.Add(Build(i));   // no material: no flashes, never a magenta sphere
            if (additiveFlashMaterial == null) additiveFlashMaterial = BuildAdditiveMaterial();
            if (additiveFlashMaterial != null) for (int i = 0; i < starPoolSize; i++) stars.Add(BuildStar(i));
        }

        private void OnDestroy() { if (instance == this) instance = null; }

        private Flash Build(int i)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Flash_" + i;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = flashMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Light light = null;
            if (useLights)
            {
                light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
            }
            go.SetActive(false);
            return new Flash { Transform = go.transform, Renderer = r, Light = light, Block = new MaterialPropertyBlock() };
        }

        /// <summary>Play a flash. duration in seconds, radius in metres.</summary>
        public void PlayFlash(Vector3 position, Color color, float duration, float maxRadius, float lightRange = 6f, float lightIntensity = 4f, bool combat = true)
        {
            if (flashes.Count == 0) return;
            var f = flashes[nextIndex];
            nextIndex = (nextIndex + 1) % flashes.Count;

            float intensity = combat && PlatformGlue.Save?.Data.settings.reducedCombatFlashes == true ? 0.38f : 1f;
            f.Time = 0f; f.Duration = Mathf.Max(0.05f, duration); f.MaxRadius = maxRadius;
            f.Color = color * intensity; f.StartIntensity = lightIntensity * intensity;
            f.Transform.position = position;
            f.Transform.localScale = Vector3.one * 0.3f;
            if (f.Light != null) { f.Light.color = color; f.Light.range = lightRange; f.Light.intensity = f.StartIntensity; }
            f.Active = true;
            f.Transform.gameObject.SetActive(true);
            ApplyColor(f, 1f);
        }

        public void PlayShellImpact(Vector3 position)
        {
            PlayFlash(position, new Color(1f, 0.55f, 0.1f), 0.25f, 0.9f, 4f, 3f);
            Emit(Chips, position, 5, new Color(1f, 0.85f, 0.35f), 0.1f, 0.4f);
        }

        public void PlayMuzzle(Vector3 position) => PlayMuzzle(position, Vector3.forward, new Color(1f, 0.75f, 0.3f));

        /// <summary>Directional muzzle blast: core flash, spinning star, forward sparks and a wisp of smoke.</summary>
        public void PlayMuzzle(Vector3 position, Vector3 direction, Color color, float scale = 1f)
        {
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
            direction.Normalize();
            float intensity = PlatformGlue.Save?.Data.settings.reducedCombatFlashes == true ? 0.38f : 1f;
            PlayFlash(position, color, 0.1f, 0.5f * scale, 5f * scale, 4f);
            PlayStar(position + direction * (0.12f * scale), direction, Color.Lerp(color, Color.white, 0.55f) * intensity, 0.11f, 0.85f * scale);
            Emit(Chips, position + direction * 0.1f, 4, new Color(1f, 0.85f, 0.4f) * intensity, 0.06f, 0.22f, direction * 10f, 2.5f);
            Emit(Smoke, position + direction * (0.35f * scale) + Vector3.up * 0.08f, 1, new Color(0.6f, 0.58f, 0.55f, 0.35f), 0.3f * scale, 0.45f);
        }

        private void PlayStar(Vector3 position, Vector3 direction, Color color, float duration, float maxScale)
        {
            if (stars.Count == 0) return;
            var s = stars[nextStarIndex];
            nextStarIndex = (nextStarIndex + 1) % stars.Count;
            s.Time = 0f; s.Duration = Mathf.Max(0.05f, duration); s.MaxScale = maxScale; s.Color = color;
            s.Spin = Random.Range(-540f, 540f);
            s.Transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            s.Transform.localScale = Vector3.one * 0.01f;
            s.Active = true;
            s.Transform.gameObject.SetActive(true);
            ApplyStarColor(s, 1f);
        }

        private Star BuildStar(int i)
        {
            var go = new GameObject("MuzzleStar_" + i, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = StarMesh();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = additiveFlashMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return new Star { Transform = go.transform, Renderer = r, Block = new MaterialPropertyBlock() };
        }

        // Flat four-point star in the XY plane, facing +Z: LookRotation along the barrel puts it across the muzzle.
        private static Mesh StarMesh()
        {
            if (starMesh != null) return starMesh;
            const float inner = 0.22f;
            var vertices = new Vector3[9];
            vertices[8] = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                float tip = i * Mathf.PI * 0.5f;
                vertices[i * 2] = new Vector3(Mathf.Cos(tip), Mathf.Sin(tip), 0f);
                float notch = tip + Mathf.PI * 0.25f;
                vertices[i * 2 + 1] = new Vector3(Mathf.Cos(notch), Mathf.Sin(notch), 0f) * inner;
            }
            var triangles = new int[24];
            for (int i = 0; i < 8; i++)
            {
                triangles[i * 3] = 8;
                triangles[i * 3 + 1] = i;
                triangles[i * 3 + 2] = (i + 1) % 8;
            }
            starMesh = new Mesh { name = "MuzzleStar", vertices = vertices, triangles = triangles };
            starMesh.RecalculateBounds();
            return starMesh;
        }

        private void ApplyStarColor(Star s, float alpha)
        {
            var c = s.Color; c.a = alpha;
            s.Block.SetColor(BaseColorId, c);
            s.Block.SetColor(ColorId, c);
            s.Renderer.SetPropertyBlock(s.Block);
        }

        public void PlayWreck(Vector3 position)
        {
            PlayFlash(position, new Color(1f, 0.55f, 0.1f), 0.6f, 3.5f, 15f, 8f);
            Emit(Chips, position, 10, new Color(0.18f, 0.16f, 0.15f), 0.28f, 1.3f);
            Emit(Chips, position, 6, new Color(1f, 0.6f, 0.15f), 0.18f, 0.7f);
            Emit(Smoke, position + Vector3.up * 0.4f, 7, new Color(0.25f, 0.24f, 0.23f, 0.7f), 1.4f, 2f);
        }

        /// <summary>Scrape against a barrier: a few short-lived sparks.</summary>
        public void PlaySparks(Vector3 position) => Emit(Chips, position, 3, new Color(1f, 0.8f, 0.3f), 0.08f, 0.3f);

        // ---------- particle bursts (two shared systems, fixed capacity, no allocation per burst) ----------
        [Tooltip("Upper bound on live chips/sparks and smoke puffs; bursts beyond it are dropped by the particle system.")]
        public int maxChips = 96, maxSmoke = 48;
        private ParticleSystem chips, smoke;
        private ParticleSystem.EmitParams emitParams;

        private ParticleSystem Chips => chips != null ? chips : (chips = BuildBurst("Chips", maxChips, 5f, 11f, 1f, false));
        private ParticleSystem Smoke => smoke != null ? smoke : (smoke = BuildBurst("Smoke", maxSmoke, 0.6f, 2f, -0.05f, true));

        private void Emit(ParticleSystem ps, Vector3 position, int count, Color color, float size, float lifetime,
            Vector3 velocity = default, float spread = 0f)
        {
            if (ps == null) return;
            emitParams.position = position;
            emitParams.applyShapeToPosition = true;
            emitParams.startColor = color;
            emitParams.startSize = size;
            emitParams.startLifetime = lifetime;
            // Zero velocity keeps the system's start speed; a set velocity overrides it (directional sparks).
            emitParams.velocity = spread > 0f ? velocity + Random.insideUnitSphere * spread : velocity;
            ps.Emit(emitParams, count);
        }

        private ParticleSystem BuildBurst(string name, int max, float minSpeed, float maxSpeed, float gravity, bool grow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(8, max);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.gravityModifier = gravity;
            main.playOnAwake = false;
            main.loop = true;    // keeps simulating; emission is off, so nothing spawns on its own
            var emission = ps.emission; emission.enabled = false;   // bursts come from Emit() only
            var shape = ps.shape; shape.shapeType = grow ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Sphere; shape.radius = grow ? 0.8f : 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(grow ? 0.8f : 1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sizeOverLife = ps.sizeOverLifetime; sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, grow ? AnimationCurve.Linear(0f, 0.6f, 1f, 2f) : AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
            if (!grow) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f); }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var assets = RacingGame.World.WorldAssets.Instance;
            r.sharedMaterial = assets != null && assets.dustMaterial != null ? assets.dustMaterial : flashMaterial;
            ps.Play();
            return ps;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < flashes.Count; i++)
            {
                var f = flashes[i];
                if (!f.Active) continue;
                f.Time += dt;
                float t = Mathf.Clamp01(f.Time / f.Duration);
                f.Transform.localScale = Vector3.one * Mathf.Lerp(0.3f, f.MaxRadius, Mathf.Sqrt(t));
                if (f.Light != null) f.Light.intensity = Mathf.Lerp(f.StartIntensity, 0f, t);
                ApplyColor(f, 1f - t);
                if (t >= 1f) { f.Active = false; f.Transform.gameObject.SetActive(false); }
            }
            for (int i = 0; i < stars.Count; i++)
            {
                var s = stars[i];
                if (!s.Active) continue;
                s.Time += dt;
                float t = Mathf.Clamp01(s.Time / s.Duration);
                float pop = t < 0.25f ? t / 0.25f : 1f - (t - 0.25f) / 0.75f;
                s.Transform.localScale = Vector3.one * Mathf.Max(0.01f, s.MaxScale * pop);
                s.Transform.Rotate(0f, 0f, s.Spin * dt);
                ApplyStarColor(s, 1f - t);
                if (t >= 1f) { s.Active = false; s.Transform.gameObject.SetActive(false); }
            }
        }

        private void ApplyColor(Flash f, float alpha)
        {
            var c = f.Color; c.a = alpha;
            f.Block.SetColor(BaseColorId, c);
            f.Block.SetColor(ColorId, c);
            f.Renderer.SetPropertyBlock(f.Block);
        }

        // The pool is created at runtime, so nothing in the scene references its material: it ships in
        // Resources (CarsGame/Flash shader). Shader.Find is only an Editor fallback — in a WebGL build an
        // unreferenced shader is stripped and new Material(null) would throw and kill every effect.
        private static Material BuildFallbackMaterial()
        {
            var shipped = Resources.Load<Material>("FX_Flash");
            if (shipped != null) return shipped;
            var shader = Shader.Find("CarsGame/Flash") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) { Debug.LogWarning("[EffectPool] no flash shader in the build; flashes disabled"); return null; }
            var m = new Material(shader) { name = "FX_Flash_Unlit" };
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return m;
        }

        // Same shipping rule as the flash material: the Resources asset keeps the shader in the build.
        private static Material BuildAdditiveMaterial()
        {
            var shipped = Resources.Load<Material>("FX_FlashAdditive");
            if (shipped != null) return shipped;
            var shader = Shader.Find("CarsGame/FlashAdditive");
            if (shader == null) return null;   // no stars, never a magenta burst
            return new Material(shader) { name = "FX_FlashAdditive_Runtime" };
        }
    }
}
