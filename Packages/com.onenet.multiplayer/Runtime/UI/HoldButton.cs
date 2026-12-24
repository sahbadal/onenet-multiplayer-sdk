using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OneNet.UI
{
    [AddComponentMenu("")]
    internal sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private bool _held;

        public event Action<bool> HeldChanged;

        public void OnPointerDown(PointerEventData eventData) => SetHeld(true);
        public void OnPointerUp(PointerEventData eventData) => SetHeld(false);
        public void OnPointerExit(PointerEventData eventData) => SetHeld(false);

        private void OnDisable() => SetHeld(false);

        private void SetHeld(bool held)
        {
            if (_held == held) return;
            _held = held;
            HeldChanged?.Invoke(held);
        }
    }
}
