using UnityEngine;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// Lamp embers drifting up across a UI area: small warm dots that rise, sway, flicker and fade, recycled
    /// forever. A handful of images, no particle system, so it works on any Screen Space canvas.
    /// </summary>
    public class UIEmbers : MonoBehaviour
    {
        public int count = 22;
        public Color color = new Color(1f, 0.62f, 0.22f, 1f);
        public float minSize = 6f, maxSize = 16f;

        private RectTransform area;
        private RectTransform[] dots;
        private Image[] images;
        private float[] age, life, speed, size, drift, phase;

        public static UIEmbers Create(RectTransform parent, int siblingIndex, int count = 22)
        {
            var go = new GameObject("FX_Embers", typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
            var e = go.AddComponent<UIEmbers>();
            e.count = count;
            return e;
        }

        private void Start()
        {
            area = (RectTransform)transform;
            dots = new RectTransform[count];
            images = new Image[count];
            age = new float[count]; life = new float[count]; speed = new float[count];
            size = new float[count]; drift = new float[count]; phase = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Ember", typeof(RectTransform));
                go.layer = 5;
                dots[i] = (RectTransform)go.transform;
                dots[i].SetParent(area, false);
                images[i] = go.AddComponent<Image>();
                images[i].sprite = FXSprites.SoftDot;
                images[i].raycastTarget = false;
                Respawn(i, Random.value);
            }
        }

        private void Respawn(int i, float startAge)
        {
            var r = area.rect;
            life[i] = Random.Range(4f, 8f);
            age[i] = startAge * life[i];
            speed[i] = Random.Range(40f, 110f);
            size[i] = Random.Range(minSize, maxSize);
            drift[i] = Random.Range(-25f, 25f);
            phase[i] = Random.value * 10f;
            dots[i].anchoredPosition = new Vector2(Random.Range(r.xMin, r.xMax), r.yMin - 10f + speed[i] * age[i]);
        }

        private void Update()
        {
            if (dots == null) return;
            float dt = FXRunner.Dt;
            var r = area.rect;
            for (int i = 0; i < count; i++)
            {
                age[i] += dt;
                if (age[i] >= life[i]) { Respawn(i, 0f); continue; }
                float p = age[i] / life[i];
                var pos = dots[i].anchoredPosition;
                pos.y += speed[i] * dt;
                pos.x += (drift[i] + Mathf.Sin(Time.unscaledTime * 1.3f + phase[i]) * 18f) * dt;
                dots[i].anchoredPosition = pos;
                float flicker = 0.6f + 0.4f * Mathf.PerlinNoise(phase[i], Time.unscaledTime * 3f);
                float fade = Mathf.Sin(p * Mathf.PI);
                images[i].color = new Color(color.r, color.g, color.b, 0.95f * fade * flicker);
                float s = size[i] * Mathf.Lerp(1f, 0.5f, p);
                dots[i].sizeDelta = new Vector2(s, s);
                if (pos.y > r.yMax + 20f) Respawn(i, 0f);
            }
        }
    }
}
