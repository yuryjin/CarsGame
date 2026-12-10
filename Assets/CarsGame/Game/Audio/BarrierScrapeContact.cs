using UnityEngine;

namespace RacingGame
{
    [RequireComponent(typeof(CarController))]
    [DisallowMultipleComponent]
    public sealed class BarrierScrapeContact : MonoBehaviour
    {
        private CarController car;
        public float Speed { get; private set; }

        private void Awake() => car = GetComponent<CarController>();

        // All active contact pairs are delivered after FixedUpdate, including adjoining wall segments.
        private void FixedUpdate() => Speed = 0f;

        private void OnCollisionStay(Collision collision)
        {
            if (!car.isActiveAndEnabled || collision.rigidbody != null || collision.relativeVelocity.sqrMagnitude < 9f) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var normal = collision.GetContact(i).normal;
                if (Mathf.Abs(Vector3.Dot(normal, car.GravityUp)) > .6f) continue;
                float tangential = Vector3.ProjectOnPlane(collision.relativeVelocity, normal).magnitude;
                if (tangential >= 3f) Speed = Mathf.Max(Speed, tangential);
            }
        }
    }
}
