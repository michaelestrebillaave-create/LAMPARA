using UnityEngine;

namespace Lampara.FX
{
    /// <summary>Removes a helper object (a darkening behind a panel) once the panel it belongs to is hidden or gone.</summary>
    public class FollowPanelVisibility : MonoBehaviour
    {
        public GameObject panel;

        private void Update()
        {
            if (panel == null || !panel.activeInHierarchy) Destroy(gameObject);
        }
    }
}
