using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.IO;
using System.Threading.Tasks;

public class MenuController : MonoBehaviour
{
    private bool isUpdatingToggles = false;

    [Header("UI")]
    public Toggle simulationToggle;
    public Toggle productionToggle;
    public Toggle telloToggle;
    [SerializeField] private Text droneSelectionTitle;
    [SerializeField] private Image droneIconStyle;
    private Toggle gpsDroneToggle;
    private Text simulationLabel;
    private Color simulationLabelColor;
    public InputField comInputField;
    public Text debugText;
    public Button connectButton; public Button playButton;

    [Header("Settings Style")]
    [SerializeField] private Image menuBackground;
    [SerializeField] private Image settingsFrameStyle;
    [SerializeField] private Image settingsPanelStyle;
    [SerializeField] private Text settingsTextStyle;
    [SerializeField] private Sprite settingsGear;

    [Header("Scenario Creator")]
    public Button CreateScenarioButton;
    public Button SavedSenariosButton;
    public TMP_InputField scenarioNameInputField;
    public Toggle ringToggle; public Toggle arcToggle; public Toggle cylinderToggle; public Toggle tunnelToggle; public Toggle squareToggle; public Toggle wallToggle;
    public Toggle HtakeoffToggle; public Toggle HlandToggle;
    public Toggle bigGem1Toggle; public Toggle bigGem2Toggle;
    public Toggle gem1Toggle; public Toggle gem2Toggle; public Toggle gem3Toggle; public Toggle gem4Toggle; public Toggle gem5Toggle; public Toggle gem6Toggle; public Toggle gem7Toggle; public Toggle gem8Toggle;
    public InputField latitudeInputField; public InputField longitudeInputField; public InputField altitudeInputField; public InputField headingInputField;
    public InputField diameterInputField;
    public InputField widthInputField; public InputField heightInputField;
    public Toggle clockwiseToggle; public Toggle counterclockwiseToggle;
    public Toggle scoreTargetToggle; public Toggle circuitTargetToggle; public Toggle endGameObjectToggle; public Toggle gemsRandomPositionToggle; public InputField numberOfGemsInputField;
    public Toggle stopwatchToggle; public Toggle countdownToggle; public InputField timeLimitInputField;
    public Toggle destroyShootToggle; public Toggle destroyCollideToggle;
    public Button addGameObjectButton;
    public Transform ScrollViewContent;
    public GameObject listItemPrefab;
    public Button removeGameObjectButton;
    public Text debugText2;
    public Button saveScenarioButton;
    public MapPositionSelector mapPositionSelector;
    public ScenarioCreatorWindowController scenarioCreatorWindowController;

    [Header("Saved Scenarios")]
    public TMP_Text selectedCustomScenarioText;
    public SavedScenariosController savedScenariosController;

    [Header("Place on Map")]
    public int id = 0;

    [Header("Scenarios")]
    public Toggle droneFlowToggle; public Dropdown droneFlowDropdown; public Toggle circuitToggle; public Toggle easyToggle; public Toggle hardToggle; public Toggle searchToggle;
    [SerializeField] private Image[] scenarioCardBackgrounds;
    [SerializeField] private Image[] scenarioCardPreviews;

    private static readonly ConnectionConfig.Scenario[] PresetScenarios =
    {
        ConnectionConfig.Scenario.DroneFlow,
        ConnectionConfig.Scenario.Circuit,
        ConnectionConfig.Scenario.Easy,
        ConnectionConfig.Scenario.Hard,
        ConnectionConfig.Scenario.Search
    };
    private Toggle[] presetToggles;
    private ScenarioCardHighlight[] presetHighlights;

    [Header("Connection Status")]
    public GameObject connectionYESImage; 
    public GameObject connectionNOImage;
    private MenuSettingsPage settingsPage;
    private FloatingNotifications notifications;
    private PlayLoadingIndicator playLoading;
    private bool connectionBusy;
    private GameObject selectedListItem = null;
    private int selectedItemId = -1;
    private Color normalColor = new Color(1f, 1f, 1f, 0f); // Transparente
    private Color selectedColor = new Color(0.7f, 0.7f, 1f, 0.5f); // Tono resaltado

    void Start()
    {
        comInputField.text = ConnectionConfig.ComPort;
        SetupDroneSelection();
        UpdateFlightSelectors();

        notifications = FloatingNotifications.Create(menuBackground.canvas, settingsPanelStyle.sprite,
            settingsTextStyle.font, settingsTextStyle.color);
        savedScenariosController.Notifications = notifications;
        scenarioCreatorWindowController.scenarioCreatorController.Notifications = notifications;
        playLoading = playButton.gameObject.AddComponent<PlayLoadingIndicator>();
        playLoading.Initialize(playButton.GetComponentInChildren<Text>(), playButton.transform.GetChild(0).GetComponent<Image>());
        settingsPage = new MenuSettingsPage(this, menuBackground, settingsFrameStyle, settingsPanelStyle,
            settingsTextStyle, settingsGear, notifications);

        simulationToggle.onValueChanged.AddListener(on => SelectFlightMode(on, ConnectionConfig.Mode.Simulation));
        productionToggle.onValueChanged.AddListener(on => SelectFlightMode(on, ConnectionConfig.Mode.Production));
        telloToggle.onValueChanged.AddListener(on => SelectDrone(on, ConnectionConfig.DroneType.Tello));
        gpsDroneToggle.onValueChanged.AddListener(on => SelectDrone(on, ConnectionConfig.DroneType.GPS));
        playButton.onClick.AddListener(OnPlayClicked);

        SetupPresetCards();
        droneFlowDropdown.SetValueWithoutNotify(ConnectionConfig.DroneFlowLevel);

        CreateScenarioButton.onClick.AddListener(OnCreateScenarioClicked);
        SavedSenariosButton.onClick.AddListener(onSavedScenariosClicked);

        if (scenarioCreatorWindowController != null)
            scenarioCreatorWindowController.Closed += OnScenarioCreatorClosed;

        if (savedScenariosController != null)
            savedScenariosController.Closed += ValidatePlay;

        InvalidateConnect();
        ValidatePlay();
    }
    private void SetupDroneSelection()
    {
        simulationLabel = simulationToggle.GetComponentInChildren<Text>();
        simulationLabelColor = simulationLabel.color;
        gpsDroneToggle = Instantiate(telloToggle, telloToggle.transform.parent, false);
        gpsDroneToggle.transform.SetSiblingIndex(telloToggle.transform.GetSiblingIndex() + 1);
        gpsDroneToggle.name = "GpsDroneToggle";
        gpsDroneToggle.onValueChanged = new Toggle.ToggleEvent();
        var rect = (RectTransform)gpsDroneToggle.transform;
        rect.anchoredPosition += new Vector2(0, 130f);

        Text label = gpsDroneToggle.GetComponentInChildren<Text>();
        label.text = "Dron GPS";
        label.rectTransform.sizeDelta += new Vector2(250f, 0);
        label.rectTransform.anchoredPosition += new Vector2(125f, 0);

        Image icon = Instantiate(droneIconStyle, droneSelectionTitle.transform, false);
        icon.name = "Drone selector icon";
        icon.color = new Color32(38, 38, 38, 255);
        icon.raycastTarget = false;
        var iconRect = icon.rectTransform;
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(1f, .5f);
        iconRect.sizeDelta = new Vector2(78f, 78f);
        iconRect.anchoredPosition = new Vector2(-32f, 18f);
    }

    private void SelectDrone(bool on, ConnectionConfig.DroneType drone)
    {
        if (on && drone != ConnectionConfig.SelectedDrone)
        {
            ConnectionConfig.SelectedDrone = drone;
            if (drone == ConnectionConfig.DroneType.Tello)
                ConnectionConfig.SelectedMode = ConnectionConfig.Mode.Production;

            InvalidateConnect();
        }

        UpdateFlightSelectors();
        ValidatePlay();
    }

    private void SelectFlightMode(bool on, ConnectionConfig.Mode mode)
    {
        if (on && ConnectionConfig.SelectedDrone == ConnectionConfig.DroneType.GPS &&
            mode != ConnectionConfig.SelectedMode)
        {
            ConnectionConfig.SelectedMode = mode;
            InvalidateConnect();
        }

        UpdateFlightSelectors();
        ValidatePlay();
    }

    private void UpdateFlightSelectors()
    {
        bool isTello = ConnectionConfig.SelectedDrone == ConnectionConfig.DroneType.Tello;
        if (isTello)
            ConnectionConfig.SelectedMode = ConnectionConfig.Mode.Production;

        bool isProduction = ConnectionConfig.SelectedMode == ConnectionConfig.Mode.Production;
        gpsDroneToggle.SetIsOnWithoutNotify(!isTello);
        telloToggle.SetIsOnWithoutNotify(isTello);
        simulationToggle.SetIsOnWithoutNotify(!isProduction);
        productionToggle.SetIsOnWithoutNotify(isProduction);
        simulationToggle.interactable = !connectionBusy && !isTello;
        simulationLabel.color = isTello ? (Color)new Color32(114, 116, 128, 255) : simulationLabelColor;
        productionToggle.interactable = !connectionBusy;
        gpsDroneToggle.interactable = !connectionBusy;
        telloToggle.interactable = !connectionBusy;
        comInputField.interactable = !connectionBusy && !isTello && isProduction;
    }

    void OnCreateScenarioClicked()
    {
        scenarioCreatorWindowController.Open();
        ValidatePlay();
    }
    private void OnScenarioCreatorClosed()
    {
        savedScenariosController.ClearSelection();
        ValidatePlay();
    }
    void onSavedScenariosClicked()
    {
        savedScenariosController.Open();
        ValidatePlay();
    }
    private void SetupPresetCards()
    {
        presetToggles = new[] { droneFlowToggle, circuitToggle, easyToggle, hardToggle, searchToggle };
        presetHighlights = new ScenarioCardHighlight[presetToggles.Length];
        for (int i = 0; i < presetToggles.Length; i++)
        {
            Toggle toggle = presetToggles[i];
            var scenario = PresetScenarios[i];
            toggle.onValueChanged.AddListener(selected =>
            {
                if (selected)
                    ConnectionConfig.SelectedScenario = scenario;

                ValidatePlay();
            });

            Image background = scenarioCardBackgrounds[i];
            Image preview = scenarioCardPreviews[i];
            RectTransform card = background.rectTransform;
            card.SetParent(preview.transform.parent, true);
            preview.rectTransform.SetParent(card, true);
            toggle.GetComponentInChildren<Text>().rectTransform.SetParent(card, true);

            // Conserva el Toggle y su evento, pero usa toda la tarjeta como área de clic.
            toggle.targetGraphic.gameObject.SetActive(false);
            toggle.graphic = null;
            var hitArea = toggle.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.canvasRenderer.cullTransparentMesh = false;
            toggle.targetGraphic = hitArea;
            toggle.transition = Selectable.Transition.None;
            SetCardBounds((RectTransform)toggle.transform, card, Vector2.zero, Vector2.one);

            var highlight = background.gameObject.AddComponent<ScenarioCardHighlight>();
            highlight.Initialize(toggle);
            presetHighlights[i] = highlight;
        }

        SetCardBounds((RectTransform)droneFlowDropdown.transform, scenarioCardBackgrounds[0].rectTransform,
            new Vector2(.08f, .79f), new Vector2(.92f, .95f));
    }

    private static void SetCardBounds(RectTransform control, RectTransform card, Vector2 min, Vector2 max)
    {
        control.SetParent(card, false);
        control.anchorMin = min;
        control.anchorMax = max;
        control.offsetMin = Vector2.zero;
        control.offsetMax = Vector2.zero;
    }

    private void UpdatePresetCards()
    {
        for (int i = 0; i < presetToggles.Length; i++)
        {
            bool selected = ConnectionConfig.SelectedScenario == PresetScenarios[i];
            presetToggles[i].SetIsOnWithoutNotify(selected);
            presetHighlights[i].Refresh();
        }

        droneFlowDropdown.gameObject.SetActive(ConnectionConfig.SelectedScenario == ConnectionConfig.Scenario.DroneFlow);
    }
    internal async void RunDiagnostic(ConnectionConfig.DroneType drone, ConnectionConfig.Mode mode, string port)
    {
        if (connectionBusy)
            return;

        SetConnectionBusy(true);
        settingsPage.ShowDiagnosticStatus("Checking connection…", new Color32(52, 59, 69, 255), verified: false);
        try
        {
            bool verified;
            string message;
            if (drone == ConnectionConfig.DroneType.Tello)
            {
                (verified, message) = await CheckTelloAsync();
            }
            else
            {
                verified = DroneConnectionManager.CheckLink(mode, port.Trim().ToUpperInvariant(), out string error);
                message = verified
                    ? (mode == ConnectionConfig.Mode.Production ? "COM port format verified." : "Simulator link verified.")
                    : error;
            }

            if (this != null && isActiveAndEnabled)
            {
                settingsPage.ShowDiagnosticStatus(message, verified ? (Color)new Color32(24, 107, 47, 255) : Color.red, verified);
                notifications.Show(message, verified ? NotificationKind.Success : NotificationKind.Error);
            }
        }
        finally
        {
            if (this != null && isActiveAndEnabled)
                SetConnectionBusy(false);
        }
    }

    async void OnPlayClicked()
    {
        if (connectionBusy || !CanStartGame())
            return;

        SetConnectionBusy(true);
        playLoading.SetVisible(true);
        bool loadingScene = false;
        try
        {
            InvalidateConnect();
            bool isTello = ConnectionConfig.SelectedDrone == ConnectionConfig.DroneType.Tello;
            bool verified;
            if (isTello)
            {
                SetConnectionStatus("Conectando con Tello…", new Color32(52, 59, 69, 255));
                var (telloVerified, message) = await CheckTelloAsync();
                if (this == null || !isActiveAndEnabled)
                    return;

                verified = telloVerified;
                if (!verified)
                    ShowPlayError(message);
            }
            else
            {
                verified = await VerifyGpsConnection();
            }
            if (this == null || !isActiveAndEnabled || !verified || !CanStartGame())
                return;

            if (!isTello)
            {
                var manager = DroneConnectionManager.Instance;
                bool connected = await manager.ConnectAsync();
                if (this == null || !isActiveAndEnabled)
                    return;
                if (!connected)
                {
                    Debug.LogError("CONNECT falló al iniciar la conexión real: " + manager.LastError);
                    ConnectionConfig.ConnectRequested = false;
                    ShowPlayError("Error connecting: " + manager.LastError);
                    return;
                }
            }

            if (ConnectionConfig.SelectedScenario == ConnectionConfig.Scenario.DroneFlow && droneFlowDropdown != null)
                ConnectionConfig.DroneFlowLevel = droneFlowDropdown.value;

            loadingScene = SceneManager.LoadSceneAsync("GameScene") != null;
            if (!loadingScene)
                ShowPlayError("Game scene could not be opened.");
        }
        catch (System.Exception error)
        {
            if (this != null && isActiveAndEnabled)
            {
                ShowPlayError("Error: " + error.Message);
                Debug.LogException(error, this);
            }
        }
        finally
        {
            if (this != null && isActiveAndEnabled && !loadingScene)
            {
                playLoading.SetVisible(false);
                SetConnectionBusy(false);
            }
        }
    }

    private async Task<bool> VerifyGpsConnection()
    {
        var manager = DroneConnectionManager.Instance;
        if (manager == null)
        {
            Debug.LogError("No existe DroneConnectionManager en la escena inicial.");
            ShowPlayError("Connection manager unavailable.");
            return false;
        }

        if (ConnectionConfig.SelectedMode == ConnectionConfig.Mode.Production)
            ConnectionConfig.ComPort = comInputField.text.Trim().ToUpperInvariant();

        bool verified = await manager.VerifyAsync(ConnectionConfig.SelectedMode, ConnectionConfig.ComPort);
        if (this == null || !isActiveAndEnabled)
            return false;

        if (!verified)
        {
            Debug.LogError("CONNECT falló: " + manager.LastError);
            ShowPlayError("Error: " + manager.LastError);
            return false;
        }

        ConnectionConfig.ConnectRequested = true;
        SetConnectionStatus("Connection verified.", new Color32(24, 107, 47, 255));
        return true;
    }

    private bool CanStartGame()
    {
        bool modeSelected = simulationToggle.isOn || productionToggle.isOn || telloToggle.isOn;
        var requiredDrone = GetRequiredScenarioDrone();
        return modeSelected && ConnectionConfig.SelectedScenario != ConnectionConfig.Scenario.None &&
            (!requiredDrone.HasValue || requiredDrone.Value == ConnectionConfig.SelectedDrone);
    }

    void ValidatePlay()
    {
        var requiredDrone = GetRequiredScenarioDrone();
        bool compatible = !requiredDrone.HasValue || requiredDrone.Value == ConnectionConfig.SelectedDrone;
        playButton.interactable = !connectionBusy && CanStartGame();
        UpdateSelectedCustomScenarioText(requiredDrone, compatible);
        UpdatePresetCards();
        bool scenarioWindowOpen = scenarioCreatorWindowController.createScenarioWindow.activeSelf ||
                                  savedScenariosController.savedScenariosWindow.activeSelf;
        if (!settingsPage.IsOpen)
            gpsDroneToggle.gameObject.SetActive(!scenarioWindowOpen);
        settingsPage.SetEntryVisible(!scenarioWindowOpen);
    }

    void InvalidateConnect()
    {
        ConnectionConfig.ConnectRequested = false;
        SetConnectionStatus("", new Color32(52, 59, 69, 255));
    }

    private void SetConnectionStatus(string message, Color color)
    {
        debugText.text = message;
        debugText.color = color;
    }

    private void ShowPlayError(string message)
    {
        debugText.text = "";
        notifications.Show(message, NotificationKind.Error);
    }

    private void SetConnectionBusy(bool busy)
    {
        connectionBusy = busy;
        connectButton.interactable = !busy;
        UpdateFlightSelectors();
        CreateScenarioButton.interactable = !busy;
        SavedSenariosButton.interactable = !busy;
        droneFlowDropdown.interactable = !busy;
        foreach (Toggle preset in presetToggles)
            preset.interactable = !busy;

        settingsPage.SetConnectionAvailable(!busy);
        ValidatePlay();
    }

    private static ConnectionConfig.DroneType? GetRequiredScenarioDrone()
    {
        if (ConnectionConfig.SelectedScenario != ConnectionConfig.Scenario.Custom)
            return null;

        return ConnectionConfig.CustomCoordinateSystem == ConnectionConfig.CoordinateSystem.GPS
            ? ConnectionConfig.DroneType.GPS
            : ConnectionConfig.DroneType.Tello;
    }

    void UpdateSelectedCustomScenarioText(ConnectionConfig.DroneType? requiredDrone, bool compatible)
    {
        if (selectedCustomScenarioText == null)
            return;

        if (requiredDrone.HasValue)
        {
            string droneName = requiredDrone.Value == ConnectionConfig.DroneType.Tello
                ? "Tello"
                : "Dron GPS";
            string status = compatible
                ? $"Compatible con {droneName}"
                : $"<color=#A61B1B>Selecciona {droneName} para jugar</color>";

            selectedCustomScenarioText.enableAutoSizing = true;
            selectedCustomScenarioText.text =
                $"Selected: {ConnectionConfig.CustomScenarioName}\n<size=65%>{status}</size>";
        }
        else
        {
            selectedCustomScenarioText.enableAutoSizing = false;
            selectedCustomScenarioText.text = "Selected: None";
        }
    }
    private System.Diagnostics.Process telloConnectionProcess;
    private async Task<(bool verified, string message)> CheckTelloAsync()
    {
        System.Diagnostics.Process process = null;

        try
        {
            string toolsPath = Path.GetFullPath(
                Path.Combine(Application.dataPath, "..", "Tools", "Tello"));

            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.Combine(toolsPath, ".venv", "Scripts", "python.exe"),
                Arguments = "-u connect_tello.py --unity",
                WorkingDirectory = toolsPath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            process = System.Diagnostics.Process.Start(startInfo);
            if (process == null)
                throw new System.InvalidOperationException("No se pudo iniciar Python.");

            telloConnectionProcess = process;
            string output = await ReadTelloConnectionAsync(process);

            if (this == null || telloConnectionProcess != process)
                return (false, "");

            string message = int.TryParse(output, out int battery)
                ? $"Tello conectado · Batería: {battery} %"
                : "Tello conectado";
            return (true, message);
        }
        catch (System.Exception error)
        {
            if (this == null ||
                (process != null && telloConnectionProcess != process))
                return (false, "");

            Debug.LogWarning($"Tello: {error.Message}");
            return (false, "No se pudo conectar con Tello.");
        }
        finally
        {
            if (telloConnectionProcess == process)
                telloConnectionProcess = null;

            process?.Dispose();
        }
    }
    private static async Task<string> ReadTelloConnectionAsync(
        System.Diagnostics.Process process)
    {
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();

        bool exited = await Task.Run(() => process.WaitForExit(30000));
        if (!exited)
        {
            process.StandardInput.Close();
            throw new System.TimeoutException("El Tello no respondió a tiempo.");
        }

        if (process.ExitCode != 0)
            throw new System.InvalidOperationException((await error).Trim());

        return (await output).Trim();
    }

    private void OnDisable()
    {
        var process = telloConnectionProcess;
        if (process == null)
            return;

        telloConnectionProcess = null;
        process.StandardInput.Close();
    }
}
