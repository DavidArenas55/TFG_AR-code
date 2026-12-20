using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    public GameObject notificationTextObj;
    [SerializeField] private Sprite flightNotificationPanel;
    private Text notificationTextComponent;
    private Coroutine currentNotificationCoroutine;
    private FloatingNotifications flightNotifications;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        if (notificationTextObj != null)
        {
            notificationTextComponent = notificationTextObj.GetComponent<Text>();
            var canvas = notificationTextObj.GetComponentInParent<Canvas>();
            if (canvas != null && notificationTextComponent != null)
            {
                flightNotifications = FloatingNotifications.Create(canvas.rootCanvas, flightNotificationPanel,
                    notificationTextComponent.font, new Color32(27, 38, 70, 255));

                if (ConnectionConfig.SelectedDrone == ConnectionConfig.DroneType.GPS &&
                    ConnectionConfig.SelectedMode == ConnectionConfig.Mode.Simulation)
                    CreateSimulationExit(canvas.transform, notificationTextComponent.font);
            }
            notificationTextObj.SetActive(false); // Nos aseguramos de que empiece apagado
        }
    }

    private void CreateSimulationExit(Transform canvas, Font font)
    {
        var scene = FindFirstObjectByType<SceneManagement>();
        if (scene == null)
            return;

        var exit = CreateExitButton(canvas, font, "Exit", new Vector2(108, 38), Vector2.zero);
        var exitRect = (RectTransform)exit.transform;
        var timer = FindFirstObjectByType<RaceTimer>();
        if (timer != null && timer.timerText != null &&
            timer.timerText.transform.parent is RectTransform clock && clock.parent == canvas)
        {
            const float clockGap = 20f;
            float clockLeft = clock.Find("ImageBorder") is RectTransform border
                ? border.localPosition.x + border.rect.xMin
                : clock.rect.xMin;
            exitRect.anchorMin = clock.anchorMin;
            exitRect.anchorMax = clock.anchorMax;
            exitRect.anchoredPosition = clock.anchoredPosition +
                new Vector2(clockLeft - clockGap - exitRect.rect.width / 2f, 0);
        }
        else
        {
            exitRect.anchorMin = exitRect.anchorMax = Vector2.one;
            exitRect.anchoredPosition = new Vector2(-74, -111);
        }

        Image overlay = CreateExitSurface(canvas, "Exit confirmation", new Color32(12, 19, 33, 125));
        overlay.rectTransform.anchorMin = Vector2.zero;
        overlay.rectTransform.anchorMax = Vector2.one;
        overlay.rectTransform.offsetMin = overlay.rectTransform.offsetMax = Vector2.zero;

        Image panel = CreateExitSurface(overlay.transform, "Confirmation panel", new Color32(255, 249, 235, 255));
        panel.sprite = flightNotificationPanel;
        panel.type = Image.Type.Sliced;
        panel.rectTransform.sizeDelta = new Vector2(520, 200);
        CreateExitLabel(panel.transform, font, "Exit this game?", 30, new Vector2(0, 57), new Vector2(470, 40));
        CreateExitLabel(panel.transform, font, "This run will be discarded.", 22,
            new Vector2(0, 13), new Vector2(470, 36));
        var cancel = CreateExitButton(panel.transform, font, "Keep playing", new Vector2(198, 50), new Vector2(-110, -55));
        var confirm = CreateExitButton(panel.transform, font, "Exit to menu", new Vector2(198, 50), new Vector2(110, -55));
        cancel.onClick.AddListener(() => overlay.gameObject.SetActive(false));
        confirm.onClick.AddListener(() =>
        {
            confirm.interactable = false;
            cancel.interactable = false;
            scene.AbandonSimulation();
        });
        exit.onClick.AddListener(() =>
        {
            overlay.transform.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
        });
        overlay.gameObject.SetActive(false);
    }

    private Button CreateExitButton(Transform parent, Font font, string caption, Vector2 size, Vector2 position)
    {
        Image surface = CreateExitSurface(parent, caption, new Color32(247, 239, 215, 255));
        surface.sprite = flightNotificationPanel;
        surface.type = Image.Type.Sliced;
        surface.rectTransform.sizeDelta = size;
        surface.rectTransform.anchoredPosition = position;
        var button = surface.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        CreateExitLabel(surface.transform, font, caption, 22, Vector2.zero, size);
        return button;
    }

    private static Image CreateExitSurface(Transform parent, string name, Color color)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        return image;
    }

    private static void CreateExitLabel(Transform parent, Font font, string caption, int size,
        Vector2 position, Vector2 bounds)
    {
        var label = new GameObject(caption, typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        label.font = font;
        label.text = caption;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(27, 38, 70, 255);
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = bounds;
        label.rectTransform.anchoredPosition = position;
    }

    public void ShowNotification(string message, float duration = 3f)
    {
        if (notificationTextObj == null || notificationTextComponent == null) return;

        // Si ya hay una notificación activa, detenemos esa corrutina para evitar conflictos
        if (currentNotificationCoroutine != null)
            StopCoroutine(currentNotificationCoroutine);

        currentNotificationCoroutine = StartCoroutine(ShowNotificationRoutine(message, duration));
    }

    private IEnumerator ShowNotificationRoutine(string message, float duration)
    {
        notificationTextObj.SetActive(true);
        notificationTextComponent.text = message;

        yield return new WaitForSeconds(duration);

        notificationTextComponent.text = "";
        notificationTextObj.SetActive(false);
    }

    internal void ShowFlightAlert(string message, NotificationKind kind)
    {
        flightNotifications?.Show(message, kind);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
