// Very slow spin about a local pivot - used to drift the cloud dome.
using UnityEngine;

namespace LamparaEH
{
    public class EHPivotSpin : MonoBehaviour
    {
        public Vector3 pivot;
        public float degreesPerSecond = 0.11f;
        Vector3 basePos;
        float angle;

        void Awake() { basePos = transform.localPosition; }

        void Update()
        {
            angle += degreesPerSecond * Time.deltaTime;
            if (angle > 360f) angle -= 360f;
            Quaternion q = Quaternion.Euler(0f, angle, 0f);
            transform.localRotation = q;
            transform.localPosition = basePos + (pivot - q * pivot);
        }
    }
}
