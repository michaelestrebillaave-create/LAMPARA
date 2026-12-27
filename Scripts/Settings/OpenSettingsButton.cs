using UnityEngine;
using UnityEngine.UI;

namespace Lampara.Settings
{
    /// <summary>
    /// Opens the Options screen from any button (e.g. "Setting" in a quest's Pause menu).
    /// In quests the Lobby-only rows (Replay Tutorial) are hidden.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class OpenSettingsButton : MonoBehaviour
    {
        [Tooltip("True inside quests: hides options that only make sense in the Lobby.")]
        public bool inQuest = true;

        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(() => SettingsPanel.Show(inQuest));
        }
    }
}
