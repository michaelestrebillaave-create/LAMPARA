using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lampara.FX
{
    /// <summary>
    /// A coloured glow around the screen edges, over the quest UI but under every window: a short red flash on a
    /// reckless answer, and a slow red heartbeat pulse while suspicion is in the danger zone. Resets when a scene
    /// loads, so the pulse never follows the player into the lobby or AR.
    /// </summary>
    public class EdgeVignette : MonoBehaviour
    {
        private static EdgeVignette instance;

        private Image image;
        private Color flashColor;
        private float flashPeak, flashTime, flashDuration;
        private Color pulseColor;
        private float pulseStrength, pulseTarget, beatTime;
        private Color tintColor, tintTargetColor;
        private float tintAlpha, tintTarget;

        private static EdgeVignette Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("EdgeVignette", typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;   // over the quest UI (0), under the briefing card (840) and fades (850+)
            instance = go.AddComponent<EdgeVignette>();
            var img = new GameObject("Vignette", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.sprite = FXSprites.Vignette;
            img.raycastTarget = false;
            img.color = Color.clear;
            instance.image = img;
            return instance;
        }

        /// <summary>A single glow that rises fast and fades over <paramref name="duration"/>.</summary>
        public static void Flash(Color color, float peak = 0.55f, float duration = 0.6f)
        {
            var v = Get();
            v.flashColor = color;
            v.flashPeak = peak;
            v.flashDuration = duration;
            v.flashTime = 0f;
        }

        /// <summary>A heartbeat glow that keeps going at <paramref name="strength"/> (0 stops it, fading out).</summary>
        public static void Pulse(Color color, float strength)
        {
            if (strength <= 0f && instance == null) return;
            var v = Get();
            v.pulseColor = color;
            v.pulseTarget = Mathf.Clamp01(strength);
        }

        /// <summary>A steady glow that follows <paramref name="alpha"/> smoothly (0 lets it fade away).</summary>
        public static void Tint(Color color, float alpha)
        {
            if (alpha <= 0f && instance == null) return;
            var v = Get();
            v.tintTargetColor = color;
            v.tintTarget = Mathf.Clamp01(alpha);
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            pulseTarget = pulseStrength = 0f;
            tintTarget = tintAlpha = 0f;
            flashDuration = 0f;
        }

        private void Update()
        {
            float dt = FXRunner.Dt;
            pulseStrength = Mathf.MoveTowards(pulseStrength, pulseTarget, dt * 0.8f);

            // lub-dub at ~66 bpm
            beatTime = (beatTime + dt) % 0.9f;
            float beat = Mathf.Exp(-beatTime * 9f) + 0.6f * Mathf.Exp(-Mathf.Max(0f, beatTime - 0.22f) * 9f) * (beatTime > 0.22f ? 1f : 0f);
            float pulseAlpha = pulseStrength * (0.3f + 0.3f * Mathf.Clamp01(beat));

            float flashAlpha = 0f;
            if (flashDuration > 0f && flashTime < flashDuration)
            {
                flashTime += dt;
                float p = flashTime / flashDuration;
                flashAlpha = flashPeak * (p < 0.15f ? p / 0.15f : 1f - (p - 0.15f) / 0.85f);
            }

            tintAlpha = Mathf.MoveTowards(tintAlpha, tintTarget, dt * 0.9f);
            tintColor = Color.Lerp(tintColor, tintTargetColor, Mathf.Min(1f, dt * 6f));

            if (flashAlpha <= 0.001f && pulseAlpha <= 0.001f && tintAlpha <= 0.001f)
            {
                if (image.color.a != 0f) image.color = Color.clear;
                return;
            }
            Color c = flashAlpha >= pulseAlpha ? flashColor : pulseColor;
            float a = Mathf.Max(flashAlpha, pulseAlpha);
            if (tintAlpha > a) { c = tintColor; a = tintAlpha; }
            image.color = new Color(c.r, c.g, c.b, a);
        }

        /// <summary>Seconds into the current heartbeat (0 at a "lub"), for effects that beat along with it.</summary>
        public static float BeatPhase => instance != null ? instance.beatTime : 0f;
    }
}
