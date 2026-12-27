using System;
using UnityEngine;

namespace Lampara.Settings
{
    /// <summary>
    /// Fix_CX: lowers the graphics by itself while the phone is hot, and puts them back once it has cooled.
    ///
    /// Every 15 s it reads Android's thermal status (Android 10+, PowerManager.getCurrentThermalStatus: 0 none,
    /// 1 light, 2 moderate, 3 severe, 4+ critical) and the battery temperature (the BATTERY_CHANGED broadcast):
    ///   warm  = status 2, or battery 41 °C or more  -> step 1: one level lower + 30 fps
    ///   hot   = status 3+, or battery 44 °C or more -> step 2: two levels lower (Low) + 30 fps
    /// It goes up at once and comes back down one step at a time, only after 60 s in a row with status 1 or less and the
    /// battery at 39 °C or less. A short note says so (the offline note's style). The player's own Options choice is
    /// never changed or saved: <see cref="GraphicsQuality.SetHeatStep"/> only lowers the level in use.
    /// Phones only (Android); in the Editor it runs only when a test sets <see cref="TestReading"/>.
    /// </summary>
    public class ThermalGuard : MonoBehaviour
    {
        public const float CheckEvery = 15f, CoolFor = 60f;
        public const float WarmC = 41f, HotC = 44f, CoolC = 39f;

        /// <summary>Tests only: "status|°C" used instead of the phone's reading (status -1 = not available).</summary>
        public static string TestReading;

        public static int LastStatus { get; private set; } = -1;
        public static float LastBatteryC { get; private set; } = -1f;

        private static ThermalGuard instance;
        private float nextCheck, coolSince = -1f;

        // Temporarily disabled at Mico's request (25 Oct 2026).
        // Uncomment this attribute to restore automatic heat-based graphics reduction.
        // [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
#if !UNITY_ANDROID || UNITY_EDITOR
            if (!Application.isEditor) return;   // other platforms: nothing to read
#endif
            if (instance != null) return;
            var go = new GameObject("[ThermalGuard]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ThermalGuard>();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckEvery;
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(TestReading)) return;
#endif
            if (!Read(out int status, out float celsius)) return;
            LastStatus = status; LastBatteryC = celsius;
            Decide(status, celsius, Time.unscaledTime);
        }

        /// <summary>The rule, public so a test can drive it with made-up readings and times.</summary>
        public void Decide(int status, float celsius, float now)
        {
            int want = 0;
            if (status >= 3 || celsius >= HotC) want = 2;
            else if (status == 2 || celsius >= WarmC) want = 1;
            int step = GraphicsQuality.HeatStep;

            if (want > step)
            {
                coolSince = -1f;
                GraphicsQuality.SetHeatStep(want);
                Debug.Log($"[ThermalGuard] phone warm (status {status}, battery {celsius:0.0} C): step {want}");
                NetworkMonitor.ShowPlayNote("Your phone is warm · graphics lowered for a while");
                return;
            }
            bool cool = status <= 1 && (celsius < 0f || celsius <= CoolC);
            if (step > 0 && cool)
            {
                if (coolSince < 0f) coolSince = now;
                if (now - coolSince >= CoolFor)
                {
                    GraphicsQuality.SetHeatStep(step - 1);
                    coolSince = now;   // the next step down waits another full minute
                    Debug.Log($"[ThermalGuard] cooled (status {status}, battery {celsius:0.0} C): step {step - 1}");
                    if (step - 1 == 0) NetworkMonitor.ShowPlayNote("Your phone has cooled · graphics back to normal");
                }
            }
            else if (!cool) coolSince = -1f;
        }

        private static bool Read(out int status, out float celsius)
        {
            status = -1; celsius = -1f;
#if UNITY_EDITOR
            var parts = TestReading.Split('|');
            if (parts.Length != 2) return false;
            int.TryParse(parts[0], out status);
            float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out celsius);
            return true;
#elif UNITY_ANDROID
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        if (version.GetStatic<int>("SDK_INT") >= 29)
                            using (var power = activity.Call<AndroidJavaObject>("getSystemService", "power"))
                                status = power.Call<int>("getCurrentThermalStatus");
                    celsius = BatteryCelsius(activity);
                }
                return status >= 0 || celsius > 0f;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ThermalGuard] could not read the phone's temperature: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>The battery temperature from the sticky BATTERY_CHANGED broadcast (no receiver needed).</summary>
        private static float BatteryCelsius(AndroidJavaObject activity)
        {
            using (var filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED"))
            {
                // registerReceiver(null, filter): a null receiver cannot be passed through Call<>, so raw JNI
                IntPtr cls = AndroidJNI.GetObjectClass(activity.GetRawObject());
                IntPtr mid = AndroidJNI.GetMethodID(cls, "registerReceiver",
                    "(Landroid/content/BroadcastReceiver;Landroid/content/IntentFilter;)Landroid/content/Intent;");
                var args = new jvalue[2];
                args[0].l = IntPtr.Zero;
                args[1].l = filter.GetRawObject();
                IntPtr intentPtr = AndroidJNI.CallObjectMethod(activity.GetRawObject(), mid, args);
                AndroidJNI.DeleteLocalRef(cls);
                if (intentPtr == IntPtr.Zero) return -1f;
                try
                {
                    using (var intent = new AndroidJavaObject(intentPtr))
                    {
                        int tenths = intent.Call<int>("getIntExtra", "temperature", -1);
                        return tenths > 0 ? tenths / 10f : -1f;
                    }
                }
                finally { AndroidJNI.DeleteLocalRef(intentPtr); }
            }
        }
#endif
    }
}
