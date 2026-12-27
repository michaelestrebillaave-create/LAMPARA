using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Lampara.Settings;

namespace Lampara.FX
{
    /// <summary>
    /// Makes the suspicion meter react. Rising: the bar jolts and its fill flashes white. Falling (the streak
    /// reward): the meter pops with a gold flash and gold dust. Above 75%: the meter beats like a heart, the screen
    /// edges pulse red and a quiet heartbeat plays. At 100%: the bar flashes red and white for the Game Over.
    /// Added by SuspicionMeter itself; the meter tells it about each committed change.
    /// </summary>
    public class SuspicionJuice : MonoBehaviour
    {
        private const float DangerFraction = 0.75f;
        private static readonly Color Danger = new Color(0.85f, 0.05f, 0.05f);
        private static readonly Color GoldFlash = new Color(1f, 0.85f, 0.4f);

        private SuspicionMeter meter;
        private RectTransform panel;
        private Image flash;
        private Vector3 panelScale = Vector3.one;
        private bool scaleCaptured;
        private bool wasInDanger;
        private float lastBeat = 1f;
        private Coroutine flashRoutine, joltRoutine;

        public void Init(SuspicionMeter owner)
        {
            meter = owner;
            if (owner.suspicionPanel != null) panel = owner.suspicionPanel.transform as RectTransform;
            Image fill = owner.suspicionFillImage;
            if (fill == null && owner.suspicionSlider != null && owner.suspicionSlider.fillRect != null)
                fill = owner.suspicionSlider.fillRect.GetComponent<Image>();
            if (fill != null)
            {
                var go = new GameObject("FX_Flash", typeof(RectTransform));
                go.layer = 5;
                flash = go.AddComponent<Image>();
                flash.transform.SetParent(fill.transform, false);
                var rt = flash.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                flash.raycastTarget = false;
                flash.color = Color.clear;
            }
        }

        /// <summary>Called by the meter after a change is committed (not for silent redraws).</summary>
        public void Changed(int before, int after, int max)
        {
            if (!isActiveAndEnabled) return;
            if (after >= max)
            {
                Flash(new[] { Danger, Color.white, Danger, Color.white, Danger }, 0.9f);
                Jolt(1f);
            }
            else if (after > before)
            {
                Flash(new[] { Color.white }, 0.3f);
                Jolt(0.6f);
            }
            else if (after < before)
            {
                Flash(new[] { GoldFlash }, 0.5f);
                if (panel != null)
                {
                    UIJuice.Punch(panel, 1.1f, 0.4f);
                    UIBurst.Burst(panel, UIBurst.Gold, 16, 420f, 0.8f, 20f);
                }
            }
        }

        private void Flash(Color[] colors, float duration)
        {
            if (flash == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine(colors, duration));
        }

        private IEnumerator FlashRoutine(Color[] colors, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += FXRunner.Dt;
                float p = Mathf.Clamp01(t / duration);
                int i = Mathf.Min(colors.Length - 1, (int)(p * colors.Length));
                float local = p * colors.Length - i;
                var c = colors[i];
                flash.color = new Color(c.r, c.g, c.b, 0.85f * (1f - local) * (1f - p * 0.5f));
                yield return null;
            }
            flash.color = Color.clear;
            flashRoutine = null;
        }

        private void Jolt(float strength)
        {
            if (panel == null || !GameSettings.ScreenShake) return;
            if (joltRoutine != null) return;   // a jolt already running keeps the true home position
            joltRoutine = StartCoroutine(JoltRoutine(strength));
        }

        private IEnumerator JoltRoutine(float strength)
        {
            Vector2 home = panel.anchoredPosition;
            float t = 0f;
            const float duration = 0.35f;
            float seed = Random.value * 50f;
            while (t < duration)
            {
                t += FXRunner.Dt;
                float k = 1f - t / duration;
                float n = Mathf.PerlinNoise(seed, Time.unscaledTime * 30f) * 2f - 1f;
                float m = Mathf.PerlinNoise(seed + 7f, Time.unscaledTime * 30f) * 2f - 1f;
                panel.anchoredPosition = home + new Vector2(n, m) * (14f * strength * k * k);
                yield return null;
            }
            panel.anchoredPosition = home;
            joltRoutine = null;
        }

        private void Update()
        {
            if (meter == null || panel == null) return;
            if (!scaleCaptured) { panelScale = panel.localScale; scaleCaptured = true; }

            float fraction = meter.GetCurrentSuspicion() / (float)Mathf.Max(1, meter.GetMaxSuspicion());
            bool visible = panel.gameObject.activeInHierarchy;
            bool danger = visible && !PauseService.IsPaused && fraction >= DangerFraction && fraction < 1f;

            if (danger)
            {
                float strength = Mathf.Lerp(0.5f, 1f, (fraction - DangerFraction) / (1f - DangerFraction));
                EdgeVignette.Pulse(Danger, strength);
                float phase = EdgeVignette.BeatPhase;
                float beat = Mathf.Exp(-phase * 10f) + (phase > 0.22f ? 0.6f * Mathf.Exp(-(phase - 0.22f) * 10f) : 0f);
                panel.localScale = panelScale * (1f + 0.035f * beat);
                // a quiet heartbeat on each "lub" (not under the pause menu)
                if (phase < lastBeat && !PauseService.IsPaused) JuiceAudio.Play(JuiceSfx.Heartbeat(), 0.28f);
                lastBeat = phase;
                if (!wasInDanger) Haptics.Pulse(Haptics.Pattern.Medium);
            }
            else if (wasInDanger)
            {
                EdgeVignette.Pulse(Danger, 0f);
                panel.localScale = panelScale;
            }
            wasInDanger = danger;
        }

        private void OnDisable()
        {
            if (wasInDanger) EdgeVignette.Pulse(Danger, 0f);
            if (panel != null && scaleCaptured) panel.localScale = panelScale;
            wasInDanger = false;
            joltRoutine = null;
            flashRoutine = null;
            if (flash != null) flash.color = Color.clear;
        }
    }
}
