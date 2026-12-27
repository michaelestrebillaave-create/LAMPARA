using UnityEngine;
using UnityEngine.EventSystems;

namespace Lampara.Lobby
{
    /// <summary>
    /// The part of the leaderboard scroll the player grabs (the rolls and the arrow tab): drag to unroll or roll up,
    /// tap to open or close. Passes everything to <see cref="LeaderboardScroll"/>.
    /// </summary>
    public class LeaderboardScrollHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public LeaderboardScroll scroll;

        public void OnBeginDrag(PointerEventData e) { if (scroll != null) scroll.DragBegin(e); }
        public void OnDrag(PointerEventData e) { if (scroll != null) scroll.DragMove(e); }
        public void OnEndDrag(PointerEventData e) { if (scroll != null) scroll.DragEnd(e); }

        public void OnPointerClick(PointerEventData e)
        {
            if (scroll != null && !e.dragging) scroll.Tap();
        }
    }
}
