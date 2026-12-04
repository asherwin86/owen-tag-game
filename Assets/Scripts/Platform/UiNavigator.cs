using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TagGame.Platform
{
    /// <summary>
    /// TV remotes and controllers: menus are driven with the D-pad / arrows and OK / A. Makes sure a button is always
    /// selected on the menu that's showing, and makes the selected one stand out so you can see it from the sofa.
    /// </summary>
    public class UiNavigator : MonoBehaviour
    {
        private float _at;
        private Selectable _last;
        private bool _padUsed;

        private void Update()
        {
            var pad = Gamepad.current;
            if (pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.1f || pad.leftStick.ReadValue().sqrMagnitude > 0.3f || pad.buttonSouth.wasPressedThisFrame)) _padUsed = true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 4f && !DeviceMode.IsTV) _padUsed = false;
            bool wanted = DeviceMode.IsTV || _padUsed;
            if (!wanted || DeviceMode.IsVR) return;
            if (Time.unscaledTime < _at) return;
            _at = Time.unscaledTime + 0.3f;
            var es = EventSystem.current;
            if (es == null) return;
            var sel = es.currentSelectedGameObject;
            if (sel != null && sel.activeInHierarchy && sel.GetComponent<Selectable>() is Selectable s && s.IsInteractable())
            {
                Highlight(s);
                return;
            }
            // pick the first button on the front-most menu that's showing
            Selectable best = null; int bestOrder = int.MinValue; float bestY = float.MinValue;
            foreach (var b in Selectable.allSelectablesArray)
            {
                if (b == null || !b.IsInteractable() || !b.gameObject.activeInHierarchy) continue;
                var c = b.GetComponentInParent<Canvas>();
                if (c == null || !c.isActiveAndEnabled) continue;
                int order = c.rootCanvas.sortingOrder;
                float y = b.transform.position.y;
                if (order > bestOrder || (order == bestOrder && y > bestY)) { bestOrder = order; bestY = y; best = b; }
            }
            if (best != null) { es.SetSelectedGameObject(best.gameObject); Highlight(best); }
        }

        private void Highlight(Selectable s)
        {
            if (s == _last) return;
            _last = s;
            var cb = s.colors;
            cb.selectedColor = new Color(1f, 0.85f, 0.25f);
            cb.highlightedColor = new Color(1f, 0.9f, 0.5f);
            cb.colorMultiplier = 1.2f;
            s.colors = cb;
        }
    }
}
