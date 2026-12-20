using UnityEngine;
using UnityEngine.UI;

internal sealed class PlayLoadingIndicator : MonoBehaviour
{
    private Text label;
    private Image playIcon;
    private RectTransform spinner;
    private string originalLabel;
    private int originalSize;
    private float elapsed;

    public void Initialize(Text buttonLabel, Image buttonIcon)
    {
        label = buttonLabel;
        playIcon = buttonIcon;
        originalLabel = label.text;
        originalSize = label.fontSize;

        var icon = new GameObject("Loading spinner", typeof(RectTransform));
        spinner = (RectTransform)icon.transform;
        spinner.SetParent(transform, false);
        spinner.anchoredPosition = playIcon.rectTransform.anchoredPosition;
        spinner.sizeDelta = playIcon.rectTransform.sizeDelta;
        for (int i = 0; i < 10; i++)
        {
            var dot = new GameObject("Spinner segment", typeof(RectTransform), typeof(Image));
            dot.transform.SetParent(spinner, false);
            float angle = 2f * Mathf.PI * i / 10;
            var rect = (RectTransform)dot.transform;
            rect.anchoredPosition = 37f * new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            rect.sizeDelta = new Vector2(12f, 20f);
            rect.localRotation = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
            var image = dot.GetComponent<Image>();
            image.color = new Color(label.color.r, label.color.g, label.color.b, .15f + i * .085f);
            image.raycastTarget = false;
        }

        SetVisible(false);
    }

    public void SetVisible(bool visible)
    {
        elapsed = 0;
        label.text = visible ? "LOADING" : originalLabel;
        label.fontSize = visible ? 68 : originalSize;
        playIcon.enabled = !visible;
        spinner.gameObject.SetActive(visible);
        enabled = visible;
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        spinner.localRotation = Quaternion.Euler(0, 0, -elapsed * 300f);
        label.text = "LOADING" + new string('.', (int)(elapsed * 3f) % 4);
    }
}
