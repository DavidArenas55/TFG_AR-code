using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ScenarioCreatorController : MonoBehaviour
{
    [Header("Scenario Name")]
    public TMP_InputField scenarioNameInputField;

    [Header("Object Selection")]
    public Toggle ringToggle;
    public Toggle arcToggle;
    public Toggle cylinderToggle;
    public Toggle tunnelToggle;
    public Toggle squareToggle;
    public Toggle wallToggle;
    public Toggle HtakeoffToggle;
    public Toggle HlandToggle;
    [SerializeField] private Sprite objectCardSprite;

    [Header("Gem Selection")]
    public Toggle bigGem1Toggle;
    public Toggle bigGem2Toggle;
    public Toggle gem1Toggle;
    public Toggle gem2Toggle;
    public Toggle gem3Toggle;
    public Toggle gem4Toggle;
    public Toggle gem5Toggle;
    public Toggle gem6Toggle;
    public Toggle gem7Toggle;
    public Toggle gem8Toggle;

    [Header("Coordinate System")]
    public Toggle gpsToggle;
    public Toggle localToggle;

    [Header("Position")]
    public InputField latitudeInputField;
    public InputField longitudeInputField;
    public InputField altitudeInputField;
    public InputField headingInputField;

    [Header("Position Labels")]
    public Text latitudeLabel;
    public Text longitudeLabel;
    public Text altitudeLabel;

    [Header("Object Properties")]
    public InputField diameterInputField;
    public InputField widthInputField;
    public InputField heightInputField;
    public Toggle clockwiseToggle;
    public Toggle counterclockwiseToggle;

    [Header("Game Rules")]
    public Toggle scoreTargetToggle;
    public Toggle circuitTargetToggle;
    public Toggle endGameObjectToggle;
    public Toggle gemsRandomPositionToggle;
    public InputField numberOfGemsInputField;

    [Header("Timer")]
    public Toggle stopwatchToggle;
    public Toggle countdownToggle;
    public InputField timeLimitInputField;

    [Header("Destruction")]
    public Toggle destroyShootToggle;
    public Toggle destroyCollideToggle;

    [Header("Object List")]
    public Button addGameObjectButton;
    public Transform ScrollViewContent;
    public GameObject listItemPrefab;
    public Button removeGameObjectButton;

    [Header("Save")]
    public Button saveScenarioButton;

    [Header("References")]
    public MapPositionSelector mapPositionSelector;
    public ScenarioCreatorWindowController scenarioCreatorWindowController;

    private bool isUpdatingToggles = false;
    private Toggle[] objectCards;
    private Toggle[] gemCards;
    private readonly Dictionary<string, (Toggle Toggle, Sprite Preview)> cardsByType = new();
    private Button objectsTab;
    private Button gemsTab;
    private Button openInfoButton;
    private TooltipUI openTooltip;

    private GameObject selectedListItem = null;
    private int selectedItemId = -1;

    private Color normalColor = new Color(1f, 1f, 1f, 0f);
    private Color selectedColor = new Color(0.7f, 0.7f, 1f, 0.5f);

    private int id = 0;

    public event System.Action ScenarioSaved;
    internal FloatingNotifications Notifications { private get; set; }

    private void Start()
    {
        objectCards = new[] { ringToggle, arcToggle, cylinderToggle, tunnelToggle, squareToggle,
            wallToggle, HtakeoffToggle, HlandToggle };
        gemCards = new[] { bigGem1Toggle, bigGem2Toggle, gem1Toggle, gem2Toggle, gem3Toggle,
            gem4Toggle, gem5Toggle, gem6Toggle, gem7Toggle, gem8Toggle };
        System.Action[] objectActions = { OnRingSelected, () => OnStandardObstacleSelected(arcToggle),
            OnCylinderSelected, () => OnStandardObstacleSelected(tunnelToggle),
            () => OnStandardObstacleSelected(squareToggle), OnWallSelected, OnHTakeOffSelected, OnHLand };
        string[] objectTypes = { "Ring", "Arc", "Cylinder", "Tunnel", "Square", "Wall", "HTakeoff", "HLand" };
        TooltipUI sharedHelp = HlandToggle.GetComponentInChildren<TooltipUI>(true);
        for (int i = 0; i < objectCards.Length; i++)
            SetupObjectCard(objectCards[i], objectTypes[i], objectActions[i], i, sharedHelp);

        for (int i = 0; i < gemCards.Length; i++)
        {
            Toggle gem = gemCards[i];
            string type = i < 2 ? $"BigGem{i + 1}" : $"Gem{i - 1}";
            SetupObjectCard(gem, type, () => OnGemSelected(gem), i, sharedHelp, showName: false);
        }

        Text labelStyle = ringToggle.GetComponentInChildren<Text>(true);
        Transform galleryParent = ringToggle.transform.parent;
        objectsTab = CreateGalleryButton(galleryParent, labelStyle, "Objects", new Vector2(-780, 899),
            new Vector2(310, 93), 53);
        gemsTab = CreateGalleryButton(galleryParent, labelStyle, "Gems", new Vector2(-446, 899),
            new Vector2(310, 93), 53);
        objectsTab.onClick.AddListener(() => SelectGallery(showGems: false));
        gemsTab.onClick.AddListener(() => SelectGallery(showGems: true));
        SelectGallery(showGems: false);

        clockwiseToggle.onValueChanged.AddListener(OnClockwiseSelected);
        counterclockwiseToggle.onValueChanged.AddListener(OnCounterclockwiseSelected);

        destroyShootToggle.onValueChanged.AddListener(OnShootSelected);
        destroyCollideToggle.onValueChanged.AddListener(OnCollideSelected);

        endGameObjectToggle.onValueChanged.AddListener(OnEndGameObjectChanged);
        gemsRandomPositionToggle.onValueChanged.AddListener(OnGemsRandomPositionChanged);

        countdownToggle.onValueChanged.AddListener((val) =>
        {
            timeLimitInputField.interactable = val;
        });

        addGameObjectButton.onClick.AddListener(OnAddGameObjectClicked);
        removeGameObjectButton.onClick.AddListener(OnRemoveGameObjectClicked);
        saveScenarioButton.onClick.AddListener(OnSaveClicked);

        bool isLocal = UsesCartesianCoordinates;

        gpsToggle.SetIsOnWithoutNotify(!isLocal);
        localToggle.SetIsOnWithoutNotify(isLocal);

        gpsToggle.onValueChanged.AddListener(isOn =>
        {
            if (isOn)
            {
                SetCoordinateSystem(ConnectionConfig.CoordinateSystem.GPS);
            }
            else if (!localToggle.isOn)
            {
                gpsToggle.SetIsOnWithoutNotify(true);
            }
        });

        localToggle.onValueChanged.AddListener(isOn =>
        {
            if (isOn)
            {
                SetCoordinateSystem(ConnectionConfig.CoordinateSystem.Local);
            }
            else if (!gpsToggle.isOn)
            {
                localToggle.SetIsOnWithoutNotify(true);
            }
        });

        UpdateCoordinateLabels();

        if (mapPositionSelector != null)
        {
            mapPositionSelector.PositionSelected += OnPositionSelected;
            mapPositionSelector.VisibilityChanged += OnMapVisibilityChanged;
            if (mapPositionSelector.placeOnMapButton != null)
                mapPositionSelector.placeOnMapButton.onClick.AddListener(CloseObjectInfo);
        }

        InitInputsState();
    }

    private void SetupObjectCard(Toggle toggle, string type, System.Action onSelected, int index,
        TooltipUI sharedHelp, bool showName = true)
    {
        Image preview = System.Array.Find(toggle.GetComponentsInChildren<Image>(true),
            image => image.transform.parent == toggle.transform && image != toggle.targetGraphic);
        cardsByType.Add(type, (toggle, preview.sprite));
        Text label = toggle.GetComponentInChildren<Text>(true);
        var toggleRect = (RectTransform)toggle.transform;
        toggleRect.anchoredPosition = new Vector2(-1576f + index % 5 * 448f, 705f - index / 5 * 221f);
        preview.rectTransform.anchorMin = preview.rectTransform.anchorMax = new Vector2(.5f, .5f);
        preview.rectTransform.anchoredPosition = showName ? new Vector2(12f, 22f) : Vector2.zero;
        preview.rectTransform.sizeDelta = showName ? new Vector2(260f, 165f) : new Vector2(260f, 188f);
        preview.preserveAspect = true;

        var card = new GameObject("Object card", typeof(RectTransform), typeof(Image));
        var cardRect = (RectTransform)card.transform;
        cardRect.SetParent(toggle.transform, false);
        cardRect.SetAsFirstSibling();
        cardRect.anchoredPosition = Vector2.zero;
        cardRect.sizeDelta = new Vector2(402f, 210f);
        Image surface = card.GetComponent<Image>();
        surface.sprite = objectCardSprite;
        surface.type = Image.Type.Sliced;
        surface.color = new Color32(255, 251, 242, 235);

        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
        label.rectTransform.anchoredPosition = new Vector2(0, -80f);
        label.rectTransform.sizeDelta = new Vector2(382f, 42f);
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 24;
        label.resizeTextMaxSize = 38;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.enabled = showName;

        toggle.targetGraphic.gameObject.SetActive(false);
        toggle.graphic = null;
        toggle.targetGraphic = surface;
        toggle.transition = Selectable.Transition.None;
        var highlight = toggle.gameObject.AddComponent<ScenarioCardHighlight>();
        highlight.Initialize(toggle, surface);
        toggle.onValueChanged.AddListener(selected =>
        {
            CloseObjectInfo();
            if (selected)
                onSelected();
            else
                toggle.SetIsOnWithoutNotify(true);

            highlight.Refresh();
        });

        TooltipUI help = preview.GetComponent<TooltipUI>();
        if (help != null)
            help.enabled = false;

        Button info = CreateGalleryButton(toggle.transform, label, "i", new Vector2(-160f, 62f),
            new Vector2(66f, 66f), 44);
        info.name = "Object information";
        info.onClick.AddListener(() => ToggleObjectInfo(info, help != null ? help : sharedHelp,
            help == null ? "Marks the take-off point in the scenario." : null));
    }

    private Button CreateGalleryButton(Transform parent, Text style, string caption,
        Vector2 position, Vector2 size, int fontSize)
    {
        var item = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image surface = item.GetComponent<Image>();
        surface.sprite = objectCardSprite;
        surface.type = Image.Type.Sliced;
        var button = item.GetComponent<Button>();
        button.targetGraphic = surface;

        Text text = Instantiate(style, rect, false);
        text.enabled = true;
        text.text = caption;
        text.fontStyle = FontStyle.Bold;
        text.resizeTextForBestFit = false;
        text.fontSize = fontSize;
        text.raycastTarget = false;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        return button;
    }

    private void SelectGallery(bool showGems)
    {
        CloseObjectInfo();
        Toggle[] visible = showGems ? gemCards : objectCards;
        Toggle[] hidden = showGems ? objectCards : gemCards;
        if (System.Array.Exists(hidden, card => card.isOn))
            DeselectAllExcluding("None", null);

        foreach (Toggle card in hidden)
            card.gameObject.SetActive(false);
        foreach (Toggle card in visible)
            card.gameObject.SetActive(true);

        Color active = new Color32(215, 225, 251, 255);
        Color idle = new Color32(255, 251, 242, 235);
        objectsTab.image.color = showGems ? idle : active;
        gemsTab.image.color = showGems ? active : idle;
    }

    private void ToggleObjectInfo(Button button, TooltipUI tooltip, string message)
    {
        bool wasOpen = openInfoButton == button;
        CloseObjectInfo();
        if (wasOpen)
            return;

        openInfoButton = button;
        openTooltip = tooltip;
        tooltip.ShowAt((RectTransform)button.transform, message);
    }

    internal void CloseObjectInfo()
    {
        if (openTooltip != null)
            openTooltip.Hide();

        openTooltip = null;
        openInfoButton = null;
    }

    void InitInputsState()
    {
        DeselectAllExcluding("None", null);

        countdownToggle.SetIsOnWithoutNotify(false);
        countdownToggle.interactable = true;
        timeLimitInputField.interactable = countdownToggle.isOn;

        stopwatchToggle.SetIsOnWithoutNotify(false);
        stopwatchToggle.interactable = false;
    }
    void AddGameObjectToList(int id, string type, double latitude, double longitude, double altitude, double heading, float? diameter, int? width, int? height, string rotation, bool? scoreTarget, bool? circuitTarget, bool? endGameObject, bool? gemsRandomPosition, int? numberOfGems, bool? stopwatchObject, string destructionMethod)
    {
        bool isLocal = UsesCartesianCoordinates;

        ScenarioObjectData newObject = new ScenarioObjectData
        {
            id = id,
            type = type,
            latitude = isLocal ? 0 : latitude,
            longitude = isLocal ? 0 : longitude,
            altitude = isLocal ? 0 : altitude,
            localX = isLocal ? (float)latitude : 0f,
            localY = isLocal ? (float)altitude : 0f,
            localZ = isLocal ? (float)longitude : 0f,
            heading = heading,
            diameter = diameter,
            width = width,
            height = height,
            rotation = rotation,
            scoreTarget = scoreTarget,
            circuitTarget = circuitTarget,
            endGameObject = endGameObject,
            gemsRandomPosition = gemsRandomPosition,
            numberOfGems = numberOfGems,
            stopwatchObject = stopwatchObject,
            destructionMethod = destructionMethod
        };

        ConnectionConfig.CustomScenarioObjects.Add(newObject);
    }
    bool HasValidCoordinates()
    {
        // Verificación de comas (cultura español), bloqueando puntos de forma obligatoria
        string latStr = latitudeInputField.text;
        string lonStr = longitudeInputField.text;
        string altStr = altitudeInputField.text;
        string headStr = headingInputField.text;

        if (latStr.Contains(".") || lonStr.Contains(".") || altStr.Contains(".") || headStr.Contains("."))
        {
            Notifications?.Show("Error: Use coma ',' for decimals in coordinates, not points '.'.\nExample: 41,215", NotificationKind.Error);
            return false;
        }
        return true;
    }
    void OnAddGameObjectClicked()
    {
        string objectType = GetSelectedObjectType();

        if (objectType == "Unknown")
        {
            Notifications?.Show("Error: You must select a Game Object first.", NotificationKind.Error);
            return;
        }

        if (latitudeInputField.interactable && string.IsNullOrWhiteSpace(latitudeInputField.text))
        {
            Notifications?.Show("Error: The 'Latitude' field is obligatory.", NotificationKind.Error);
            return;
        }
        if (longitudeInputField.interactable && string.IsNullOrWhiteSpace(longitudeInputField.text))
        {
            Notifications?.Show("Error: The 'Longitude' field is obligatory.", NotificationKind.Error);
            return;
        }
        if (altitudeInputField.interactable && string.IsNullOrWhiteSpace(altitudeInputField.text))
        {
            Notifications?.Show("Error: The 'Altitude' field is obligatory.", NotificationKind.Error);
            return;
        }
        if (headingInputField.interactable && string.IsNullOrWhiteSpace(headingInputField.text))
        {
            Notifications?.Show("Error: The 'Heading' field is obligatory.", NotificationKind.Error);
            return;
        }

        // Comprobar campos opcionales específicos de ciertos objetos
        if (widthInputField.interactable && string.IsNullOrWhiteSpace(widthInputField.text))
        {
            Notifications?.Show("Error: The 'Width' field is obligatory for this object.", NotificationKind.Error);
            return;
        }
        if (heightInputField.interactable && string.IsNullOrWhiteSpace(heightInputField.text))
        {
            Notifications?.Show("Error: The 'Height' field is obligatory for this object.", NotificationKind.Error);
            return;
        }
        if (numberOfGemsInputField.interactable && string.IsNullOrWhiteSpace(numberOfGemsInputField.text))
        {
            Notifications?.Show("Error: Enter the number of gems.", NotificationKind.Error);
            return;
        }

        if (!HasValidCoordinates()) return;
        // Campos obligatorios / comunes
        double lat = 0, lon = 0, alt = 0, heading = 0;
        bool isLocal = UsesCartesianCoordinates;

        if (latitudeInputField.interactable)
        {
            if (!double.TryParse(latitudeInputField.text, out lat))
            {
                Notifications?.Show("Error: 'Latitude' contains letters o characters that are not valid.", NotificationKind.Error);
                return;
            }
            if (!isLocal && (lat < -90 || lat > 90))
            {
                Notifications?.Show("Error: 'Latitude' must be a value between -90 and 90.", NotificationKind.Error);
                return;
            }
        }

        if (longitudeInputField.interactable)
        {
            if (!double.TryParse(longitudeInputField.text, out lon))
            {
                Notifications?.Show("Error: 'Longitude' contains letters o characters that are not valid.", NotificationKind.Error);
                return;
            }
            if (!isLocal && (lon < -180 || lon > 180))
            {
                Notifications?.Show("Error: 'Longitude' must be a value between -180 and 180.", NotificationKind.Error);
                return;
            }
        }

        if (altitudeInputField.interactable)
        {
            if (!double.TryParse(altitudeInputField.text, out alt))
            {
                Notifications?.Show("Error: 'Altitude' contains letters o characters that are not valid.", NotificationKind.Error);
                return;
            }
            if (alt > 15)
            {
                Notifications?.Show("Error: 'Altitude'  cannot be more than 15 meters.", NotificationKind.Error);
                return;
            }
        }

        if (headingInputField.interactable)
        {
            if (!double.TryParse(headingInputField.text, out heading))
            {
                Notifications?.Show("Error: 'Heading' contains letters o characters that are not valid.", NotificationKind.Error);
                return;
            }
        }

        float? diameter = null;
        if (diameterInputField.interactable)
        {
            if (!float.TryParse(diameterInputField.text, out float d))
            {
                Notifications?.Show("Error: 'Diameter' must be a valid number.", NotificationKind.Error);
                return;
            }

            if (d <= 0)
            {
                Notifications?.Show("Error: 'Diameter' must be greater than 0.", NotificationKind.Error);
                return;
            }

            diameter = d;
        }

        int? width = null;
        if (widthInputField.interactable)
        {
            if (!int.TryParse(widthInputField.text, out int w))
            {
                Notifications?.Show("Error: 'Width' must be a valid integer number (no letters).", NotificationKind.Error);
                return;
            }
            width = w;
        }

        int? height = null;
        if (heightInputField.interactable)
        {
            if (!int.TryParse(heightInputField.text, out int h))
            {
                Notifications?.Show("Error: 'Height' must be a valid integer number (no letters).", NotificationKind.Error);
                return;
            }
            if (objectType == "Wall" && h > 15)
            {
                Notifications?.Show("Error: The 'Height' (wall's height) cannot be over 15 meters.", NotificationKind.Error);
                return;
            }
            height = h;
        }

        string rotation = null;
        if (clockwiseToggle.interactable || counterclockwiseToggle.interactable)
        {
            if (clockwiseToggle.isOn) rotation = "Clockwise";
            else if (counterclockwiseToggle.isOn) rotation = "Counterclockwise";
            else rotation = "None";
        }

        bool? isScoreTarget = scoreTargetToggle.interactable ? scoreTargetToggle.isOn : null;
        bool? isCircuitTarget = circuitTargetToggle.interactable ? circuitTargetToggle.isOn : null;
        bool? isEndGameObject = endGameObjectToggle.interactable ? endGameObjectToggle.isOn : null;
        bool? isGemsRandomPosition = gemsRandomPositionToggle.interactable ? gemsRandomPositionToggle.isOn : null;
        bool? isStopwatchObject = stopwatchToggle.isOn;

        int? numOfGems = null;
        if (numberOfGemsInputField.interactable)
        {
            if (!int.TryParse(numberOfGemsInputField.text, out int nGems))
            {
                Notifications?.Show("Error: The number of gems must be a numeric value.", NotificationKind.Error);
                return;
            }

            if (nGems > 50)
            {
                Notifications?.Show("Error: The maximum number of random gems is 50.", NotificationKind.Error);
                return;
            }
            numOfGems = nGems;
        }

        string destMethod = null;
        if (destroyShootToggle.interactable)
        {
            if (destroyShootToggle.isOn) destMethod = "Shoot";
            else if (destroyCollideToggle.isOn) destMethod = "Collide";
        }

        // ADVERTENCIA DE LÍMITE DE PAREDES PARA GEOFENCES
        if (objectType == "Wall")
        {
            int wallCount = 0;
            foreach (var obj in ConnectionConfig.CustomScenarioObjects)
            {
                if (obj.type == "Wall") wallCount++;
            }

            if (wallCount >= 15)
                Notifications?.Show("Limit of 15 geofences of walls exceeded.", NotificationKind.Warning);
        }

        AddGameObjectToList(id, objectType, lat, lon, alt, heading, diameter, width, height, rotation, isScoreTarget, isCircuitTarget, isEndGameObject, isGemsRandomPosition, numOfGems, isStopwatchObject, destMethod);

        RefreshListUI(); // Función que redibuja todo con sus IDs nuevos

        Debug.Log("Objeto agregado: " + objectType);
    }
    void RefreshListUI()
    {
        // 1. Limpiamos visualmente el panel 
        foreach (Transform child in ScrollViewContent)
        {
            Destroy(child.gameObject);
        }

        selectedListItem = null;
        selectedItemId = -1;

        // 2. Recreamos la interfaz basándonos en la lista de memoria
        for (int i = 0; i < ConnectionConfig.CustomScenarioObjects.Count; i++)
        {
            var obj = ConnectionConfig.CustomScenarioObjects[i];

            // FORZAMOS UN NUEVO ID SECUENCIAL
            obj.id = i;
            ConnectionConfig.CustomScenarioObjects[i] = obj; // Si 'ScenarioObjectData' es un struct, re-asignamos.

            GameObject listItem = Instantiate(listItemPrefab, ScrollViewContent);

            // Reconstruir el texto
            List<string> infoParts = new List<string> { $"ID: {obj.id}", $"{obj.type}" };

            if (obj.gemsRandomPosition != true)
            {
                if (UsesCartesianCoordinates)
                {
                    infoParts.Add($"Pos: ({obj.localX}, {obj.localY}, {obj.localZ})m");
                }
                else
                {
                    infoParts.Add($"GPS: ({obj.latitude}, {obj.longitude}, {obj.altitude}m)");
                }

                if (obj.heading != 0)
                    infoParts.Add($"Head: {obj.heading}º");
            }

            if (obj.diameter.HasValue)
            {
                infoParts.Add($"Diameter: {obj.diameter.Value}m");
            }

            if (obj.rotation != null && obj.rotation != "None") infoParts.Add($"Rot: {obj.rotation}");
            if (obj.width.HasValue) infoParts.Add($"W: {obj.width.Value}");
            if (obj.height.HasValue) infoParts.Add($"H: {obj.height.Value}");
            if (obj.scoreTarget == true) infoParts.Add("Score Target");
            if (obj.circuitTarget == true) infoParts.Add("Circuit Target");
            if (obj.endGameObject == true) infoParts.Add("End Game Obj");
            if (obj.gemsRandomPosition == true) infoParts.Add("Random Pos");
            if (obj.numberOfGems.HasValue) infoParts.Add($"Gems: {obj.numberOfGems.Value}");
            if (obj.destructionMethod != null) infoParts.Add($"Destroy: {obj.destructionMethod}");

            Text itemLabel = listItem.GetComponentInChildren<Text>();
            itemLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            itemLabel.text = string.Join(" | ", infoParts);

            var rowLayout = listItem.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(26, 26, 9, 9);
            rowLayout.spacing = 18f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;
            listItem.GetComponent<LayoutElement>().preferredHeight = -1;

            if (obj.type != null && cardsByType.TryGetValue(obj.type, out var card) && card.Preview != null)
            {
                var thumbnail = new GameObject("Object thumbnail", typeof(Image), typeof(LayoutElement));
                thumbnail.transform.SetParent(listItem.transform, false);
                thumbnail.transform.SetAsFirstSibling();
                Image image = thumbnail.GetComponent<Image>();
                image.sprite = card.Preview;
                image.preserveAspect = true;
                image.raycastTarget = false;
                LayoutElement size = thumbnail.GetComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = 72f;
                size.minHeight = size.preferredHeight = 64f;
            }

            // Preparar botón para selección
            int currentId = obj.id;
            Button itemButton = listItem.GetComponent<Button>();
            if (itemButton == null) itemButton = listItem.AddComponent<Button>();
            itemButton.transition = Selectable.Transition.None;
            itemButton.onClick.AddListener(() => OnListItemSelected(listItem, currentId));
        }

        // Actualizamos nuestra ID global sumando 1 al total
        id = ConnectionConfig.CustomScenarioObjects.Count;
    }
    void OnListItemSelected(GameObject item, int itemId)
    {
        // Limpiamos los colores de todos los elements antes de marcar el nuevo
        foreach (Transform child in ScrollViewContent)
        {
            Image img = child.GetComponent<Image>();
            if (img != null) img.color = normalColor;
        }

        selectedListItem = item;
        selectedItemId = itemId;

        // Pintamos el seleccionado
        Image selectedImg = item.GetComponent<Image>();
        if (selectedImg != null) selectedImg.color = selectedColor;
    }
    void OnRemoveGameObjectClicked()
    {
        if (selectedItemId == -1)
        {
            Notifications?.Show("Error: Click on an object of the list below to eliminate it first.", NotificationKind.Error);
            return;
        }

        // 1. Lo borramos de la memoria
        ConnectionConfig.CustomScenarioObjects.RemoveAll(obj => obj.id == selectedItemId);

        // 2. Volvemos a dibujar toda la interfaz gráfica desde 0 basándonos en la lista actualizada,
        // lo que automáticamente cerrará el hueco de los id lógicos
        RefreshListUI();

        Notifications?.Show("Object eliminated correctly.", NotificationKind.Success);
    }
    string GetSelectedObjectType()
    {
        foreach (var card in cardsByType)
            if (card.Value.Toggle.isOn)
                return card.Key;
        return "Unknown";
    }
    void OnSaveClicked()
    {
        string scenarioName = scenarioNameInputField.text;

        if (string.IsNullOrWhiteSpace(scenarioName))
        {
            Notifications?.Show("Error: The 'Scenario Name' field is obligatory.", NotificationKind.Error);
            return;
        }

        // Calcular las reglas del nuevo escenario sin modificar
        // todavía la configuración del escenario seleccionado.
        bool hasStopwatch = false;

        foreach (var obj in ConnectionConfig.CustomScenarioObjects)
        {
            if (obj.stopwatchObject == true)
            {
                hasStopwatch = true;
                break;
            }
        }

        bool hasCountdown = countdownToggle.isOn;
        float countdownTime = 0f;
        bool usedDefaultCountdown = false;

        if (hasCountdown)
        {
            if (float.TryParse(timeLimitInputField.text, out float t) && t > 0)
            {
                countdownTime = t * 60f;
            }
            else
            {
                countdownTime = 360f;
                usedDefaultCountdown = true;
            }
        }

        // Primero intentar guardar el escenario.
        bool saved = ScenarioPersistence.SaveScenario(
            scenarioName,
            ConnectionConfig.CustomScenarioObjects,
            hasStopwatch,
            hasCountdown,
            countdownTime,
            ConnectionConfig.CustomCoordinateSystem,
            out string saveError
        );

        if (!saved)
        {
            Notifications?.Show(saveError, NotificationKind.Error);
            return;
        }

        // Solo después de guardar correctamente,
        // establecer el nuevo escenario como seleccionado.
        ConnectionConfig.CustomScenarioName = scenarioName;
        ConnectionConfig.SelectedScenario = ConnectionConfig.Scenario.Custom;
        ConnectionConfig.CustomHasStopwatch = hasStopwatch;
        ConnectionConfig.CustomHasCountdown = hasCountdown;
        ConnectionConfig.CustomCountdownTime = countdownTime;

        // Confirmar la creación sin recuperar el escenario anterior.
        scenarioCreatorWindowController.ConfirmSaved();

        if (usedDefaultCountdown)
            Notifications?.Show($"Scenario saved: {scenarioName}. Invalid countdown. Using 6 minutes.",
                NotificationKind.Warning);
        else
            Notifications?.Show($"Scenario saved: {scenarioName}", NotificationKind.Success);
        ScenarioSaved?.Invoke();
    }
    void DeselectAllExcluding(string groupType, Toggle activeToggle)
    {
        // Prevenir bucle infinito provocado por isOn = false
        if (isUpdatingToggles) return;
        isUpdatingToggles = true;

        Toggle[] allObjectToggles = new Toggle[] {
            ringToggle, arcToggle, tunnelToggle, squareToggle, cylinderToggle, wallToggle,
            HtakeoffToggle, HlandToggle, bigGem1Toggle, bigGem2Toggle, gem1Toggle, gem2Toggle,
            gem3Toggle, gem4Toggle, gem5Toggle, gem6Toggle, gem7Toggle, gem8Toggle
        };

        // Apagar todos menos el activo
        foreach (Toggle t in allObjectToggles)
        {
            if (t != activeToggle)
            {
                t.SetIsOnWithoutNotify(false);
            }

            t.GetComponent<ScenarioCardHighlight>().Refresh();
        }

        // Estabilizamos configuraciones base de Input y Setup Toggles
        widthInputField.interactable = false; heightInputField.interactable = false; diameterInputField.interactable = false;
        clockwiseToggle.interactable = false; clockwiseToggle.isOn = false; counterclockwiseToggle.interactable = false; counterclockwiseToggle.isOn = false;
        scoreTargetToggle.interactable = false; scoreTargetToggle.isOn = false;
        endGameObjectToggle.interactable = false; endGameObjectToggle.isOn = false;
        gemsRandomPositionToggle.interactable = false; gemsRandomPositionToggle.isOn = false; numberOfGemsInputField.interactable = false;
        destroyShootToggle.interactable = false; destroyShootToggle.isOn = false; destroyCollideToggle.interactable = false; destroyCollideToggle.isOn = false;
        circuitTargetToggle.isOn = false;

        // Si no hay ninguno activo, deshabilitamos las coordenadas también. 
        // Si hay uno activo, las habilitamos por defecto (se modificarán luego si es necesario)
        bool EnableCoords = (activeToggle != null);
        latitudeInputField.interactable = EnableCoords;
        longitudeInputField.interactable = EnableCoords;
        altitudeInputField.interactable = EnableCoords;
        headingInputField.interactable = EnableCoords;

        circuitTargetToggle.interactable = EnableCoords;

        // Aplicar configuraciones especiales según el grupo SOLO SI HAY ALGO ACTIVO
        if (activeToggle != null)
        {
            switch (groupType)
            {
                case "Standard":
                    // Setup básico + Permitir habilitar End Game Object
                    endGameObjectToggle.interactable = true;
                    break;

                case "Ring":
                    diameterInputField.interactable = true;
                    endGameObjectToggle.interactable = true;
                    break;

                case "Cylinder":
                    clockwiseToggle.interactable = true;
                    counterclockwiseToggle.interactable = true;
                    counterclockwiseToggle.isOn = true;
                    clockwiseToggle.isOn = false;
                    endGameObjectToggle.interactable = true;
                    break;

                case "HLand":
                    endGameObjectToggle.interactable = true;
                    endGameObjectToggle.isOn = true;
                    endGameObjectToggle.interactable = false; // Forzado a true
                    break;

                case "Wall":
                    widthInputField.interactable = true;
                    heightInputField.interactable = true;
                    circuitTargetToggle.interactable = false;
                    circuitTargetToggle.isOn = false;
                    break;

                case "Gem":
                    scoreTargetToggle.interactable = true;
                    endGameObjectToggle.interactable = true;
                    gemsRandomPositionToggle.interactable = true;

                    destroyShootToggle.interactable = true;
                    destroyCollideToggle.interactable = true;
                    destroyShootToggle.isOn = true; // Por defecto
                    break;
            }
        }

        // Liberar el seguro para que el siguiente clic funcione
        isUpdatingToggles = false;
    }
    void OnStandardObstacleSelected(Toggle caller)
    {
        DeselectAllExcluding("Standard", caller);
    }
    void OnRingSelected()
    {
        DeselectAllExcluding("Ring", ringToggle);
    }
    void OnCylinderSelected()
    {
        DeselectAllExcluding("Cylinder", cylinderToggle);

        clockwiseToggle.interactable = true; counterclockwiseToggle.interactable = true;
        counterclockwiseToggle.isOn = true; clockwiseToggle.isOn = false;
    }
    void OnClockwiseSelected(bool on)
    {
        if (!clockwiseToggle.interactable) return; // Ignorar si están deshabilitados

        if (on)
        {
            counterclockwiseToggle.isOn = false;
        }
        else if (!counterclockwiseToggle.isOn)
        {
            clockwiseToggle.isOn = true;
        }
    }
    void OnCounterclockwiseSelected(bool on)
    {
        if (!counterclockwiseToggle.interactable) return; // Ignorar si están deshabilitados

        if (on)
        {
            clockwiseToggle.isOn = false;
        }
        else if (!clockwiseToggle.isOn)
        {
            counterclockwiseToggle.isOn = true;
        }
    }
    void OnHTakeOffSelected()
    {
        DeselectAllExcluding("HTakeoff", HtakeoffToggle);
    }
    void OnHLand()
    {
        DeselectAllExcluding("HLand", HlandToggle);

        endGameObjectToggle.interactable = true;
        endGameObjectToggle.isOn = true;
        endGameObjectToggle.interactable = false;
    }
    void OnWallSelected()
    {
        DeselectAllExcluding("Wall", wallToggle);
        widthInputField.interactable = true; heightInputField.interactable = true;
        circuitTargetToggle.interactable = false; circuitTargetToggle.isOn = false;
    }
    void OnGemSelected(Toggle caller)
    {
        DeselectAllExcluding("Gem", caller);
        scoreTargetToggle.interactable = true;
        endGameObjectToggle.interactable = true;
        gemsRandomPositionToggle.interactable = true;
        destroyShootToggle.interactable = true;
        destroyCollideToggle.interactable = true;
        destroyShootToggle.isOn = true;
    }
    void OnGemsRandomPositionChanged(bool on)
    {
        numberOfGemsInputField.interactable = on;
        latitudeInputField.interactable = !on;
        longitudeInputField.interactable = !on;
        altitudeInputField.interactable = !on;
        headingInputField.interactable = !on;

        if (on)
        {
            endGameObjectToggle.isOn = false;
            endGameObjectToggle.interactable = false;

            circuitTargetToggle.isOn = false;
            circuitTargetToggle.interactable = false;

            // Reevaluar OnEndGameChanged al cambiar isOn a false
            OnEndGameObjectChanged(false);
        }
        else
        {
            endGameObjectToggle.interactable = true;
            circuitTargetToggle.interactable = true;
        }
    }
    void OnEndGameObjectChanged(bool on)
    {
        // El stopwatch estará encendido siempre que endGameObject lo esté y esté bloqueado temporalmente.
        if (on)
        {
            stopwatchToggle.isOn = true;
            stopwatchToggle.interactable = false; // Sólo informativo
        }
        else
        {
            stopwatchToggle.isOn = false;
            stopwatchToggle.interactable = false; // Por defecto apagado e inalterable si no es fin
        }
    }
    void OnShootSelected(bool on)
    {
        if (!destroyShootToggle.interactable) return;
        if (on) destroyCollideToggle.isOn = false;
        else if (!destroyCollideToggle.isOn) destroyShootToggle.isOn = true;
    }
    void OnCollideSelected(bool on)
    {
        if (!destroyCollideToggle.interactable) return;
        if (on) destroyShootToggle.isOn = false;
        else if (!destroyShootToggle.isOn) destroyCollideToggle.isOn = true;
    }
    private void OnMapVisibilityChanged(bool visible)
    {
        objectsTab.gameObject.SetActive(!visible);
        gemsTab.gameObject.SetActive(!visible);
    }

    private void OnPositionSelected(double latitude, double longitude)
    {
        string format = UsesCartesianCoordinates ? "0.00" : "F8";
        latitudeInputField.text = latitude.ToString(format);
        longitudeInputField.text = longitude.ToString(format);
    }
    private static bool UsesCartesianCoordinates =>
        ConnectionConfig.CustomCoordinateSystem == ConnectionConfig.CoordinateSystem.Local;

    void UpdateCoordinateLabels()
    {
        bool isLocal = UsesCartesianCoordinates;
        latitudeLabel.text = isLocal ? "X (m):" : "Latitude:";
        longitudeLabel.text = isLocal ? "Z (m):" : "Longitude:";
        altitudeLabel.text = isLocal ? "Y (m):" : "Altitude (m):";

    }
    void SetCoordinateSystem(ConnectionConfig.CoordinateSystem system)
    {
        // No permitir cambiar de sistema si ya existen objetos.
        if (ConnectionConfig.CustomScenarioObjects.Count > 0)
        {
            gpsToggle.SetIsOnWithoutNotify(
                ConnectionConfig.CustomCoordinateSystem ==
                ConnectionConfig.CoordinateSystem.GPS);

            localToggle.SetIsOnWithoutNotify(UsesCartesianCoordinates);

            Notifications?.Show("You cannot change the coordinate system after adding objects.", NotificationKind.Error);

            return;
        }

        ConnectionConfig.CustomCoordinateSystem = system;

        gpsToggle.SetIsOnWithoutNotify(
            system == ConnectionConfig.CoordinateSystem.GPS);

        localToggle.SetIsOnWithoutNotify(UsesCartesianCoordinates);

        UpdateCoordinateLabels();

        latitudeInputField.text = "";
        longitudeInputField.text = "";
        altitudeInputField.text = "";

    }
    public void ResetCreator()
    {
        if (objectsTab != null)
            SelectGallery(showGems: false);

        // Limpiar el formulario.
        scenarioNameInputField.text = "";

        latitudeInputField.text = "";
        longitudeInputField.text = "";
        altitudeInputField.text = "";
        headingInputField.text = "";

        diameterInputField.text = "";
        widthInputField.text = "";
        heightInputField.text = "";
        numberOfGemsInputField.text = "";
        timeLimitInputField.text = "";


        // Restablecer los controles.
        InitInputsState();
        RefreshListUI();

        gpsToggle.SetIsOnWithoutNotify(!UsesCartesianCoordinates);
        localToggle.SetIsOnWithoutNotify(UsesCartesianCoordinates);
        UpdateCoordinateLabels();
    }
}
