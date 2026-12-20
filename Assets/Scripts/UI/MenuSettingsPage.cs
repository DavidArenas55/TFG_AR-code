using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class MenuSettingsPage
{
    private enum DiagnosticTarget { Current, Tello, GpsSimulation, GpsProduction }

    private readonly RectTransform canvas;
    private readonly Image panelStyle;
    private readonly Text textStyle;
    private readonly Button connectButton;
    private readonly GameObject connectionYes;
    private readonly GameObject connectionNo;
    private readonly Button openButton;
    private readonly Button backButton;
    private readonly Button testConnectionButton;
    private readonly Text connectionStatus;
    private readonly Dropdown diagnosticTarget;
    private readonly InputField diagnosticPort;
    private readonly InputField gamePort;
    private readonly RectTransform page;
    private readonly RectTransform frame;
    private readonly FloatingNotifications notifications;
    private readonly List<GameObject> previousMenuObjects = new List<GameObject>();
    public bool IsOpen => page.gameObject.activeSelf;

    public MenuSettingsPage(MenuController menu, Image background, Image frameStyle, Image panelStyle,
        Text textStyle, Sprite settingsGear, FloatingNotifications notifications)
    {
        canvas = (RectTransform)background.transform.parent;
        this.panelStyle = panelStyle;
        this.textStyle = textStyle;
        this.notifications = notifications;
        connectButton = menu.connectButton;
        connectionYes = menu.connectionYESImage;
        connectionNo = menu.connectionNOImage;
        gamePort = menu.comInputField;

        openButton = CreateButton(canvas, "SETTINGS", new Vector2(-1500f, -894f), new Vector2(700f, 175f));
        Text openLabel = openButton.GetComponentInChildren<Text>();
        openLabel.rectTransform.anchoredPosition = new Vector2(54f, 0f);
        openLabel.fontSize = 85;
        var icon = new GameObject("Settings gear", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(openButton.transform, false);
        Place((RectTransform)icon.transform, new Vector2(-236f, 0f), new Vector2(117f, 117f));
        var gear = icon.GetComponent<Image>();
        gear.sprite = settingsGear;
        gear.preserveAspect = true;
        gear.color = openLabel.color;
        gear.raycastTarget = false;
        openButton.onClick.AddListener(Open);

        Image pageBackground = Object.Instantiate(background, canvas, false);
        pageBackground.name = "Settings page";
        page = pageBackground.rectTransform;
        page.anchorMin = Vector2.zero;
        page.anchorMax = Vector2.one;
        page.offsetMin = Vector2.zero;
        page.offsetMax = Vector2.zero;
        page.gameObject.SetActive(false);

        Image frameImage = Object.Instantiate(frameStyle, page, false);
        frameImage.name = "Settings frame";
        frameImage.raycastTarget = false;
        frame = frameImage.rectTransform;
        frame.anchorMin = Vector2.zero;
        frame.anchorMax = Vector2.one;
        frame.offsetMin = new Vector2(65f, 65f);
        frame.offsetMax = new Vector2(-65f, -65f);
        CreateLabel(frame, "SETTINGS", new Vector2(-650f, 835f), new Vector2(2000f, 150f), 104, FontStyle.Bold);

        RectTransform connection = CreatePanel("Connection", 485f, 360f);
        CreateLabel(connection, "CONNECTION DIAGNOSTICS",
            new Vector2(-690f, 104f), new Vector2(1720f, 95f), 74, FontStyle.Bold);
        diagnosticTarget = Object.Instantiate(menu.droneFlowDropdown, connection, false);
        diagnosticTarget.name = "Diagnostic target";
        diagnosticTarget.onValueChanged = new Dropdown.DropdownEvent();
        diagnosticTarget.ClearOptions();
        diagnosticTarget.AddOptions(new List<string>
        {
            "Current setup", "Tello", "GPS · Simulation", "GPS · Production"
        });
        Place((RectTransform)diagnosticTarget.transform, new Vector2(-945f, -11f), new Vector2(1210f, 100f));
        diagnosticTarget.gameObject.SetActive(true);

        diagnosticPort = Object.Instantiate(gamePort, connection, false);
        diagnosticPort.name = "Diagnostic COM port";
        diagnosticPort.onValueChanged = new InputField.OnChangeEvent();
        diagnosticPort.onEndEdit = new InputField.EndEditEvent();
        Place((RectTransform)diagnosticPort.transform, new Vector2(-38f, -11f), new Vector2(490f, 100f));
        if (diagnosticPort.placeholder is Text placeholder)
            placeholder.text = "COM port";
        diagnosticTarget.onValueChanged.AddListener(_ => UpdateDiagnosticTarget());
        diagnosticPort.onValueChanged.AddListener(_ => ClearDiagnosticStatus());

        connectionStatus = CreateLabel(connection, "",
            new Vector2(-235f, -119f), new Vector2(2630f, 90f), 55);
        connectionStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
        connectionStatus.resizeTextForBestFit = true;
        connectionStatus.resizeTextMinSize = 34;
        connectionStatus.resizeTextMaxSize = 55;
        testConnectionButton = CreateButton(connection, "CONNECT", new Vector2(1100f, -11f), new Vector2(660f, 135f));
        testConnectionButton.onClick.AddListener(() =>
        {
            var (drone, mode) = GetDiagnosticTarget();
            menu.RunDiagnostic(drone, mode, diagnosticPort.text);
        });
        foreach (GameObject indicator in new[] { connectionYes, connectionNo })
        {
            var rect = (RectTransform)indicator.transform;
            rect.SetParent(connection, false);
            Place(rect, new Vector2(700f, -11f), rect.sizeDelta);
        }

        RectTransform controls = CreatePanel("Controls", 50f, 405f);
        CreateLabel(controls, "TELLO CONTROLS", new Vector2(-830f, 108f), new Vector2(1440f, 100f), 82, FontStyle.Bold);
        CreateLabel(controls, "Stick: move     Buttons 4 / 5: turn     Buttons 6 / 7: change height",
            new Vector2(-80f, -4f), new Vector2(2940f, 95f), 61);
        CreateLabel(controls, "Select: take off     Start: land",
            new Vector2(-80f, -108f), new Vector2(2940f, 95f), 61);

        RectTransform audio = CreatePanel("Audio", -386f, 360f);
        CreateLabel(audio, "AUDIO", new Vector2(-830f, 63f), new Vector2(1440f, 100f), 82, FontStyle.Bold);
        CreateLabel(audio, "Master volume", new Vector2(-830f, -56f), new Vector2(1440f, 100f), 61);
        CreateLabel(audio, "70%", new Vector2(1175f, -56f), new Vector2(220f, 100f), 61);
        CreateVolumePreview(audio);

        backButton = CreateButton(page, "BACK", new Vector2(-1500f, -894f), new Vector2(700f, 150f));
        backButton.onClick.AddListener(Close);
        SetConnectionAvailable(connectButton.interactable);
    }

    private void Open()
    {
        previousMenuObjects.Clear();
        foreach (Transform child in canvas)
        {
            if (child != page && child != notifications.transform && child.gameObject.activeSelf)
                previousMenuObjects.Add(child.gameObject);
        }

        foreach (GameObject child in previousMenuObjects)
            child.SetActive(false);

        page.gameObject.SetActive(true);
        diagnosticTarget.SetValueWithoutNotify((int)DiagnosticTarget.Current);
        diagnosticPort.SetTextWithoutNotify(gamePort.text);
        UpdateDiagnosticTarget();
        EventSystem.current?.SetSelectedGameObject(backButton.gameObject);
    }

    private void Close()
    {
        page.gameObject.SetActive(false);
        foreach (GameObject child in previousMenuObjects)
            child.SetActive(true);

        previousMenuObjects.Clear();
        EventSystem.current?.SetSelectedGameObject(openButton.gameObject);
    }

    public void SetEntryVisible(bool visible)
    {
        openButton.gameObject.SetActive(visible && !page.gameObject.activeSelf);
    }

    public void ShowDiagnosticStatus(string message, Color color, bool verified)
    {
        connectionStatus.text = message;
        connectionStatus.color = color;
        connectionYes.SetActive(verified);
        connectionNo.SetActive(!verified);
    }

    public void SetConnectionAvailable(bool available)
    {
        openButton.interactable = available;
        testConnectionButton.interactable = available;
        diagnosticTarget.interactable = available;
        diagnosticPort.interactable = available;
    }

    private void UpdateDiagnosticTarget()
    {
        var (drone, mode) = GetDiagnosticTarget();
        diagnosticPort.gameObject.SetActive(drone == ConnectionConfig.DroneType.GPS &&
                                            mode == ConnectionConfig.Mode.Production);
        ClearDiagnosticStatus();
    }

    private void ClearDiagnosticStatus()
    {
        ShowDiagnosticStatus("", textStyle.color, verified: false);
    }

    private (ConnectionConfig.DroneType drone, ConnectionConfig.Mode mode) GetDiagnosticTarget()
    {
        return (DiagnosticTarget)diagnosticTarget.value switch
        {
            DiagnosticTarget.Tello => (ConnectionConfig.DroneType.Tello, ConnectionConfig.Mode.Production),
            DiagnosticTarget.GpsSimulation => (ConnectionConfig.DroneType.GPS, ConnectionConfig.Mode.Simulation),
            DiagnosticTarget.GpsProduction => (ConnectionConfig.DroneType.GPS, ConnectionConfig.Mode.Production),
            _ => (ConnectionConfig.SelectedDrone, ConnectionConfig.SelectedMode)
        };
    }

    private RectTransform CreatePanel(string name, float y, float height)
    {
        Image panel = Object.Instantiate(panelStyle, frame, false);
        panel.name = name;
        panel.raycastTarget = false;
        Place(panel.rectTransform, new Vector2(0, y), new Vector2(3300f, height));
        return panel.rectTransform;
    }

    private Button CreateButton(RectTransform parent, string label, Vector2 position, Vector2 size)
    {
        Button button = Object.Instantiate(connectButton, parent, false);
        button.name = label;
        button.onClick = new Button.ButtonClickedEvent();
        button.interactable = true;
        Place((RectTransform)button.transform, position, size);
        Text caption = button.GetComponentInChildren<Text>(true);
        caption.text = label;
        caption.fontSize = 66;
        button.gameObject.SetActive(true);
        return button;
    }

    private Text CreateLabel(RectTransform parent, string value, Vector2 position, Vector2 size,
        int fontSize, FontStyle fontStyle = FontStyle.Normal)
    {
        Text label = Object.Instantiate(textStyle, parent, false);
        label.name = value;
        label.text = value;
        label.fontSize = fontSize;
        label.fontStyle = fontStyle;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        Place(label.rectTransform, position, size);
        return label;
    }

    private void CreateVolumePreview(RectTransform parent)
    {
        var track = new GameObject("Volume preview", typeof(RectTransform), typeof(Image));
        track.transform.SetParent(parent, false);
        Place((RectTransform)track.transform, new Vector2(390f, -56f), new Vector2(1220f, 32f));
        var trackImage = track.GetComponent<Image>();
        trackImage.color = new Color32(177, 175, 194, 255);
        trackImage.raycastTarget = false;

        var fill = new GameObject("Volume level", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(track.transform, false);
        var fillRect = (RectTransform)fill.transform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(.7f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        var fillImage = fill.GetComponent<Image>();
        fillImage.color = textStyle.color;
        fillImage.raycastTarget = false;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
