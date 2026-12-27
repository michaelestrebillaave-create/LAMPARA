using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// A burst of glowing sparks over the UI (gold dust on a right answer, a completed quest, a streak): soft dots
    /// fly out from a point, slow down, drift, fade and are gone. Screen-space UI cannot show particle systems,
    /// so the sparks are plain images; 10-30 of them for under a second is nothing for a phone.
    /// </summary>
    public class UIBurst : MonoBehaviour
    {
        private struct Spark { public RectTransform rt; public Image img; public Vector2 velocity; public float size, life, spin; }

        private readonly List<Spark> sparks = new List<Spark>();
        private float time, duration;
        private Color color;

        public static readonly Color Gold = new Color(1f, 0.82f, 0.38f, 1f);

        /// <summary>Sparks at a screen position (pixels), over everything on <paramref name="canvas"/>.</summary>
        public static void BurstAtScreen(Canvas canvas, Vector2 screenPos, Color color, int count = 24, float speed = 600f, float duration = 0.9f, float size = 24f)
        {
            if (canvas == null) return;
            var root = canvas.rootCanvas.transform as RectTransform;
            var cam = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPos, cam, out var local)) return;
            var go = new GameObject("BurstPoint", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.localPosition = local;
            Burst(rt, color, count, speed, duration, size);
            Destroy(go);
        }

        /// <summary>Sparks from the middle of <paramref name="at"/>, drawn over everything else on its canvas.</summary>
        public static void Burst(RectTransform at, Color color, int count = 18, float speed = 520f, float duration = 0.8f, float size = 22f)
        {
            if (at == null) return;
            var canvas = at.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var root = canvas.rootCanvas.transform as RectTransform;

            var go = new GameObject("UIBurst", typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.SetAsLastSibling();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.position = at.TransformPoint(at.rect.center);
            var burst = go.AddComponent<UIBurst>();
            burst.color = color;
            burst.duration = duration;
            for (int i = 0; i < count; i++)
            {
                var s = new GameObject("Spark", typeof(RectTransform));
                s.layer = 5;
                var srt = (RectTransform)s.transform;
                srt.SetParent(rt, false);
                var img = s.AddComponent<Image>();
                img.sprite = FXSprites.SoftDot;
                img.raycastTarget = false;
                img.color = color;
                float angle = Random.value * Mathf.PI * 2f;
                float sp = speed * Random.Range(0.35f, 1f);
                float sz = size * Random.Range(0.5f, 1.25f);
                srt.sizeDelta = new Vector2(sz, sz);
                burst.sparks.Add(new Spark
                {
                    rt = srt, img = img, size = sz,
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * sp,
                    life = duration * Random.Range(0.6f, 1f),
                    spin = Random.Range(0.8f, 1.2f)
                });
            }
        }

        private void Update()
        {
            float dt = FXRunner.Dt;
            time += dt;
            for (int i = 0; i < sparks.Count; i++)
            {
                var s = sparks[i];
                if (s.rt == null) continue;
                float p = Mathf.Clamp01(time / s.life);
                s.velocity *= Mathf.Pow(0.05f, dt);           // quick slow-down
                s.velocity += new Vector2(0f, -140f) * dt;    // a little fall, like dust
                s.rt.anchoredPosition += s.velocity * dt;
                float twinkle = 0.75f + 0.25f * Mathf.Sin((time * 22f + i) * s.spin);
                s.img.color = new Color(color.r, color.g, color.b, color.a * (1f - p * p) * twinkle);
                float scale = Mathf.Lerp(1f, 0.3f, p);
                s.rt.sizeDelta = new Vector2(s.size * scale, s.size * scale);
                sparks[i] = s;
            }
            if (time >= duration) Destroy(gameObject);
        }
    }
}
