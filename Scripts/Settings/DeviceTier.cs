using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Lampara.Settings
{
    /// <summary>
    /// How strong this phone is, as a graphics level 0 Low / 1 Medium / 2 High (Fix_CW). Three parts are rated and the
    /// weakest one wins, so a phone with plenty of memory but a budget processor or graphics chip no longer gets High:
    ///
    ///   Memory     under 3.8 GB Low, under 5.8 GB Medium, else High (the old rule; phones report a little less)
    ///   Processor  fewer than 6 cores or the fastest core under 2.0 GHz Low, under 2.6 GHz Medium, else High
    ///   Graphics   from the chip's name (Adreno / Mali / Immortalis / Xclipse / PowerVR), see GraphicsTierOf
    ///
    /// The fastest core is read from Android's /sys/devices/system/cpu/cpuN/cpufreq/cpuinfo_max_freq (Unity's
    /// processorFrequency is often a small core). Anything unknown counts as Medium. On a computer (Editor) the
    /// processor and graphics parts count as High. Measured once per run.
    /// </summary>
    public static class DeviceTier
    {
        public static int RamMB { get; private set; }
        public static int CpuCores { get; private set; }
        public static int CpuMaxMHz { get; private set; }
        public static string Gpu { get; private set; }
        public static int MemoryTier { get; private set; }
        public static int ProcessorTier { get; private set; }
        public static int GraphicsTier { get; private set; }

        private static bool measured;

        /// <summary>The recommended graphics level: the weakest of memory, processor and graphics.</summary>
        public static int Recommended
        {
            get
            {
                Measure();
                return Mathf.Min(MemoryTier, Mathf.Min(ProcessorTier, GraphicsTier));
            }
        }

        public static string Describe()
        {
            Measure();
            string[] n = GameSettings.GraphicsPresetNames;
            return $"memory {RamMB} MB = {n[MemoryTier]}, processor {CpuCores} cores / {CpuMaxMHz} MHz = {n[ProcessorTier]}, " +
                   $"graphics '{Gpu}' = {n[GraphicsTier]} -> {n[Recommended]}";
        }

        private static void Measure()
        {
            if (measured) return;
            measured = true;
            RamMB = SystemInfo.systemMemorySize;
            CpuCores = SystemInfo.processorCount;
            CpuMaxMHz = Mathf.Max(SystemInfo.processorFrequency, FastestCoreMHz());
            Gpu = SystemInfo.graphicsDeviceName ?? "";
            MemoryTier = MemoryTierOf(RamMB);
            bool phone = Application.isMobilePlatform;
            ProcessorTier = phone ? ProcessorTierOf(CpuCores, CpuMaxMHz) : 2;
            GraphicsTier = phone ? GraphicsTierOf(Gpu) : 2;
        }

        public static int MemoryTierOf(int mb)
        {
            if (mb <= 0) return 1;
            if (mb < 3800) return 0;
            if (mb < 5800) return 1;
            return 2;
        }

        public static int ProcessorTierOf(int cores, int maxMHz)
        {
            if (cores > 0 && cores < 6) return 0;
            if (maxMHz <= 0) return 1;            // speed unknown: middle
            if (maxMHz < 2000) return 0;
            if (maxMHz < 2600) return 1;
            return 2;
        }

        /// <summary>
        /// Adreno 725 and up, 650-699, 8xx: High; Adreno 618-649 and 700-724: Medium; older Adreno: Low.
        /// Immortalis, Mali-G7xx/G9xx, Mali-G6xx with 4+ cores: High; Mali-G6xx (fewer cores), G76-G78, G68: Medium;
        /// Mali-G57 and older, Mali-T: Low. Xclipse 9xx: High, other Xclipse: Medium. PowerVR: Low. Unknown: Medium.
        /// </summary>
        public static int GraphicsTierOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return 1;
            string g = name.ToLowerInvariant();

            var adreno = Regex.Match(g, @"adreno\D*(\d{3})");
            if (adreno.Success)
            {
                int n = int.Parse(adreno.Groups[1].Value);
                if (n >= 725) return 2;           // 725-799 and every 8xx
                if (n >= 700) return 1;
                if (n >= 650) return 2;
                if (n >= 618) return 1;
                return 0;
            }
            if (g.Contains("immortalis")) return 2;
            var mali = Regex.Match(g, @"mali-?\s*g(\d{2,3})");
            if (mali.Success)
            {
                int n = int.Parse(mali.Groups[1].Value);
                var mc = Regex.Match(g, @"mc(\d+)");
                int cores = mc.Success ? int.Parse(mc.Groups[1].Value) : 0;
                if (n >= 700) return 2;
                if (n >= 600) return cores >= 4 ? 2 : 1;
                if (n >= 76 && n <= 78) return 1;
                if (n == 68) return 1;
                return 0;                         // G57, G52, G51, G31, G71, G72 ...
            }
            if (g.Contains("mali")) return 0;      // Mali-T and other old Mali
            var xclipse = Regex.Match(g, @"xclipse\D*(\d{3})");
            if (xclipse.Success) return int.Parse(xclipse.Groups[1].Value) >= 900 ? 2 : 1;
            if (g.Contains("powervr")) return 0;
            return 1;
        }

        private static int FastestCoreMHz()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int best = 0;
            for (int i = 0; i < 16; i++)
            {
                try
                {
                    string p = $"/sys/devices/system/cpu/cpu{i}/cpufreq/cpuinfo_max_freq";
                    if (!File.Exists(p)) continue;
                    if (int.TryParse(File.ReadAllText(p).Trim(), out int khz)) best = Mathf.Max(best, khz / 1000);
                }
                catch { /* not readable on this phone: Unity's figure is used */ }
            }
            return best;
#else
            return 0;
#endif
        }
    }
}
