using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public sealed class RacePauseMenu : MonoBehaviour
{
    public static RacePauseMenu Active { get; private set; }
    public static bool IsPaused => Active && Active.open;
    bool open, leaving, previousAudio, previousVisible;
    float previousScale;
    CursorLockMode previousLock;
    R33Garage garage;
    GameObject overlay, previousSelection;
    UnityEngine.UI.Button resume;
    static readonly Color Cream = new(1f, .945f, .86f);
    static readonly Color Red = new(.82f, .075f, .20f);

    void Awake()
    {
        Active = this;
        garage = GetComponent<R33Race>().car.GetComponent<R33Garage>();
    }

    void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Toggle();
    }

    public void Toggle()
    {
        if (leaving || GameConfig.Online || (garage && garage.IsOpen)) return;
        if (open) { Resume(); return; }
        if (!overlay) CreateUI();
        previousScale = Time.timeScale;
        previousAudio = AudioListener.pause;
        previousVisible = Cursor.visible;
        previousLock = Cursor.lockState;
        previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        open = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        overlay.SetActive(true);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(resume.gameObject);
    }

    public void Resume()
    {
        if (!open) return;
        open = false;
        if (overlay) overlay.SetActive(false);
        Time.timeScale = previousScale;
        AudioListener.pause = previousAudio;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisible;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(previousSelection);
    }

    public void GoHome()
    {
        if (leaving) return;
        leaving = true;
        Resume();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadSceneAsync(GameConfig.HomeScene);
    }

    void OnDisable() => Resume();
    void OnDestroy()
    {
        Resume();
        if (overlay) Destroy(overlay);
        if (Active == this) Active = null;
    }

    static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static void Image(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = color;
        image.raycastTarget = raycast;
    }

    static void Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize,
        TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var label = Rect(text, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.color = Cream;
        label.alignment = alignment;
        label.raycastTarget = false;
    }

    UnityEngine.UI.Button Button(Transform parent, string text, float y, bool primary,
        UnityEngine.Events.UnityAction click)
    {
        var rect = Rect(text, parent, new Vector2(0, y), new Vector2(412, 48));
        Image(rect, Color.white, true);
        var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = rect.GetComponent<UnityEngine.UI.Image>();
        var colors = button.colors;
        colors.normalColor = primary ? Red : new Color(.17f, .15f, .2f);
        colors.highlightedColor = colors.selectedColor = new Color(.95f, .18f, .27f);
        colors.pressedColor = new Color(.60f, .04f, .12f);
        colors.fadeDuration = .1f;
        button.colors = colors;
        button.onClick.AddListener(click);
        Label(rect, text, Vector2.zero, rect.sizeDelta, 17, TextAlignmentOptions.Center);
        return button;
    }

    void CreateUI()
    {
        overlay = new GameObject("Pause menu", typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        var canvas = overlay.GetComponent<Canvas>();
        if (!EventSystem.current)
        {
            var input = new GameObject("Pause input", typeof(EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            input.transform.SetParent(overlay.transform, false);
            input.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
        }
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = overlay.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(840, 690);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
        var shade = Rect("Backdrop", overlay.transform, Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        Image(shade, new Color(.015f, .015f, .035f, .66f), true);
        var panel = Rect("Panel", overlay.transform, Vector2.zero, new Vector2(480, 350));
        Image(panel, new Color(.065f, .055f, .09f, .98f), true);
        var edge = Rect("Crimson edge", panel, new Vector2(-237.5f, 0), new Vector2(5, 350));
        Image(edge, Red, false);
        Label(panel, "MIDNIGHT RIDGE", new Vector2(0, 136), new Vector2(412, 26), 14);
        Label(panel, "PAUSED", new Vector2(0, 75), new Vector2(412, 50), 34);
        Label(panel, "ESC TO RESUME", new Vector2(0, 32), new Vector2(412, 26), 14);
        resume = Button(panel, "RESUME", -43, true, Resume);
        var home = Button(panel, "HOME", -107, false, GoHome);
        var navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit,
            selectOnDown = home, selectOnUp = home };
        resume.navigation = navigation;
        navigation.selectOnDown = navigation.selectOnUp = resume;
        home.navigation = navigation;
        overlay.SetActive(false);
    }
}
