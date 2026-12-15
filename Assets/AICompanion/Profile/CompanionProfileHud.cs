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
    // AvatarTest is the sandbox for checking the companion; it is not in the build.
    static readonly string[] GameplayScenes = { "HubScene", "FishingMiniGameScene", "RockClimbingMinigameScene", "AvatarTest" };

    [Header("UI")]
    [SerializeField] Button portraitButton;
    [SerializeField] RawImage portraitImage;
    [SerializeField] TMP_Text actionLabel;
    [Tooltip("The green ring around the portrait, shown while the companion is out in 3D.")]
    [SerializeField] GameObject activeOutline;
    [Tooltip("Show the green ring while the companion is out.")]
    [SerializeField] bool showActiveOutline = true;
    [Tooltip("The key hint under the portrait is hidden for now.")]
    [SerializeField] bool showActionLabel = false;

    [Header("Companion")]
    [SerializeField] GameObject companionPrefab;
    [SerializeField] Texture2D[] portraits;

    [Header("Placement")]
    [Tooltip("Preferred distance in front of the player; shrinks if the spot is blocked.")]
    [SerializeField] float distanceInFrontOfPlayer = 3f;

    // The gameplay cursor is hidden, so the companion is toggled with a key instead of a click.
    const Key ToggleKey = Key.H;
    // The pencil on the portrait; opens the customization screen over the paused game.
    const Key EditKey = Key.P;
    // Pick Talk or Text on the companion's start screen. 1-4 already pick ledges in the climbing minigame.
    const Key TalkKey = Key.Digit9;
    const Key TextKey = Key.Digit0;
    const string CustomizationScene = "CustomizationScene";
    const PlayerSessionControl.Control EditHolds =
        PlayerSessionControl.Control.Movement | PlayerSessionControl.Control.Look | PlayerSessionControl.Control.Cursor;
    // While choosing Talk or Text the mouse points at the cards, so it cannot also turn the view. Walking stays on.
    const PlayerSessionControl.Control ChooserHolds =
        PlayerSessionControl.Control.Look | PlayerSessionControl.Control.Cursor;

    const float MinDistance = 1f;
    const float DistanceStep = .25f;
    const float SideDistance = 1f;
    const float StepHeight = .5f;
    const float MinGroundNormalY = .7f;
    const float CompanionHeight = 1.2f;
    const float CompanionRadius = .3f;
    static readonly float[] SideAngles = { 0f, 25f, -25f, 50f, -50f };
    static readonly RaycastHit[] rayBuffer = new RaycastHit[32];
    static readonly Collider[] overlapBuffer = new Collider[32];

    GameObject companion;
    AvatarBrain brain;
    bool brainShowsUI;
    PauseMenu pauseMenu;
    // Its own owner, so closing the customization screen does not also give back the chooser's mouse.
    readonly object chooserOwner = new object();
    bool holdingChooser;
    float timeScaleBeforeEdit = 1f;

    /// <summary>True while the customization screen is open over the game.</summary>
    public static bool IsEditing { get; private set; }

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
        RefreshPortrait();
        Refresh();
    }

    void OnDestroy()
    {
        if (IsEditing) EndEdit();
        HoldChooser(false);
        if (companion != null) Destroy(companion);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && !IsEditing)
        {
            if (keyboard[ToggleKey].wasPressedThisFrame) Toggle();
            if (keyboard[EditKey].wasPressedThisFrame) OpenEditor();
        }
        UpdateChooser(keyboard);
    }

    // The mouse is shown only while the companion waits for a Talk or Text choice.
    void UpdateChooser(Keyboard keyboard)
    {
        if (pauseMenu == null) pauseMenu = FindAnyObjectByType<PauseMenu>();
        bool covered = IsEditing || (pauseMenu != null && pauseMenu.IsPaused);
        // The companion's screen draws over every menu and reads clicks itself, so hide it under one.
        if (brain != null) brain.showUI = brainShowsUI && !covered;

        bool choosing = brain != null && brainShowsUI && brain.Choosing;
        if (choosing && !covered && keyboard != null)
        {
            if (keyboard[TalkKey].wasPressedThisFrame || keyboard[Key.Numpad9].wasPressedThisFrame)
                brain.ChooseMode(AvatarBrain.ChatMode.Talk);
            else if (keyboard[TextKey].wasPressedThisFrame || keyboard[Key.Numpad0].wasPressedThisFrame)
                brain.ChooseMode(AvatarBrain.ChatMode.Text);
            choosing = brain.Choosing;
        }
        HoldChooser(choosing);
    }

    void HoldChooser(bool hold)
    {
        if (hold == holdingChooser) return;
        holdingChooser = hold;
        if (hold) PlayerSessionControl.HoldControl(chooserOwner, ChooserHolds);
        else PlayerSessionControl.ReleaseControl(chooserOwner, ChooserHolds);
    }

    // Edit flow: freeze the game, show CustomizationScene on top of it, then come back to the same state.
    // Sounds good! saves the choices; Back discards them. Neither reloads the game or recalibrates.
    public void OpenEditor()
    {
        if (IsEditing || !Application.CanStreamedLevelBeLoaded(CustomizationScene)) return;
        IsEditing = true;
        timeScaleBeforeEdit = Time.timeScale;
        Time.timeScale = 0f;
        PlayerSessionControl.HoldControl(this, EditHolds);
        CompanionCustomizationScreen.EditFinished = OnEditFinished;
        SceneManager.LoadSceneAsync(CustomizationScene, LoadSceneMode.Additive);
    }

    void OnEditFinished(bool saved)
    {
        EndEdit();
        if (!saved) return;
        RefreshPortrait();
        // Rebuild the companion so it picks up the new choices.
        if (companion != null) Destroy(companion);
        companion = null;
        if (Presence == CompanionPresence.CompanionVisible) ShowCompanion();
    }

    void EndEdit()
    {
        IsEditing = false;
        CompanionCustomizationScreen.EditFinished = null;
        Time.timeScale = timeScaleBeforeEdit;
        PlayerSessionControl.ReleaseControl(this, EditHolds);
        PlayerSessionControl.SyncLook();
    }

    public void Toggle() => SetPresence(Presence == CompanionPresence.PortraitOnly
        ? CompanionPresence.CompanionVisible : CompanionPresence.PortraitOnly);

    public void SetPresence(CompanionPresence presence)
    {
        Presence = presence;
        if (presence == CompanionPresence.CompanionVisible) ShowCompanion();
        else if (companion != null)
        {
            // Showing it again starts from the Talk or Text choice; this is also how to switch between them.
            if (brain != null) brain.ReturnToChooser();
            companion.SetActive(false);
        }
        Refresh();
    }

    void ShowCompanion()
    {
        if (companionPrefab == null) return;
        if (companion == null)
        {
            companion = Instantiate(companionPrefab);
            brain = companion.GetComponentInChildren<AvatarBrain>(true);
            brainShowsUI = brain != null && brain.showUI;
            MatchOutlineToTalkButton();
        }
        companion.SetActive(false); // so its own colliders never block its placement
        Place(companion.transform);
        companion.SetActive(true);
    }

    // Finds a spot in front of the player on the same walkable surface, with a clear line to it and room to
    // stand, and puts the companion's feet (the prefab origin) on the ground there. Tries the preferred
    // distance straight ahead first, then closer and slightly to the sides; as a last resort stands beside
    // the player.
    void Place(Transform target)
    {
        var player = PlayerController.Instance;
        if (player == null) return;

        Collider[] own = player.GetComponentsInChildren<Collider>();
        float feetY = player.TryGetComponent(out CharacterController body) ? body.bounds.min.y : player.transform.position.y;
        Vector3 origin = player.transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;

        Vector3 spot = default;
        bool found = false;
        for (float distance = distanceInFrontOfPlayer; distance >= MinDistance && !found; distance -= DistanceStep)
        {
            foreach (float angle in SideAngles)
            {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                if (TryStandingSpot(origin, feetY, direction, distance, own, out spot)) { found = true; break; }
            }
        }
        if (!found)
        {
            Vector3 beside = Vector3.Cross(Vector3.up, forward);
            if (!TryStandingSpot(origin, feetY, beside, SideDistance, own, out spot) &&
                !TryStandingSpot(origin, feetY, -beside, SideDistance, own, out spot))
                spot = new Vector3(origin.x, feetY, origin.z) + beside * SideDistance;
        }

        Vector3 toPlayer = Vector3.ProjectOnPlane(origin - spot, Vector3.up);
        target.SetPositionAndRotation(spot, toPlayer.sqrMagnitude > .0001f
            ? Quaternion.LookRotation(toPlayer, Vector3.up) : Quaternion.LookRotation(-forward, Vector3.up));
    }

    bool TryStandingSpot(Vector3 origin, float feetY, Vector3 direction, float distance, Collider[] own, out Vector3 spot)
    {
        spot = default;
        Vector3 flat = new Vector3(origin.x, 0, origin.z) + direction * distance;

        // Same surface: ground found from just above the player's step height, close to the player's feet,
        // and not too steep. This rejects ledges, drops and walls.
        Vector3 top = new Vector3(flat.x, feetY + StepHeight, flat.z);
        if (!FirstHit(top, Vector3.down, StepHeight + StepHeight + .2f, own, out RaycastHit ground)) return false;
        if (Mathf.Abs(ground.point.y - feetY) > StepHeight || ground.normal.y < MinGroundNormalY) return false;

        // Nothing solid between the player's chest and the companion's chest.
        Vector3 from = new Vector3(origin.x, feetY + 1f, origin.z);
        Vector3 to = new Vector3(flat.x, ground.point.y + 1f, flat.z);
        if (FirstHit(from, to - from, Vector3.Distance(from, to), own, out _)) return false;

        // Room to stand.
        Vector3 bottom = ground.point + Vector3.up * (CompanionRadius + .1f);
        Vector3 capTop = ground.point + Vector3.up * (CompanionHeight - CompanionRadius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, capTop, CompanionRadius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Array.IndexOf(own, overlapBuffer[i]) < 0) return false;

        spot = ground.point;
        return true;
    }

    // Nearest solid hit along the ray, ignoring triggers and the player's own colliders.
    static bool FirstHit(Vector3 origin, Vector3 direction, float distance, Collider[] ignore, out RaycastHit best)
    {
        best = default;
        int count = Physics.RaycastNonAlloc(origin, direction.normalized, rayBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        bool any = false;
        for (int i = 0; i < count; i++)
        {
            if (Array.IndexOf(ignore, rayBuffer[i].collider) >= 0 || rayBuffer[i].distance >= nearest) continue;
            nearest = rayBuffer[i].distance;
            best = rayBuffer[i];
            any = true;
        }
        return any;
    }

    // The kit draws the active Talk button's words in its active colour brightened 1.6x; use that same green.
    void MatchOutlineToTalkButton()
    {
        if (brain == null || activeOutline == null || !activeOutline.TryGetComponent(out Image image)) return;
        Color green = brain.look.talkButtonActiveColor * 1.6f;
        image.color = new Color(Mathf.Clamp01(green.r), Mathf.Clamp01(green.g), Mathf.Clamp01(green.b), 1f);
    }

    void RefreshPortrait()
    {
        portraitImage.texture = CompanionCustomization.FindSelectedPortrait(portraits);
    }

    void Refresh()
    {
        actionLabel.text = "Show/Hide (H)";
        actionLabel.gameObject.SetActive(showActionLabel);
        if (activeOutline != null) activeOutline.SetActive(showActiveOutline && Presence == CompanionPresence.CompanionVisible);
    }
}
