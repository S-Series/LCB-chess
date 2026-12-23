using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LCBChess.Game.UI
{
    /// <summary>포인터가 올라오고 나가는 것을 알려 주는 작은 컴포넌트. 상점 카드에 올렸을 때 정보 창을 띄우는 데 쓴다.</summary>
    public sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Entered;
        public Action Exited;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Entered?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Exited?.Invoke();
        }
    }
}
