using UnityEngine;
using UnityEngine.UI;

public class FishingTrigger : MonoBehaviour
{
    [Header("Minigame")]
    [SerializeField] private FishingMinigame minigame;

    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    [Header("Rod & Camera")]
    [Tooltip("Handles rod pickup and facing the water. Auto-found on this object if not assigned.")]
    [SerializeField] private FishingRodHandler rodHandler;

    private Text promptText;
    private bool playerInside;

    public FishingMinigame Minigame => minigame;
    public bool PlayerInside => playerInside;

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
            BuildDefaultPrompt();
        }
        else
        {
            promptPanel.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Started -= OnMinigameStarted;
            minigame.Ended -= OnMinigameEnded;
        }
    }

    private void OnMinigameStarted()
    {
        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }

        if (rodHandler != null)
        {
            rodHandler.FaceWater();
            rodHandler.PickUp();
        }
    }

    private void OnMinigameEnded()
    {
        if (rodHandler != null)
        {
            rodHandler.PutAway();
        }

        if (playerInside && promptPanel != null)
        {
            promptPanel.SetActive(true);
        }
    }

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
        rt.anchorMin = new Vector2(0.5f, 0.15f);
        rt.anchorMax = new Vector2(0.5f, 0.15f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(600f, 60f);

        promptPanel = canvasGo;
        canvasGo.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        if (promptPanel != null && (minigame == null || !minigame.IsPlaying))
        {
            promptPanel.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }

        // Walking away cancels the fishing session; the rod is put back in the
        // barrel via the minigame's Ended event.
        if (minigame != null && minigame.IsPlaying)
        {
            minigame.CancelMinigame();
        }
    }
}