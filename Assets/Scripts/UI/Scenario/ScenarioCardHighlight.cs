using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class ScenarioCardHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private static readonly Color32 SelectedColor = new Color32(23, 41, 126, 255);
    private static readonly Color32 HoverColor = new Color32(218, 166, 61, 255);

    private Outline outline;
    private Toggle toggle;
    private bool pointerInside;

    public void Initialize(Toggle scenarioToggle, Graphic surface = null)
    {
        toggle = scenarioToggle;
        outline = (surface != null ? surface.gameObject : gameObject).AddComponent<Outline>();
        outline.useGraphicAlpha = false;
        Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        Refresh();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        Refresh();
    }

    private void OnDisable()
    {
        pointerInside = false;
        if (outline != null)
            Refresh();
    }

    public void Refresh()
    {
        bool selected = toggle.isOn;
        outline.effectColor = selected ? SelectedColor : HoverColor;
        outline.effectDistance = selected ? new Vector2(6f, -6f) : new Vector2(4f, -4f);
        outline.enabled = selected || (pointerInside && toggle.IsInteractable());
    }
}
