using System.Collections;
using TMPro;
using UnityEngine;

namespace Lampara.FX
{
    /// <summary>
    /// A band of gold light that sweeps once across a text, letter by letter (a title catching the light).
    /// Works on the text's vertex colours, so fonts, outlines and sizes stay as they are.
    /// </summary>
    public class TextShimmer : MonoBehaviour
    {
        private static readonly Color32 Shine = new Color32(255, 222, 150, 255);   // warm gold, soft enough that no letter washes out (Fix_AT)

        public static void Play(TMP_Text text, float delay = 0f, float duration = 0.9f)
        {
            if (text == null || !text.gameObject.activeInHierarchy) return;
            var s = text.GetComponent<TextShimmer>();
            if (s == null) s = text.gameObject.AddComponent<TextShimmer>();
            s.StopAllCoroutines();
            s.StartCoroutine(s.Sweep(text, delay, duration));
        }

        private IEnumerator Sweep(TMP_Text text, float delay, float duration)
        {
            float w = 0f;
            while (w < delay) { w += FXRunner.Dt; yield return null; }
            text.ForceMeshUpdate();
            var info = text.textInfo;
            if (info.characterCount == 0) yield break;

            // original colours, and each letter's place across the text (0 left .. 1 right)
            var original = new Color32[info.meshInfo.Length][];
            for (int m = 0; m < info.meshInfo.Length; m++) original[m] = (Color32[])info.meshInfo[m].colors32.Clone();
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                minX = Mathf.Min(minX, c.bottomLeft.x);
                maxX = Mathf.Max(maxX, c.topRight.x);
            }
            float span = Mathf.Max(1f, maxX - minX);

            float t = 0f;
            while (t < duration && text != null)
            {
                t += FXRunner.Dt;
                float centre = Mathf.Lerp(-0.25f, 1.25f, t / duration);
                for (int i = 0; i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i];
                    if (!c.isVisible) continue;
                    float x = ((c.bottomLeft.x + c.topRight.x) * 0.5f - minX) / span;
                    float weight = Mathf.Exp(-Mathf.Pow((x - centre) / 0.09f, 2f)) * 0.55f;
                    int m = c.materialReferenceIndex, v = c.vertexIndex;
                    var cols = info.meshInfo[m].colors32;
                    for (int k = 0; k < 4; k++) cols[v + k] = Color32.Lerp(original[m][v + k], Shine, weight);
                }
                text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
                yield return null;
            }
            if (text != null) text.ForceMeshUpdate();
        }
    }
}
