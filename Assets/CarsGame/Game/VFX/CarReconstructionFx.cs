using RacingGame.Core.Economy;
using RacingGame.World;
using RacingGame.World.Gen;
using UnityEngine;
using UnityEngine.Rendering;

namespace RacingGame
{
    /// <summary>A repair drone deposits particles along the scan that reveals the returning car.</summary>
    public sealed class CarReconstructionFx : MonoBehaviour
    {
        private const float Duration = 1.35f;
        private const int ParticleCount = 48;
        private static readonly Color32 Cyan = new Color32(66, 234, 255, 255);
        private readonly ReconstructionHull hull = new ReconstructionHull();
        private readonly LineRenderer[] beams = new LineRenderer[2];
        private readonly Transform[] rotors = new Transform[4];
        private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[ParticleCount];
        private readonly Vector3[] scatter = new Vector3[ParticleCount];
        private Mesh droneMesh, bladeMesh;
        private Transform drone;
        private ParticleSystem nanites;
        private BodyShape shape;
        private float startTime;
        private bool running;

        internal static float ScanProgress(float progress) => Mathf.InverseLerp(.12f, .84f, progress);

        internal void Play()
        {
            gameObject.SetActive(true);
            shape = CarBodies.Get(transform.parent.GetComponent<CarBody>()?.BodyId).Shape;
            if (drone == null) Build();
            startTime = Time.time;
            running = true;
            hull.Begin(transform.parent, transform);
            nanites.Play(false);
            ShowFrame(0f);
        }

        private void LateUpdate()
        {
            float progress = (Time.time - startTime) / Duration;
            if (!running || progress >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }
            ShowFrame(progress);
        }

        private void OnDisable()
        {
            running = false;
            hull.Clear();
        }

        private void OnDestroy()
        {
            if (droneMesh != null) WeaponArt.Destroy(droneMesh);
            if (bladeMesh != null) WeaponArt.Destroy(bladeMesh);
        }

        private void ShowFrame(float progress)
        {
            float scan = ScanProgress(progress);
            float arrival = Mathf.SmoothStep(0f, 1f, progress / .15f);
            float departure = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.84f, 1f, progress));
            float power = arrival * (1f - departure);
            float z = (scan - .5f) * shape.Length;
            float surface = shape.Clearance + shape.Height * (.66f + .38f * Mathf.Sin(scan * Mathf.PI));
            drone.localPosition = new Vector3(
                Mathf.Lerp(-3.2f, -.8f, arrival) + 2.8f * departure,
                1.86f + .45f * shape.Height + (1f - power) * .8f + .065f * Mathf.Sin(progress * 16f),
                .97f + .28f * z + 1.4f * departure);
            drone.localRotation = Quaternion.Euler(7f + 6f * Mathf.Cos(progress * 8f),
                162f + 16f * scan, 19f * (1f - arrival) - 25f * departure);
            drone.localScale = Vector3.one * (.72f * power);
            for (int i = 0; i < rotors.Length; i++)
                rotors[i].localRotation = Quaternion.Euler(0f, progress * ((i == 0 || i == 3) ? 1650f : -1650f), 0f);

            for (int i = 0; i < beams.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var socket = new Vector3(-side * .33f, -.24f, .34f);
                beams[i].SetPosition(0, drone.localPosition + drone.localRotation * Vector3.Scale(socket, drone.localScale));
                beams[i].SetPosition(1, new Vector3(side * shape.Width * .35f, surface, z));
                beams[i].widthMultiplier = power * Mathf.InverseLerp(.04f, .16f, progress);
            }

            for (int i = 0; i < particles.Length; i++)
            {
                float flight = Mathf.Repeat(scan * 2.6f + i * .618034f, 1f);
                float arc = Mathf.Sin(flight * Mathf.PI);
                Vector3 spread = scatter[i];
                var target = new Vector3(shape.Width * .46f * spread.x, surface - .13f * Mathf.Abs(spread.x), z);
                particles[i].position = target + spread * ((1f - flight) * 1.55f)
                    + new Vector3(-spread.z, .3f, spread.x) * (.28f * arc);
                particles[i].startSize = (.09f + .06f * spread.y) * power * arc;
            }
            nanites.SetParticles(particles, particles.Length);
            hull.Draw(scan, shape.Length * .5f);
        }

        private void Build()
        {
            var flash = Resources.Load<Material>("FX_Flash");
            var metal = PropModelLibrary.Instance != null ? PropModelLibrary.Instance.material : flash;
            var body = new MeshChunkWriter("RepairDrone");
            MissionArt.Drone(body, body);
            var identity = Matrix4x4.identity;
            LowPoly.Box(body, identity, new Vector3(0f, .24f, 0f), new Vector3(.66f, .15f, .72f), MissionArt.Bone);
            LowPoly.Box(body, identity, new Vector3(0f, .26f, -.03f), new Vector3(.19f, .14f, .73f), MissionArt.Hazard);
            LowPoly.Box(body, identity, new Vector3(0f, .03f, .53f), new Vector3(.59f, .13f, .07f), Cyan);
            for (int i = 0; i < beams.Length; i++)
            {
                float x = i == 0 ? .33f : -.33f;
                LowPoly.Box(body, identity, new Vector3(x, -.17f, .34f), new Vector3(.18f, .18f, .32f), MissionArt.Iron);
                LowPoly.Box(body, identity, new Vector3(x, -.25f, .34f), new Vector3(.14f, .05f, .21f), Cyan);
            }
            droneMesh = body.Finish()[0];
            drone = PropModelLibrary.Spawn(transform, "RepairDrone", droneMesh, metal);

            var blade = new MeshChunkWriter("RepairRotor");
            LowPoly.Box(blade, identity, Vector3.zero, new Vector3(1.13f, .036f, .11f), MissionArt.Bone);
            LowPoly.Box(blade, identity, Vector3.zero, new Vector3(.11f, .036f, 1.13f), MissionArt.Bone);
            bladeMesh = blade.Finish()[0];
            for (int i = 0; i < rotors.Length; i++)
            {
                rotors[i] = PropModelLibrary.Spawn(drone, "Rotor", bladeMesh, metal);
                rotors[i].localPosition = new Vector3((i & 1) == 0 ? -.8f : .8f, .09f, i < 2 ? -.75f : .75f);
            }

            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", Cyan);
            for (int i = 0; i < beams.Length; i++)
            {
                var beam = MissionArt.Pivot(transform, "RepairBeam_" + i, Vector3.zero).gameObject.AddComponent<LineRenderer>();
                beam.gameObject.layer = gameObject.layer;
                beam.useWorldSpace = false;
                beam.positionCount = 2;
                beam.widthCurve = AnimationCurve.Linear(0f, .064f, 1f, .026f);
                beam.sharedMaterial = flash;
                beam.SetPropertyBlock(tint);
                beam.shadowCastingMode = ShadowCastingMode.Off;
                beam.receiveShadows = false;
                beams[i] = beam;
            }

            var cloud = MissionArt.Pivot(transform, "Nanites", Vector3.zero).gameObject;
            cloud.layer = gameObject.layer;
            nanites = cloud.AddComponent<ParticleSystem>();
            nanites.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = nanites.main;
            main.playOnAwake = false;
            main.maxParticles = ParticleCount;
            main.simulationSpeed = 0f; // The scan drives every particle, including while paused.
            var emission = nanites.emission;
            emission.enabled = false;
            var renderer = cloud.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WorldAssets.Instance != null && WorldAssets.Instance.dustMaterial != null
                ? WorldAssets.Instance.dustMaterial : flash;
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            for (int i = 0; i < particles.Length; i++)
            {
                float angle = i * 2.399963f; // Golden angle distributes the cloud around the scan line.
                scatter[i] = new Vector3(Mathf.Cos(angle), .18f + (i % 7) * .18f, Mathf.Sin(angle));
                particles[i].startColor = i % 4 == 0 ? new Color32(220, 255, 241, 255) : Cyan;
                particles[i].startLifetime = particles[i].remainingLifetime = 1f;
            }
        }
    }
}
