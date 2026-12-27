using UnityEngine;

namespace Lampara.Quests
{
    /// <summary>
    /// The room shot shown in the AR briefing of one sub-quest. Lives on a disabled camera under the scene's
    /// "[BriefingViews]" root ("BriefingView_SQ1", ...): select it and the Scene view shows the camera preview,
    /// so the shot can be nudged by hand. <see cref="place"/> is the caption shown as the view fades in.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BriefingView : MonoBehaviour
    {
        public int subQuest = 1;
        public string place;

        /// <summary>The view for sub-quest <paramref name="sq"/> in the loaded scenes, or null.</summary>
        public static BriefingView Find(int sq)
        {
            foreach (var view in FindObjectsByType<BriefingView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (view.subQuest == sq) return view;
            return null;
        }
    }
}
