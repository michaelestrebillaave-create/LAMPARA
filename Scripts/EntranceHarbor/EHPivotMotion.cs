// Rotate / bob around a local pivot without moving the pivot itself.
// Needed because the map bakes geometry in map-local space with identity transforms,
// so a plain transform rotation would swing the object around the map origin instead.
using UnityEngine;

namespace LamparaEH
{
    public class EHPivotMotion : MonoBehaviour
    {
        public Vector3 pivot;
        public float bobAmplitude = 0.12f;
        public float bobSpeed = 0.55f;
        public float rollDegrees = 0.9f;
        public float rollSpeed = 0.42f;
        public float pitchDegrees = 0.35f;
        public float pitchSpeed = 0.31f;
        public float phase;

        Vector3 basePos;

        void Awake() { basePos = transform.localPosition; }

        void Update()
        {
            float t = Time.time + phase;
            float roll = Mathf.Sin(t * rollSpeed) * rollDegrees;
            float pitch = Mathf.Sin(t * pitchSpeed + 1.1f) * pitchDegrees;
            Quaternion q = Quaternion.Euler(pitch, 0f, roll);
            float bob = Mathf.Sin(t * bobSpeed) * bobAmplitude;
            transform.localRotation = q;
            transform.localPosition = basePos + (pivot - q * pivot) + Vector3.up * bob;
        }
    }
}
