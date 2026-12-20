using System.Collections;
using UnityEngine;
using UnityEngine.UI;

internal enum NotificationKind { Success, Warning, Error }

internal sealed class FloatingNotifications : MonoBehaviour
{
    private GameObject card;
    private Image stripe;
    private Text heading;
    private Text body;
    private Coroutine dismissal;

    public static FloatingNotifications Create(Canvas parentCanvas, Sprite panelSprite, Font font, Color textColor)
    {
        var root = new GameObject("Floating notifications", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster), typeof(FloatingNotifications));
        root.layer = parentCanvas.gameObject.layer;
        var rootRect = (RectTransform)root.transform;
        rootRect.SetParent(parentCanvas.transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        var canvas = root.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingLayerID = parentCanvas.sortingLayerID;
        canvas.sortingOrder = parentCanvas.sortingOrder + 10;

        var notifications = root.GetComponent<FloatingNotifications>();
        notifications.BuildCard(panelSprite, font, textColor);
        return notifications;
    }

    public void Show(string message, NotificationKind kind, float? durationSeconds = null)
    {
        if (dismissal != null)
            StopCoroutine(dismissal);

        var (label, color, seconds) = kind switch
        {
            NotificationKind.Success => ("Success", new Color32(24, 107, 47, 255), 4f),
            NotificationKind.Warning => ("Warning", new Color32(151, 89, 15, 255), 5f),
            _ => ("Error", new Color32(166, 27, 27, 255), 7f)
        };
        heading.text = label;
        heading.color = color;
        stripe.color = color;
        body.text = message;
        card.SetActive(true);
        dismissal = StartCoroutine(DismissAfter(durationSeconds ?? seconds));
    }

    private void BuildCard(Sprite panelSprite, Font font, Color textColor)
    {
        card = new GameObject("Notification", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(transform, false);
        var surface = card.GetComponent<Image>();
        surface.sprite = panelSprite;
        surface.type = Image.Type.Sliced;
        surface.raycastTarget = true;
        surface.color = new Color32(255, 251, 241, 252);
        var rect = surface.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-85f, -85f);
        rect.sizeDelta = new Vector2(1150f, 260f);

        var close = card.AddComponent<Button>();
        close.transition = Selectable.Transition.None;
        close.navigation = new Navigation { mode = Navigation.Mode.None };
        close.onClick.AddListener(Dismiss);

        var accent = new GameObject("Status accent", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(rect, false);
        stripe = accent.GetComponent<Image>();
        stripe.raycastTarget = false;
        SetBounds(stripe.rectTransform, new Vector2(29, 29), new Vector2(-1105, -29));

        heading = CreateLabel(font, textColor, rect, "Status", 55, FontStyle.Bold);
        SetBounds(heading.rectTransform, new Vector2(85, 180), new Vector2(-115, -26));
        var cross = CreateLabel(font, textColor, rect, "×", 68, FontStyle.Normal);
        cross.alignment = TextAnchor.MiddleCenter;
        SetBounds(cross.rectTransform, new Vector2(1020, 174), new Vector2(-30, -22));
        body = CreateLabel(font, textColor, rect, "", 51, FontStyle.Normal);
        body.resizeTextForBestFit = true;
        body.resizeTextMinSize = 34;
        body.resizeTextMaxSize = 51;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        SetBounds(body.rectTransform, new Vector2(85, 34), new Vector2(-48, -89));
        card.SetActive(false);
    }

    private static Text CreateLabel(Font font, Color color, RectTransform parent, string value, int size, FontStyle style)
    {
        var obj = new GameObject("Notification text", typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        var label = obj.GetComponent<Text>();
        label.font = font;
        label.color = color;
        label.text = value;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAnchor.MiddleLeft;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    private static void SetBounds(RectTransform rect, Vector2 bottomLeft, Vector2 topRight)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = bottomLeft;
        rect.offsetMax = topRight;
    }

    private IEnumerator DismissAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        dismissal = null;
        card.SetActive(false);
    }

    private void Dismiss()
    {
        if (dismissal != null)
            StopCoroutine(dismissal);

        dismissal = null;
        card.SetActive(false);
    }
}
