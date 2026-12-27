using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lampara.FX
{
    /// <summary>
    /// Marks progress on the Quest Map the first time it is opened after the player moved on. A main quest just
    /// finished: its "completed" badge is stamped down like a wax seal (thud, strong vibration), then the next quest's
    /// card lights up with gold dust. A sub-quest step inside the same quest: the status line ("In Progress · III.2
    /// of 4") pops with a chime. What each account last saw is kept per account, so a shared phone never replays it.
    /// Added automatically to the Quest Map in the Lobby.
    /// </summary>
    public class QuestMapJuice : MonoBehaviour
    {
        private QuestMapManager map;
        private bool wasOpen;

        /// <summary>Fix_EO: true while this class celebrates new progress on the map (seals stamped, the new quest's card in
        /// gold dust). The map's own opening pulse on the current pin stays quiet then, so only one set of effects plays.</summary>
        public static bool CelebratingNow { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded += (s, m) => Attach();
            Attach();
        }

        private static void Attach()
        {
            foreach (var m in FindObjectsByType<QuestMapManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m.GetComponent<QuestMapJuice>() == null) m.gameObject.AddComponent<QuestMapJuice>().map = m;
        }

        private static string Key => "Lampara_QuestMapSeen_" + AuthManager.playerId;

        private void LateUpdate()
        {
            if (map == null || map.boardRoot == null) return;
            bool open = map.boardRoot.gameObject.activeInHierarchy;
            if (open && !wasOpen) StartCoroutine(Run());
            wasOpen = open;
        }

        private IEnumerator Run()
        {
            yield return OnOpened();
            CelebratingNow = false;
        }

        private IEnumerator OnOpened()
        {
            if (DemoMode.Active) yield break;
            var data = GameManager.Instance != null ? GameManager.Instance.currentData : null;
            if (data == null || map.questNodes == null) yield break;
            // Before the server's progress has arrived (Remember Me, first seconds in the Lobby) the data is only the
            // default MQ1: don't record it as "seen", or the next look replays the stamps of every finished quest.
            if (!QuestMapManager.ProgressSynced) yield break;
            int mq = Mathf.Max(1, data.currentMainQuest), sq = Mathf.Max(1, data.currentSubQuest);
            int now = mq * 100 + sq;
            int seen = PlayerPrefs.GetInt(Key, -1);
            PlayerPrefs.SetInt(Key, now);
            PlayerPrefs.Save();
            if (seen < 0 || now <= seen) yield break;   // first look ever, or nothing new
            CelebratingNow = true;                       // Fix_EO: the map's pin pulse waits for this to end

            // let the board finish unrolling
            float w = 0f;
            while (w < 0.75f) { w += FXRunner.Dt; yield return null; }

            int seenMq = seen / 100;
            if (mq > seenMq)
            {
                foreach (var node in map.questNodes)
                {
                    if (node.mainQuestID < seenMq || node.mainQuestID >= mq || node.completedBadge == null) continue;
                    yield return Stamp((RectTransform)node.completedBadge.transform);
                }
                foreach (var node in map.questNodes)
                {
                    if (node.mainQuestID != mq || node.nodeButton == null) continue;
                    var card = (RectTransform)node.nodeButton.transform;
                    UIJuice.Punch(card, 1.06f, 0.45f);
                    UIBurst.Burst(card, UIBurst.Gold, 24, 560f, 1f, 22f);
                    if (node.statusText != null) TextShimmer.Play(node.statusText, 0.2f, 0.9f);
                    JuiceAudio.Play(JuiceSfx.Chime(), 0.7f);
                }
            }
            else
            {
                foreach (var node in map.questNodes)
                {
                    if (node.mainQuestID != mq || node.statusText == null) continue;
                    UIJuice.Punch(node.statusText.rectTransform, 1.15f, 0.4f);
                    UIBurst.Burst(node.statusText.rectTransform, UIBurst.Gold, 12, 360f, 0.7f, 16f);
                    TextShimmer.Play(node.statusText, 0.15f, 0.8f);
                    JuiceAudio.Play(JuiceSfx.Chime(), 0.55f);
                }
            }
        }

        /// <summary>The badge drops from large onto the card and lands with a thud.</summary>
        private IEnumerator Stamp(RectTransform badge)
        {
            if (badge == null || !badge.gameObject.activeInHierarchy) yield break;
            Vector3 rest = badge.localScale;
            var group = badge.GetComponent<CanvasGroup>();
            if (group == null) group = badge.gameObject.AddComponent<CanvasGroup>();
            float t = 0f;
            const float drop = 0.22f;
            while (t < drop && badge != null)
            {
                t += FXRunner.Dt;
                float p = Mathf.Clamp01(t / drop);
                badge.localScale = rest * Mathf.Lerp(2.4f, 1f, p * p);
                group.alpha = Mathf.Clamp01(p * 2f);
                yield return null;
            }
            if (badge == null) yield break;
            badge.localScale = rest;
            group.alpha = 1f;
            JuiceAudio.Play(JuiceSfx.Stamp(), 1f);
            Haptics.Pulse(Haptics.Pattern.Heavy);
            UIJuice.Punch(badge, 0.9f, 0.25f);
            UIBurst.Burst(badge, new Color(0.85f, 0.2f, 0.15f), 10, 300f, 0.5f, 14f);   // a few flecks of red wax
            float w = 0f;
            while (w < 0.35f) { w += FXRunner.Dt; yield return null; }
        }
    }
}
