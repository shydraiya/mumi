using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Mumi.SampleMultiplayer
{
    public sealed class JoseonSliderCommit : MonoBehaviour,IPointerUpHandler,IDeselectHandler
    {
        public Action commit;
        public void OnPointerUp(PointerEventData data)=>commit?.Invoke();
        public void OnDeselect(BaseEventData data)=>commit?.Invoke();
    }
}
