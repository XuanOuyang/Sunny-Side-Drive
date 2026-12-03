using UnityEngine;
using UnityEngine.EventSystems;

// Makes a menu button grow a little when the mouse is over it or it's selected with the keyboard.
// Uses unscaled time so it still animates while the game is paused.
public class UIButtonPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public float popScale = 1.06f;
    public float speed = 14f;

    private bool hovered, selected;

    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;

    private void OnDisable()
    {
        hovered = selected = false;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        float target = (hovered || selected) ? popScale : 1f;
        float s = Mathf.Lerp(transform.localScale.x, target, speed * Time.unscaledDeltaTime);
        transform.localScale = new Vector3(s, s, 1f);
    }
}
