using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Lampara.Settings;

namespace Lampara.FX
{
    /// <summary>
    /// Shakes the view for a moment: every game camera is jolted only while it renders (its transform is put back
    /// right after, so the dialogue camera and anything else that moves it never notice), and optional UI panels
    /// are jostled around their resting place. Strength 0..1 (0.4 a slip, 1 a blunder), falling off over the
    /// duration. Off when Options > Screen Shake is off.
    /// </summary>
    public class ScreenShake : MonoBehaviour
    {
        private const float CameraMove = 0.07f;   // metres at full strength
        private const float CameraRoll = 1.6f;    // degrees at full strength
        private const float UiMove = 24f;         // canvas units at full strength
        private const float Frequency = 24f;

        private static ScreenShake instance;

        private float strength, duration, time;
        private float seedX, seedY;
        private readonly Dictionary<RectTransform, Vector2> uiBase = new Dictionary<RectTransform, Vector2>();
        private readonly Dictionary<Camera, Pose> cameraBase = new Dictionary<Camera, Pose>();

        public static void Shake(float strength, float duration = 0.35f, RectTransform ui = null)
        {
            if (!GameSettings.ScreenShake || strength <= 0f) return;
            if (instance == null)
            {
                var go = new GameObject("ScreenShake");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ScreenShake>();
            }
            instance.Begin(Mathf.Clamp01(strength), Mathf.Max(0.05f, duration), ui);
        }

        private void Begin(float s, float d, RectTransform ui)
        {
            // A stronger shake takes over; a weaker one arriving mid-shake does not cut it short
            float remaining = Current();
            if (s >= remaining)
            {
                strength = s;
                duration = d;
                time = 0f;
                seedX = Random.value * 100f;
                seedY = Random.value * 100f;
            }
            if (ui != null && !uiBase.ContainsKey(ui)) uiBase[ui] = ui.anchoredPosition;
        }

        private float Current()
        {
            if (duration <= 0f || time >= duration) return 0f;
            float k = 1f - time / duration;
            return strength * k * k;
        }

        private Vector2 Noise()
        {
            float t = Time.unscaledTime * Frequency;
            return new Vector2(Mathf.PerlinNoise(seedX, t) * 2f - 1f, Mathf.PerlinNoise(seedY, t) * 2f - 1f);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            RestoreUi();
        }

        private void LateUpdate()
        {
            time += FXRunner.Dt;
            float amount = Current();
            if (amount <= 0f)
            {
                RestoreUi();
                return;
            }
            Vector2 n = Noise() * (UiMove * amount);
            var dead = new List<RectTransform>();
            foreach (var pair in uiBase)
            {
                if (pair.Key == null) { dead.Add(pair.Key); continue; }
                pair.Key.anchoredPosition = pair.Value + n;
            }
            foreach (var r in dead) uiBase.Remove(r);
        }

        private void RestoreUi()
        {
            foreach (var pair in uiBase) if (pair.Key != null) pair.Key.anchoredPosition = pair.Value;
            uiBase.Clear();
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam.cameraType != CameraType.Game || cam.targetTexture != null) return;
            float amount = Current();
            if (amount <= 0f) return;
            var t = cam.transform;
            cameraBase[cam] = new Pose(t.position, t.rotation);
            Vector2 n = Noise() * amount;
            t.position += t.right * (n.x * CameraMove) + t.up * (n.y * CameraMove);
            t.rotation = t.rotation * Quaternion.Euler(0f, 0f, n.x * CameraRoll);
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (!cameraBase.TryGetValue(cam, out var pose)) return;
            cameraBase.Remove(cam);
            if (cam != null) cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
