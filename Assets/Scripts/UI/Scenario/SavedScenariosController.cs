using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;
using System.IO;

public class SavedScenariosController : MonoBehaviour
{
    private static readonly Color32 LocalAccent = new Color32(20, 102, 91, 255);
    private static readonly Color32 GpsAccent = new Color32(43, 82, 142, 255);
    private static readonly Color32 ErrorAccent = new Color32(136, 55, 55, 255);
    private static readonly Color32 CardBase = new Color32(250, 245, 234, 255);

    [Header("Scenario List")]
    public Transform content;
    public GameObject scenarioItemPrefab;
    public Button loadButton;
    public Button deleteButton;

    [Header("Window")]
    public GameObject savedScenariosWindow;
    public Button backButton;

    private string selectedScenarioName;
    private Button selectedButton;
    private Color selectedButtonNormalColor;
    internal FloatingNotifications Notifications { private get; set; }
    public event Action Closed;

    void Start()
    {
        loadButton.onClick.AddListener(OnLoadClicked);
        deleteButton.onClick.AddListener(OnDeleteClicked);
        backButton.onClick.AddListener(OnBackClicked);
    }
    public void Open()
    {
        ClearScenarioList();
        LoadScenarioList();
        savedScenariosWindow.SetActive(true);
    }
    public void LoadScenarioList()
    {
        var contentLayout = content.GetComponent<VerticalLayoutGroup>();
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.spacing = 12;

        var columns = new GameObject("Coordinate columns", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        columns.transform.SetParent(content, false);
        var columnsLayout = columns.GetComponent<HorizontalLayoutGroup>();
        columnsLayout.childAlignment = TextAnchor.UpperLeft;
        columnsLayout.childControlWidth = true;
        columnsLayout.childControlHeight = true;
        columnsLayout.childForceExpandWidth = true;
        columnsLayout.childForceExpandHeight = false;
        columnsLayout.spacing = 28;
        columnsLayout.padding = new RectOffset(12, 12, 8, 8);

        var font = scenarioItemPrefab.GetComponentInChildren<TMP_Text>().font;
        var local = CreateColumn(columns.transform, "Local", LocalAccent, font);
        var gps = CreateColumn(columns.transform, "GPS", GpsAccent, font);

        List<string> scenarioNames;
        try
        {
            scenarioNames = ScenarioPersistence.GetSavedScenarioNames();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Debug.LogError($"Could not list saved scenarios. {error.Message}");
            Notifications?.Show("Could not read the saved scenarios folder.", NotificationKind.Error);
            return;
        }

        scenarioNames.Sort(StringComparer.CurrentCultureIgnoreCase);
        foreach (string scenarioName in scenarioNames)
        {
            CustomScenarioSaveData data = ScenarioPersistence.LoadScenario(scenarioName);
            switch (data?.coordinateSystem)
            {
                case ConnectionConfig.CoordinateSystem.Local:
                    AddScenarioItem(local, scenarioName, scenarioName, LocalAccent);
                    break;
                case ConnectionConfig.CoordinateSystem.GPS:
                    AddScenarioItem(gps, scenarioName, scenarioName, GpsAccent);
                    break;
                default:
                    AddScenarioItem(content, scenarioName, $"Error de lectura · {scenarioName}", ErrorAccent);
                    break;
            }
        }

        if (local.childCount == 1)
            AddColumnLabel(local, "Sin escenarios", LocalAccent, font, 34, 64);
        if (gps.childCount == 1)
            AddColumnLabel(gps, "Sin escenarios", GpsAccent, font, 34, 64);
    }

    private static Transform CreateColumn(Transform parent, string title, Color accent, TMP_FontAsset font)
    {
        var column = new GameObject(title, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        column.transform.SetParent(parent, false);
        var size = column.GetComponent<LayoutElement>();
        size.minWidth = 0;
        size.preferredWidth = 0;
        size.flexibleWidth = 1;

        var layout = column.GetComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.spacing = 12;
        var heading = AddColumnLabel(column.transform, title, accent, font, 60, 84);
        heading.fontWeight = FontWeight.SemiBold;

        var rule = new GameObject("Heading rule", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        rule.transform.SetParent(column.transform, false);
        rule.GetComponent<LayoutElement>().preferredHeight = 4;
        var line = rule.GetComponent<Image>();
        line.color = accent;
        line.raycastTarget = false;
        return column.transform;
    }

    private static TMP_Text AddColumnLabel(Transform parent, string title, Color color,
        TMP_FontAsset font, float fontSize, float height)
    {
        var label = new GameObject(title, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        label.transform.SetParent(parent, false);
        label.GetComponent<LayoutElement>().preferredHeight = height;

        var text = label.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = title;
        text.color = color;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        return text;
    }

    private void AddScenarioItem(Transform parent, string scenarioName, string title, Color accent)
    {
        GameObject item = Instantiate(scenarioItemPrefab, parent);
        item.AddComponent<LayoutElement>().preferredHeight = 136;

        TMP_Text scenarioText = item.GetComponentInChildren<TMP_Text>();
        scenarioText.richText = false;
        scenarioText.overflowMode = TextOverflowModes.Ellipsis;
        scenarioText.alignment = TextAlignmentOptions.MidlineLeft;
        scenarioText.fontSize = 56;
        scenarioText.color = new Color32(26, 34, 44, 255);
        scenarioText.text = title;

        Button button = item.GetComponent<Button>();
        var colors = button.colors;
        colors.normalColor = Color.Lerp(CardBase, accent, 0.08f);
        colors.highlightedColor = Color.Lerp(CardBase, accent, 0.19f);
        colors.pressedColor = Color.Lerp(CardBase, accent, 0.5f);
        colors.selectedColor = Color.Lerp(CardBase, accent, 0.36f);
        button.colors = colors;
        button.onClick.AddListener(() => SelectScenario(scenarioName, button));
    }

    public void ClearScenarioList()
    {
        ClearSelection();
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }
    void SelectScenario(string scenarioName, Button button)
    {
        ClearSelection();
        selectedScenarioName = scenarioName;
        selectedButton = button;
        var colors = button.colors;
        selectedButtonNormalColor = colors.normalColor;
        colors.normalColor = colors.selectedColor;
        button.colors = colors;
    }
    void OnLoadClicked()
    {
        if (string.IsNullOrEmpty(selectedScenarioName))
        {
            Notifications?.Show("Select a scenario to load.", NotificationKind.Warning);
            return;
        }

        CustomScenarioSaveData data =
            ScenarioPersistence.LoadScenario(selectedScenarioName);

        if (data == null)
        {
            Notifications?.Show($"Could not load «{selectedScenarioName}». The file is missing or invalid.",
                NotificationKind.Error);
            return;
        }

        ConnectionConfig.CustomScenarioObjects = data.objects;
        ConnectionConfig.CustomCoordinateSystem = data.coordinateSystem;

        foreach (var obj in ConnectionConfig.CustomScenarioObjects)
        {
            Debug.Log($"CARGADO: id={obj.id}, type={obj.type}, circuitTarget={obj.circuitTarget}");
        }
        ConnectionConfig.CustomHasStopwatch = data.hasStopwatch;
        ConnectionConfig.CustomHasCountdown = data.hasCountdown;
        ConnectionConfig.CustomCountdownTime = data.countdownTime;

        ConnectionConfig.SelectedScenario = ConnectionConfig.Scenario.Custom;
        ConnectionConfig.CustomScenarioName = selectedScenarioName;

        Notifications?.Show($"Scenario loaded: {ConnectionConfig.CustomScenarioName}", NotificationKind.Success);
        OnBackClicked();
    }
    void OnDeleteClicked()
    {
        if (string.IsNullOrEmpty(selectedScenarioName))
        {
            Notifications?.Show("Select a scenario to delete.", NotificationKind.Warning);
            return;
        }

        string scenarioName = selectedScenarioName;
        bool deleted = ScenarioPersistence.DeleteScenario(scenarioName, out string error);

        if (deleted)
        {
            ClearScenarioList();
            LoadScenarioList();

            if (ConnectionConfig.CustomScenarioName == scenarioName)
            {
                ConnectionConfig.CustomScenarioName = "";
                ConnectionConfig.SelectedScenario = ConnectionConfig.Scenario.None;
                ConnectionConfig.CustomCoordinateSystem = ConnectionConfig.CoordinateSystem.GPS;
            }

            Notifications?.Show($"Scenario deleted: {scenarioName}", NotificationKind.Success);
        }
        else
        {
            Notifications?.Show(error, NotificationKind.Error);
        }
    }
    public void ClearSelection()
    {
        if (selectedButton != null)
        {
            var colors = selectedButton.colors;
            colors.normalColor = selectedButtonNormalColor;
            selectedButton.colors = colors;
        }

        selectedButton = null;
        selectedScenarioName = null;
    }
    void OnBackClicked()
    {
        ClearSelection();
        savedScenariosWindow.SetActive(false);
        Closed?.Invoke();
    }
}
