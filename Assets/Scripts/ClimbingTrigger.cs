using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Trigger zone for the rock-climbing spot. Shows the "Press [E] to start climbing"
/// prompt while the player is inside and bridges the ClimbingMinigame events to
/// the scene (same pattern as FishingTrigger).
/// Attach to the trigger collider object.
/// </summary>
public class ClimbingTrigger : MonoBehaviour
{
    [Header("Minigame")]
    // The minigame this spot starts; auto-found in the scene if left empty
    [SerializeField] private ClimbingMinigame minigame;

    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    private Text promptText;     // label inside the auto-built prompt panel (runtime only)
    private bool playerInside;   // true while the player is standing in the trigger

    // Collider used to mark the climb start; ledges are generated above its top face
    public Collider ZoneCollider { get; private set; }

    public ClimbingMinigame Minigame => minigame;
    public bool PlayerInside => playerInside;

    /// <summary>
    /// Resolves unassigned references in this order: minigame (scene search),
    /// trigger collider (this object), prompt panel (built at runtime if missing).
    /// Subscribes to the minigame's Started/Ended events to drive the prompt.
    /// </summary>
    private void Start()
    {
        ZoneCollider = GetComponent<Collider>();

        if (minigame == null)
        {
            minigame = FindAnyObjectByType<ClimbingMinigame>();
        }

        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.Ended += OnMinigameEnded;
        }

        if (promptPanel == null)
        {
            BuildDefaultPrompt();
        }

        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }
        else
        {
            HidePrompt();
        }
    }

    /// <summary>Unsubscribes from the minigame events so no calls leak to destroyed objects.</summary>
    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Started -= OnMinigameStarted;
            minigame.Ended -= OnMinigameEnded;
        }
    }

    /// <summary>Minigame start: hides the prompt.</summary>
    private void OnMinigameStarted()
    {
        HidePrompt();
    }

    /// <summary>Minigame end: shows the prompt again if the player is still inside the trigger.</summary>
    private void OnMinigameEnded(bool reachedTop)
    {
        if (playerInside)
        {
            ShowPrompt();
        }
    }

    /// <summary>
    /// Builds the fallback prompt UI at runtime (screen-space canvas with a
    /// centered label) when no promptPanel is assigned in the Inspector.
    /// </summary>
    private void BuildDefaultPrompt()
    {
        GameObject canvasGo = new GameObject("ClimbingPromptUI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        GameObject textGo = new GameObject("PromptText");
        textGo.transform.SetParent(canvasGo.transform, false);
        promptText = textGo.AddComponent<Text>();
        promptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        promptText.fontSize = 28;
        promptText.alignment = TextAnchor.MiddleCenter;
        promptText.text = "Press [E] to start climbing";
        promptText.color = Color.white;

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = promptText.rectTransform;
        rt.anchorMin = new Vector2(0.78f, 0.15f);
        rt.anchorMax = new Vector2(0.78f, 0.15f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(600f, 60f);
        rt.anchoredPosition = Vector2.zero;

        promptPanel = canvasGo;
        canvasGo.SetActive(false);
    }

    /// <summary>Shows the fallback screen prompt while the minigame is idle.</summary>
    private void ShowPrompt()
    {
        if (minigame != null && minigame.IsPlaying) return;
        if (promptPanel != null) promptPanel.SetActive(true);
    }

    /// <summary>Hides the fallback screen prompt.</summary>
    private void HidePrompt()
    {
        if (promptPanel != null) promptPanel.SetActive(false);
    }

    /// <summary>Player entered the climbing spot: marks them inside, shows the prompt while the minigame is idle.</summary>
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        ShowPrompt();
    }

    /// <summary>Player left the climbing spot: hides the prompt and cancels an in-progress minigame.</summary>
    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        HidePrompt();

        if (minigame != null && minigame.IsPlaying)
        {
            minigame.CancelMinigame();
        }
    }
}