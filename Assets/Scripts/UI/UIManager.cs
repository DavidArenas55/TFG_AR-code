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
            }
            notificationTextObj.SetActive(false); // Nos aseguramos de que empiece apagado
        }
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
