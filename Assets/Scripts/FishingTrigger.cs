using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Trigger zone for a fishing spot. Shows the "Press [E] to start fishing" prompt
/// while the player is inside and acts as the bridge between the FishingMinigame
/// events and the FishingRodHandler (rod pickup, camera orientation).
/// Attach to the trigger collider object.
/// </summary>
public class FishingTrigger : MonoBehaviour
{
    [Header("Minigame")]
    // The minigame this spot starts; auto-found in the scene if left empty
    [SerializeField] private FishingMinigame minigame;

    // Prompt panel shown while the player stands in the trigger area (auto-built if empty)
    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    // Handles rod pickup/return and turning to the water (auto-found in scene)
    [Header("Rod & Camera")]
    [Tooltip("Handles rod pickup and facing the water. Auto-found on this object if not assigned.")]
    [SerializeField] private FishingRodHandler rodHandler;

    private Text promptText;     // label inside the auto-built prompt panel (runtime only)
    private bool playerInside;   // true while the player is standing in the trigger
    private CoachBirdPrompt coachBird;  // bird speech bubble when available; promptPanel fallback otherwise

    public FishingMinigame Minigame => minigame;
    public bool PlayerInside => playerInside;

    /// <summary>
    /// Resolves unassigned references in this order: minigame (scene search),
    /// rod handler (this object, then any object in the scene), prompt panel
    /// (built at runtime if missing). Subscribes to the minigame's Started/Ended
    /// events to drive the rod and prompt.
    /// </summary>
    private void Start()
    {
        if (minigame == null)
        {
            minigame = FindAnyObjectByType<FishingMinigame>();
        }

        if (rodHandler == null)
        {
            rodHandler = GetComponent<FishingRodHandler>();
        }

        // The handler usually lives on the barrel object; search the whole scene
        if (rodHandler == null)
        {
            rodHandler = FindAnyObjectByType<FishingRodHandler>();
        }

        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.Ended += OnMinigameEnded;
        }

        if (promptPanel == null)
        {
            // Prefer the coach bird's speech bubble; fall back to a screen prompt
            coachBird = CoachBirdPrompt.FindInScene();
            if (coachBird != null)
            {
                coachBird.EnsureBuilt();
            }
            else
            {
                BuildDefaultPrompt();
            }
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

    /// <summary>
    /// Minigame start: hides the prompt, turns the player to face the water
    /// (FaceWater), and takes the rod out of the barrel (PickUp).
    /// </summary>
    private void OnMinigameStarted()
    {
        HidePrompt();

        if (rodHandler != null)
        {
            rodHandler.FaceWater();
            rodHandler.PickUp();
        }
    }

    /// <summary>
    /// Minigame end: returns the rod to the barrel (PutAway) and, if the player
    /// is still inside the trigger, shows the prompt again.
    /// </summary>
    private void OnMinigameEnded()
    {
        if (rodHandler != null)
        {
            rodHandler.PutAway();
        }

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
        GameObject canvasGo = new GameObject("FishingPromptUI");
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
        promptText.text = "Press [E] to start fishing";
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

    /// <summary>Shows the coach bubble (faded) or the fallback screen prompt while the minigame is idle.</summary>
    private void ShowPrompt()
    {
        if (minigame != null && minigame.IsPlaying) return;

        if (coachBird != null)
        {
            coachBird.Show();
        }
        else if (promptPanel != null)
        {
            promptPanel.SetActive(true);
        }
    }

    /// <summary>Hides the coach bubble (faded) or the fallback screen prompt.</summary>
    private void HidePrompt()
    {
        if (coachBird != null)
        {
            coachBird.Hide();
        }
        else if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }
    }

    /// <summary>Player entered the fishing spot: marks them inside, shows the prompt while the minigame is idle.</summary>
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        ShowPrompt();
    }

    /// <summary>
    /// Player left the fishing spot: hides the prompt and cancels an in-progress
    /// minigame. Walking away cancels the fishing session; the rod is put back in
    /// the barrel via the minigame's Ended event.
    /// </summary>
    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        HidePrompt();

        // Walking away cancels the fishing session; the rod is put back in the
        // barrel via the minigame's Ended event.
        if (minigame != null && minigame.IsPlaying)
        {
            minigame.CancelMinigame();
        }
    }
}