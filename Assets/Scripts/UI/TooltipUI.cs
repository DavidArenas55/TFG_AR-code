using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class TooltipUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Tooltip compartido")]
    [SerializeField] private GameObject tooltipPanel;
    [SerializeField] private TMP_Text tooltipText;

    [Header("Texto de este elemento")]
    [TextArea]
    [SerializeField] private string message;

    private bool hovering;

    private void Update()
    {
        if (hovering)
        {
            tooltipPanel.transform.position =
                Input.mousePosition + new Vector3(15, 15, 0);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        tooltipText.text = message;
        tooltipPanel.SetActive(true);
        hovering = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Hide();
    }

    internal void ShowAt(RectTransform button, string overrideMessage = null)
    {
        hovering = false;
        tooltipText.text = overrideMessage ?? message;
        var panel = (RectTransform)tooltipPanel.transform;
        var parent = (RectTransform)panel.parent;
        Vector3 anchor = parent.InverseTransformPoint(button.position);
        float halfWidth = panel.rect.width / 2f;
        float halfHeight = panel.rect.height / 2f;
        const float gap = 45f;
        float x = anchor.x + halfWidth + gap;
        if (x + halfWidth > parent.rect.xMax)
            x = anchor.x - halfWidth - gap;

        float y = Mathf.Clamp(anchor.y - halfHeight, parent.rect.yMin + halfHeight, parent.rect.yMax - halfHeight);
        panel.localPosition = new Vector3(x, y, 0);
        panel.SetAsLastSibling();
        tooltipPanel.SetActive(true);
    }

    internal void Hide()
    {
        hovering = false;
        tooltipPanel.SetActive(false);
    }
}
