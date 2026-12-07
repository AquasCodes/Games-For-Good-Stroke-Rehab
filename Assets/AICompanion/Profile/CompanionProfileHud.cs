using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Gameplay HUD: a circular portrait of the player's saved companion in the top-right corner.
/// Clicking it toggles the companion between <see cref="CompanionPresence.PortraitOnly"/> (model hidden)
/// and <see cref="CompanionPresence.CompanionVisible"/> (model standing in front of the player).
/// Every gameplay scene starts in PortraitOnly because the HUD is created fresh on each scene load.
/// </summary>
public sealed class CompanionProfileHud : MonoBehaviour
{
    public enum CompanionPresence { PortraitOnly, CompanionVisible }

    const string ResourcePath = "CompanionProfileHud";
    static readonly string[] GameplayScenes = { "HubScene", "FishingMiniGameScene", "RockClimbingMinigameScene" };

    [Header("UI")]
    [SerializeField] Button portraitButton;
    [SerializeField] RawImage portraitImage;
    [SerializeField] TMP_Text actionLabel;

    [Header("Companion")]
    [SerializeField] GameObject companionPrefab;
    [SerializeField] Texture2D[] portraits;

    [Header("Placement (refined in a later step)")]
    [SerializeField] float distanceInFrontOfPlayer = 2f;

    [Header("Input")]
    [Tooltip("Toggles the companion without the mouse.")]
    [SerializeField] Key toggleKey = Key.C;
    [Tooltip("Hold to free the cursor so the portrait can be clicked while gameplay locks it.")]
    [SerializeField] Key cursorKey = Key.LeftAlt;

    GameObject companion;
    bool holdingCursor;

    public CompanionPresence Presence { get; private set; } = CompanionPresence.PortraitOnly;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Spawn(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Spawn(scene);

    static void Spawn(Scene scene)
    {
        if (Array.IndexOf(GameplayScenes, scene.name) < 0 || FindFirstObjectByType<CompanionProfileHud>() != null) return;
        var prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning("CompanionProfileHud prefab is missing from Resources. Run Tools > Companion > Build Profile HUD.");
            return;
        }
        SceneManager.MoveGameObjectToScene(Instantiate(prefab), scene);
    }

    void Awake()
    {
        portraitButton.onClick.AddListener(Toggle);
        RefreshPortrait();
        Refresh();
    }

    void OnDestroy()
    {
        ReleaseCursor();
        if (companion != null) Destroy(companion);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard[toggleKey].wasPressedThisFrame) Toggle();

        bool wantCursor = keyboard[cursorKey].isPressed;
        if (wantCursor && !holdingCursor)
        {
            holdingCursor = true;
            PlayerSessionControl.HoldControl(this, PlayerSessionControl.Control.Look | PlayerSessionControl.Control.Cursor);
        }
        else if (!wantCursor && holdingCursor)
            ReleaseCursor();
    }

    void ReleaseCursor()
    {
        if (!holdingCursor) return;
        holdingCursor = false;
        PlayerSessionControl.ReleaseControl(this, PlayerSessionControl.Control.Look | PlayerSessionControl.Control.Cursor);
    }

    public void Toggle() => SetPresence(Presence == CompanionPresence.PortraitOnly
        ? CompanionPresence.CompanionVisible : CompanionPresence.PortraitOnly);

    public void SetPresence(CompanionPresence presence)
    {
        Presence = presence;
        if (presence == CompanionPresence.CompanionVisible) ShowCompanion();
        else if (companion != null) companion.SetActive(false);
        Refresh();
    }

    void ShowCompanion()
    {
        if (companionPrefab == null) return;
        if (companion == null) companion = Instantiate(companionPrefab);
        Place(companion.transform);
        companion.SetActive(true);
    }

    // Simple placement: in front of the player, snapped to the ground. A later step makes this robust.
    void Place(Transform target)
    {
        var player = PlayerController.Instance;
        if (player == null) return;
        Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        Vector3 position = player.transform.position + forward * distanceInFrontOfPlayer;
        if (Physics.Raycast(position + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            position.y = hit.point.y;
        target.SetPositionAndRotation(position, Quaternion.LookRotation(-forward, Vector3.up));
    }

    void RefreshPortrait()
    {
        string id = CompanionCustomization.SelectedPortraitId;
        Texture2D match = Array.Find(portraits, texture => texture != null && texture.name == id);
        if (match == null) match = Array.Find(portraits, texture => texture != null);
        portraitImage.texture = match;
    }

    void Refresh()
    {
        actionLabel.text = Presence == CompanionPresence.PortraitOnly ? "Show companion" : "Hide companion";
    }
}
