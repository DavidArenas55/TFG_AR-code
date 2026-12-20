using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MapPositionSelector : MonoBehaviour
{
    public event Action<double, double> PositionSelected;
    internal event Action<bool> VisibilityChanged;

    [Header("Map")]
    public Button placeOnMapButton;
    public GameObject mapPanel;
    public RectTransform mapRect;
    public RectTransform marker;
    public Button savePositionButton;
    [SerializeField] private RectTransform gpsPhoto;
    [SerializeField] private Sprite placedMarkerSprite;
    [SerializeField] private GameObject ringPrefab, arcPrefab, tunnelPrefab, squarePrefab;

    private static readonly Color PlacedColor = new Color32(38, 103, 199, 255);
    private readonly List<(RectTransform Point, string Label)> placedPoints = new();
    private readonly StringBuilder hoverLabels = new();
    private Text objectTooltip;
    private RectTransform localBoard;
    private RectTransform roomControls;
    private RectTransform grid;
    private RectTransform gridDecoration;
    private Quaternion gpsMarkerRotation;
    private bool localMode;
    private RectTransform ActiveMap => localMode ? grid : mapRect;
    // Left, right, forward and behind, measured from takeoff.
    private readonly float[] room = { 3, 3, 4, 2 };
    private float RoomWidth => room[0] + room[1];
    private float RoomDepth => room[2] + room[3];

    [Header("GPS corners")]
    // 4 esquinas del dronLab 
    public double latTopLeft = 41.2764282, lonTopLeft = 1.9882138;
    public double latTopRight = 41.2766189, lonTopRight = 1.9890228;
    public double latBottomRight = 41.2763519, lonBottomRight = 1.9891436;
    public double latBottomLeft = 41.2761573, lonBottomLeft = 1.9883241;

    private bool hasMapPoint = false;
    private double selectedLat;
    private double selectedLon;

    private void Start()
    {
        if (placeOnMapButton != null)
            placeOnMapButton.onClick.AddListener(OpenMap);

        if (savePositionButton != null)
        {
            savePositionButton.onClick.AddListener(SaveMapPosition);
            CreateBackButton();
        }

        if (mapPanel != null)
            mapPanel.SetActive(false);

        if (marker != null)
        {
            gpsMarkerRotation = marker.localRotation;
            marker.gameObject.SetActive(false);
        }

        if (mapRect != null)
            RegisterMapClick(mapRect.GetComponent<Image>());
    }

    private void OpenMap()
    {
        if (mapPanel != null && mapRect != null && marker != null)
        {
            localMode = ConnectionConfig.CustomCoordinateSystem == ConnectionConfig.CoordinateSystem.Local;
            ResetSelectedPoint();
            mapPanel.transform.SetAsLastSibling();
            mapPanel.SetActive(true);
            ConfigureMapView();
            VisibilityChanged?.Invoke(true);
        }
    }

    private void CloseMap()
    {
        if (objectTooltip != null)
            objectTooltip.transform.parent.gameObject.SetActive(false);
        if (mapPanel != null)
            mapPanel.SetActive(false);
        VisibilityChanged?.Invoke(false);
    }

    private void ConfigureMapView()
    {
        if (localBoard == null)
            CreateLocalView();

        if (gpsPhoto != null)
            gpsPhoto.gameObject.SetActive(!localMode);
        mapRect.gameObject.SetActive(!localMode);
        localBoard.gameObject.SetActive(localMode);
        marker.localRotation = localMode ? Quaternion.identity : gpsMarkerRotation;

        if (localMode)
        {
            if (grid == null)
                RefreshRoom();
            marker.SetParent(grid, false);
            RefreshPlacedPoints();
        }
        else
        {
            marker.SetParent(mapRect, false);
            RefreshPlacedPoints();
        }
    }

    private void CreateLocalView()
    {
        Color edge = new Color32(104, 115, 139, 255);
        AddMapBorder(gpsPhoto != null ? gpsPhoto : mapRect, edge, 6);

        Image backing = CreateGraphic("Local map background", mapPanel.transform, new Color32(237, 232, 220, 255));
        backing.transform.SetAsFirstSibling();
        localBoard = backing.rectTransform;
        localBoard.anchoredPosition = gpsPhoto != null ? gpsPhoto.anchoredPosition : mapRect.anchoredPosition;
        localBoard.sizeDelta = gpsPhoto != null ? gpsPhoto.rect.size : mapRect.rect.size;
        AddMapBorder(localBoard, edge, 6);

        Image sidebar = CreateGraphic("Room dimensions", localBoard, new Color32(247, 242, 231, 255));
        roomControls = sidebar.rectTransform;
        roomControls.anchorMin = Vector2.zero;
        roomControls.anchorMax = Vector2.up;
        roomControls.pivot = new Vector2(0, .5f);
        roomControls.sizeDelta = new Vector2(460, -12);
        roomControls.anchoredPosition = new Vector2(6, 0);
        CreateMapText(roomControls, "Room dimensions", new Vector2(0, 587), new Vector2(420, 72), 45);

        string[] labels = { "Left (m)", "Right (m)", "Forward (m)", "Behind (m)" };
        for (int i = 0; i < labels.Length; i++)
        {
            int dimension = i;
            float y = 410 - i * 258;
            CreateMapText(roomControls, labels[i], new Vector2(0, y + 63), new Vector2(410, 55), 42);
            Image surface = CreateGraphic(labels[i], roomControls, Color.white);
            surface.raycastTarget = true;
            surface.rectTransform.anchoredPosition = new Vector2(0, y - 10);
            surface.rectTransform.sizeDelta = new Vector2(270, 83);
            InputField input = surface.gameObject.AddComponent<InputField>();
            input.targetGraphic = surface;
            input.contentType = InputField.ContentType.Standard;
            input.textComponent = CreateMapText(surface.transform, "", Vector2.zero, new Vector2(250, 79), 47);
            input.text = room[i].ToString();
            input.onEndEdit.AddListener(value => SetRoomDimension(dimension, input, value));
        }
    }

    private void CreateBackButton()
    {
        Button back = Instantiate(savePositionButton, savePositionButton.transform.parent, false);
        back.name = "Back from map";
        back.onClick = new Button.ButtonClickedEvent();
        back.onClick.AddListener(CloseMap);
        back.GetComponentInChildren<Text>(true).text = "Back";

        var saveRect = (RectTransform)savePositionButton.transform;
        var backRect = (RectTransform)back.transform;
        float buttonOffset = gpsPhoto != null ? (gpsPhoto.rect.width - saveRect.rect.width) / 2f : 1000f;
        Vector2 savePosition = saveRect.anchoredPosition;
        saveRect.anchoredPosition = new Vector2(buttonOffset, savePosition.y);
        backRect.anchoredPosition = new Vector2(-buttonOffset, savePosition.y);
    }

    private void SetRoomDimension(int dimension, InputField input, string value)
    {
        if (float.TryParse(value, out float metres) && metres >= 0 && !float.IsInfinity(metres))
        {
            int opposite = dimension % 2 == 0 ? dimension + 1 : dimension - 1;
            float acrossOrigin = room[opposite];
            if (metres != room[dimension] && metres + acrossOrigin > 0 &&
                !float.IsInfinity(metres + acrossOrigin))
            {
                room[dimension] = metres;
                ResetSelectedPoint();
                RefreshRoom();
                RefreshPlacedPoints();
            }
        }
        input.SetTextWithoutNotify(room[dimension].ToString());
    }

    private void RefreshRoom()
    {
        if (grid == null)
        {
            Image gridSurface = CreateGraphic("Metre grid", localBoard, new Color32(255, 251, 240, 255));
            RegisterMapClick(gridSurface);
            grid = gridSurface.rectTransform;
            grid.SetAsFirstSibling();
        }
        if (gridDecoration != null)
        {
            gridDecoration.gameObject.SetActive(false);
            Destroy(gridDecoration.gameObject);
        }

        // Fit the room in the shared frame with the same scale on both axes.
        Vector2 available = localBoard.rect.size - new Vector2(roomControls.rect.width + 90, 100);
        Vector2 roomSize = new Vector2(RoomWidth, RoomDepth);
        Vector2 ratio = roomSize / Mathf.Max(roomSize.x, roomSize.y);
        float scale = Mathf.Min(available.x / ratio.x, available.y / ratio.y);

        grid.sizeDelta = ratio * scale;
        grid.anchoredPosition = new Vector2(roomControls.rect.width / 2f, 0);
        gridDecoration = new GameObject("Grid markings", typeof(RectTransform)).GetComponent<RectTransform>();
        gridDecoration.SetParent(grid, false);
        gridDecoration.SetAsFirstSibling();
        gridDecoration.anchorMin = Vector2.zero;
        gridDecoration.anchorMax = Vector2.one;
        gridDecoration.offsetMin = gridDecoration.offsetMax = Vector2.zero;
        Color lines = new Color32(203, 202, 195, 255);
        float originX = room[0] / RoomWidth;
        float originZ = room[3] / RoomDepth;
        float step = Mathf.Max(1f, Mathf.Ceil(Mathf.Max(RoomWidth, RoomDepth) / 24f));
        for (int i = -24; i <= 24; i++)
        {
            float u = originX + i * step / RoomWidth;
            float v = originZ + i * step / RoomDepth;
            if (u > 0 && u < 1)
                CreateLine(gridDecoration, new Vector2(u, 0), new Vector2(u, 1), new Vector2(2, 0), lines);
            if (v > 0 && v < 1)
                CreateLine(gridDecoration, new Vector2(0, v), new Vector2(1, v), new Vector2(0, 2), lines);
        }
        AddMapBorder(gridDecoration, new Color32(142, 149, 160, 255), 3);

        var origin = new GameObject("Takeoff", typeof(RectTransform)).GetComponent<RectTransform>();
        origin.SetParent(gridDecoration, false);
        origin.anchorMin = origin.anchorMax = new Vector2(originX, originZ);
        origin.sizeDelta = new Vector2(60, 60);
        origin.anchoredPosition = Vector2.zero;
        Color originColor = new Color32(26, 107, 89, 255);
        AddArrowLine(origin, new Vector2(0, -15), new Vector2(0, 29), originColor);
        AddArrowLine(origin, new Vector2(-12, 16), new Vector2(0, 29), originColor);
        AddArrowLine(origin, new Vector2(12, 16), new Vector2(0, 29), originColor);
        Text caption = CreateMapText(origin, "Takeoff (0, 0, 0)", new Vector2(0, -37), new Vector2(330, 45), 30);
        caption.color = originColor;

    }

    private void ResetSelectedPoint()
    {
        hasMapPoint = false;
        if (marker != null)
            marker.gameObject.SetActive(false);
    }

    private static void AddMapBorder(RectTransform parent, Color color, float thickness)
    {
        CreateLine(parent, Vector2.zero, Vector2.right, new Vector2(0, thickness), color);
        CreateLine(parent, Vector2.up, Vector2.one, new Vector2(0, thickness), color);
        CreateLine(parent, Vector2.zero, Vector2.up, new Vector2(thickness, 0), color);
        CreateLine(parent, Vector2.right, Vector2.one, new Vector2(thickness, 0), color);
    }

    private static void CreateLine(RectTransform parent, Vector2 min, Vector2 max, Vector2 size, Color color)
    {
        RectTransform line = CreateGraphic("Grid line", parent, color).rectTransform;
        line.anchorMin = min;
        line.anchorMax = max;
        line.sizeDelta = size;
        line.anchoredPosition = Vector2.zero;
    }

    private static Text CreateMapText(Transform parent, string caption, Vector2 position, Vector2 size, int fontSize)
    {
        var text = new GameObject(caption, typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = caption;
        text.color = new Color32(29, 42, 69, 255);
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.rectTransform.anchoredPosition = position;
        text.rectTransform.sizeDelta = size;
        return text;
    }

    private void Update()
    {
        if (mapPanel == null || !mapPanel.activeSelf || ActiveMap == null)
            return;

        Vector2 screenPos = Input.mousePosition;
        UpdateObjectTooltip(screenPos);
    }

    private void RegisterMapClick(Image surface)
    {
        surface.raycastTarget = true;
        var trigger = surface.gameObject.AddComponent<EventTrigger>();
        var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        click.callback.AddListener(data => SelectMapPoint((PointerEventData)data));
        trigger.triggers.Add(click);
    }

    private void SelectMapPoint(PointerEventData pointer)
    {
        if (pointer.button != PointerEventData.InputButton.Left)
            return;
        RectTransform surface = ActiveMap;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                surface, pointer.position, pointer.pressEventCamera, out Vector2 localPoint) ||
            !surface.rect.Contains(localPoint))
            return;

        Rect r = surface.rect;

        float u = Mathf.Clamp01(
            Mathf.InverseLerp(r.xMin, r.xMax, localPoint.x));

        float v = Mathf.Clamp01(
            Mathf.InverseLerp(r.yMin, r.yMax, localPoint.y));

        // Mover el marcador al punto clickado
        if (marker != null)
        {
            marker.gameObject.SetActive(true);
            marker.anchorMin = marker.anchorMax = new Vector2(u, v);
            marker.anchoredPosition = Vector2.zero;
        }

        if (localMode)
        {
            selectedLat = u * RoomWidth - room[0];
            selectedLon = v * RoomDepth - room[3];
            hasMapPoint = true;
            return;
        }

        // Interpolación bilineal de las 4 esquinas GPS
        selectedLat = BilinearMap(
            latBottomLeft,
            latBottomRight,
            latTopLeft,
            latTopRight,
            u,
            v);

        selectedLon = BilinearMap(
            lonBottomLeft,
            lonBottomRight,
            lonTopLeft,
            lonTopRight,
            u,
            v);

        hasMapPoint = true;
    }

    private void RefreshPlacedPoints()
    {
        foreach (var point in placedPoints)
            Destroy(point.Point.gameObject);
        placedPoints.Clear();

        if (mapRect == null || marker == null || placedMarkerSprite == null)
            return;

        foreach (var obj in ConnectionConfig.CustomScenarioObjects)
        {
            if (obj.gemsRandomPosition == true ||
                !TryProjectObject(obj, out Vector2 position) ||
                position.x < -.00001f || position.x > 1.00001f ||
                position.y < -.00001f || position.y > 1.00001f)
                continue;

            position = new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y));
            Image dot = CreateGraphic("Placed object", ActiveMap, PlacedColor);
            dot.sprite = placedMarkerSprite;
            RectTransform point = dot.rectTransform;
            point.anchorMin = point.anchorMax = position;
            point.anchoredPosition = Vector2.zero;
            point.sizeDelta = marker.rect.size;
            placedPoints.Add((point, $"#{obj.id} · {obj.type}"));
            AddDirectionArrow(point, obj, position);
        }
        marker.SetAsLastSibling();
    }

    private bool TryProjectObject(ScenarioObjectData obj, out Vector2 position)
    {
        if (!localMode)
            return TryProject(obj.latitude, obj.longitude, out position);

        position = new Vector2((obj.localX + room[0]) / RoomWidth, (obj.localZ + room[3]) / RoomDepth);
        return true;
    }

    // Invert the bilinear interpolation used when clicking the map.
    private bool TryProject(double latitude, double longitude, out Vector2 position)
    {
        double u = .5, v = .5;
        double latU = latBottomRight - latBottomLeft;
        double latV = latTopLeft - latBottomLeft;
        double latUV = latTopRight - latTopLeft - latU;
        double lonU = lonBottomRight - lonBottomLeft;
        double lonV = lonTopLeft - lonBottomLeft;
        double lonUV = lonTopRight - lonTopLeft - lonU;
        position = default;

        for (int i = 0; i < 10; i++)
        {
            double latError = latBottomLeft + latU * u + latV * v + latUV * u * v - latitude;
            double lonError = lonBottomLeft + lonU * u + lonV * v + lonUV * u * v - longitude;
            if (Math.Abs(latError) < 1e-10 && Math.Abs(lonError) < 1e-10)
            {
                position = new Vector2((float)u, (float)v);
                return true;
            }

            double a = latU + latUV * v, b = latV + latUV * u;
            double c = lonU + lonUV * v, d = lonV + lonUV * u;
            double determinant = a * d - b * c;
            if (Math.Abs(determinant) < 1e-16)
                return false;

            u -= (d * latError - b * lonError) / determinant;
            v -= (a * lonError - c * latError) / determinant;
        }
        return false;
    }

    private void AddDirectionArrow(RectTransform point, ScenarioObjectData obj, Vector2 position)
    {
        GameObject prefab = obj.type switch
        {
            "Ring" => ringPrefab,
            "Arc" => arcPrefab,
            "Tunnel" => tunnelPrefab,
            "Square" => squarePrefab,
            _ => null
        };
        if (prefab == null)
            return;

        var gate = prefab.GetComponentInChildren<GateTrigger>(true);
        if (gate == null || gate.directionReference == null)
            return;

        Vector3 relativeForward = prefab.transform.InverseTransformDirection(gate.directionReference.forward);
        Vector3 forward = CustomScenario.GateSpawnRotation(obj.type, (float)obj.heading) * relativeForward;
        Vector3 horizontal = new Vector3(forward.x, 0, forward.z).normalized;
        if (horizontal == Vector3.zero)
            return;

        Vector2 direction = new Vector2(horizontal.x, horizontal.z);
        if (!localMode)
        {
            var ahead = GPSCoordinateConverter.UnityToGPS(horizontal, obj.latitude, obj.longitude);
            if (!TryProject(ahead.latitude, ahead.longitude, out Vector2 projectedAhead))
                return;
            direction = Vector2.Scale(projectedAhead - position, mapRect.rect.size).normalized;
        }
        Vector2 start = direction * (point.rect.width * .45f);
        Vector2 tip = start + direction * 34f;
        Vector2 side = new Vector2(-direction.y, direction.x) * 10f;
        Vector2 neck = tip - direction * 12f;
        AddArrowLine(point, start, tip);
        AddArrowLine(point, neck + side, tip);
        AddArrowLine(point, neck - side, tip);
    }

    private static void AddArrowLine(RectTransform point, Vector2 from, Vector2 to, Color? color = null)
    {
        RectTransform line = CreateGraphic("Direction", point, color ?? PlacedColor).rectTransform;
        Vector2 delta = to - from;
        line.sizeDelta = new Vector2(delta.magnitude, 5f);
        line.anchoredPosition = (from + to) / 2f;
        line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    private void UpdateObjectTooltip(Vector2 screenPos)
    {
        hoverLabels.Clear();
        foreach (var point in placedPoints)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(point.Point, screenPos, null,
                    out Vector2 local) || local.sqrMagnitude > Mathf.Pow(point.Point.rect.width / 2f, 2))
                continue;

            if (hoverLabels.Length != 0)
                hoverLabels.AppendLine();
            hoverLabels.Append(point.Label);
        }

        if (hoverLabels.Length == 0)
        {
            if (objectTooltip != null)
                objectTooltip.transform.parent.gameObject.SetActive(false);
            return;
        }

        var parent = (RectTransform)mapPanel.transform;
        if (objectTooltip == null)
        {
            Image background = CreateGraphic("Map object tooltip", parent, new Color32(29, 42, 69, 245));
            var label = new GameObject("Label", typeof(Text));
            label.transform.SetParent(background.transform, false);
            objectTooltip = label.GetComponent<Text>();
            objectTooltip.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            objectTooltip.fontSize = 34;
            objectTooltip.color = Color.white;
            objectTooltip.alignment = TextAnchor.MiddleLeft;
            objectTooltip.raycastTarget = false;
            objectTooltip.horizontalOverflow = HorizontalWrapMode.Overflow;
            objectTooltip.rectTransform.anchorMin = Vector2.zero;
            objectTooltip.rectTransform.anchorMax = Vector2.one;
            objectTooltip.rectTransform.anchoredPosition = Vector2.zero;
            objectTooltip.rectTransform.sizeDelta = new Vector2(-28f, -16f);
        }

        string labels = hoverLabels.ToString();
        if (objectTooltip.text != labels)
            objectTooltip.text = labels;

        var panel = (RectTransform)objectTooltip.transform.parent;
        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
        panel.sizeDelta = new Vector2(objectTooltip.preferredWidth + 28f, objectTooltip.preferredHeight + 16f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, null, out Vector2 cursor);
        Vector2 half = panel.sizeDelta / 2f;
        panel.localPosition = new Vector2(
            Mathf.Clamp(cursor.x + half.x + 20f, parent.rect.xMin + half.x, parent.rect.xMax - half.x),
            Mathf.Clamp(cursor.y + half.y + 20f, parent.rect.yMin + half.y, parent.rect.yMax - half.y));
    }

    private static Image CreateGraphic(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private double BilinearMap(
        double bl,
        double br,
        double tl,
        double tr,
        float u,
        float v)
    {
        double bottom = bl + (br - bl) * u;
        double top = tl + (tr - tl) * u;

        return bottom + (top - bottom) * v;
    }

    private void SaveMapPosition()
    {
        if (!hasMapPoint)
        {
            Debug.LogWarning("No se ha seleccionado ninguna posición en el mapa.");
            return; // No cerramos para forzar a colocar un punto
        }

        PositionSelected?.Invoke(selectedLat, selectedLon);
        CloseMap();
    }
}
