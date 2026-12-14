using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Keyboard/mouse navigation for the pause menu and its sub-panels. WASD/arrows move
/// the active button, E/Enter activates it, and the mouse can hover/select. Each
/// active button plays the hover video. Lives on the pause canvas, so it only runs
/// while the pause menu is open.
/// </summary>
public class UIMenuNavigator : MonoBehaviour
{
    private Transform sidebarRoot;
    private OptionsPanel optionsPanel;
    private TravelPanel travelPanel;
    private InventoryUI inventoryPanel;
    private GameObject scoreboardPanel;

    private UIMenuHoverVideo hoverVideo;

    private readonly List<Selectable> items = new List<Selectable>();
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    private Transform currentContext;
    private int index;
    private Selectable lastHovered;

    private bool hadNavigationEvents;
    private bool navigationEventsCaptured;

    public void Initialize(Transform sidebar, OptionsPanel options, TravelPanel travel,
        InventoryUI inventory, GameObject scoreboard, Transform canvasRoot, VideoClip hoverClip,
        float hoverHeightScale = 1.25f, float hoverKeyThreshold = 0.08f, float hoverKeySoftness = 0.08f,
        float hoverWidthScale = 1f)
    {
        sidebarRoot = sidebar;
        optionsPanel = options;
        travelPanel = travel;
        inventoryPanel = inventory;
        scoreboardPanel = scoreboard;

        hoverVideo = GetComponent<UIMenuHoverVideo>();
        if (hoverVideo == null) hoverVideo = gameObject.AddComponent<UIMenuHoverVideo>();
        hoverVideo.Initialize(canvasRoot, hoverClip, hoverHeightScale, hoverKeyThreshold, hoverKeySoftness, hoverWidthScale);
    }

    private void OnDisable()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            if (navigationEventsCaptured) EventSystem.current.sendNavigationEvents = hadNavigationEvents;
        }

        navigationEventsCaptured = false;
        if (hoverVideo != null) hoverVideo.Hide();
        currentContext = null;
        lastHovered = null;
        items.Clear();
    }

    private void Update()
    {
        if (EventSystem.current == null) return;

        // We drive selection ourselves; stop the EventSystem's own navigation from
        // fighting WASD/arrow input while the menu is open.
        if (!navigationEventsCaptured)
        {
            hadNavigationEvents = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            navigationEventsCaptured = true;
        }

        Transform context = ResolveContext();
        if (context == null) return;

        if (context != currentContext)
        {
            currentContext = context;
            lastHovered = null;
            RebuildItems(context);
            index = 0;
            SelectIndex(0);
        }
        else if (items.Count == 0)
        {
            RebuildItems(context);
        }

        if (items.Count == 0) return;

        HandleMouseHover();
        HandleKeyboard();
        HandleCaptury();
    }

    private Transform ResolveContext()
    {
        if (inventoryPanel != null && inventoryPanel.IsOpen) return inventoryPanel.transform;
        if (optionsPanel != null && optionsPanel.gameObject.activeSelf) return optionsPanel.transform;
        if (travelPanel != null && travelPanel.gameObject.activeSelf) return travelPanel.transform;
        if (scoreboardPanel != null && scoreboardPanel.activeSelf) return scoreboardPanel.transform;
        return sidebarRoot;
    }

    private void RebuildItems(Transform root)
    {
        items.Clear();
        if (root == null) return;

        Selectable[] found = root.GetComponentsInChildren<Selectable>(true);
        for (int i = 0; i < found.Length; i++)
        {
            Selectable s = found[i];
            if (s == null || !s.IsInteractable() || !s.gameObject.activeInHierarchy) continue;
            items.Add(s);
        }
    }

    private void HandleKeyboard()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool previous = kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame
                        || kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
        bool next = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame
                    || kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
        bool confirm = kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
                       || kb.numpadEnterKey.wasPressedThisFrame;

        if (previous) Move(-1);
        else if (next) Move(1);
        else if (confirm) Confirm();
    }

    private void HandleMouseHover()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        // Only take over selection when the mouse actually moves, so keyboard focus
        // isn't stolen by a stationary pointer.
        if (mouse.delta.ReadValue().sqrMagnitude < 0.01f) return;

        PointerEventData pointer = new PointerEventData(EventSystem.current)
        {
            position = mouse.position.ReadValue()
        };

        raycastResults.Clear();
        EventSystem.current.RaycastAll(pointer, raycastResults);

        Selectable hovered = null;
        for (int i = 0; i < raycastResults.Count; i++)
        {
            Selectable selectable = raycastResults[i].gameObject.GetComponentInParent<Selectable>();
            if (selectable == null) continue;
            if (items.IndexOf(selectable) < 0) continue;
            hovered = selectable;
            break;
        }

        // Replay only when the pointer enters a different button (moving away resets
        // lastHovered), so the video stays on its last frame while it stays hovered.
        if (hovered == lastHovered) return;
        lastHovered = hovered;
        if (hovered == null) return;

        int found = items.IndexOf(hovered);
        if (found >= 0) SelectIndex(found);
    }

    private void Move(int direction)
    {
        if (items.Count == 0) return;
        index = (index + direction + items.Count) % items.Count;
        SelectIndex(index);
    }

    private void Confirm()
    {
        if (items.Count == 0) return;

        Selectable target = items[Mathf.Clamp(index, 0, items.Count - 1)];
        if (target == null) return;

        if (hoverVideo != null) hoverVideo.PlayFor(target.transform as RectTransform);
        ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.submitHandler);
    }

    private void SelectIndex(int idx)
    {
        if (idx < 0 || idx >= items.Count) return;
        index = idx;

        Selectable target = items[idx];
        if (target == null) return;

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        if (hoverVideo != null) hoverVideo.PlayFor(target.transform as RectTransform);
    }
    
    private bool hasFoundLimbs = false;

    private enum LegPos
    {
        Neutral,
        Left,
        Right,
        Forward,
        Backward
    }
    
    private GameObject rightFoot;
    private GameObject leftFoot;

    private GameObject rightWrist;
    private GameObject leftWrist;

    private LegPos rightLegPos = LegPos.Neutral;
    private LegPos leftLegPos = LegPos.Neutral;
    
    private bool handsClapping = false;
    
    private void HandleCaptury()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                rightFoot = UserBodyInterface.GetLimb("RightFoot");
                leftFoot = UserBodyInterface.GetLimb("LeftFoot");
                
                rightWrist = UserBodyInterface.GetLimb("RightHand");
                leftWrist = UserBodyInterface.GetLimb("LeftHand");
            }
            
            HandleFoot(rightFoot, ref rightLegPos);
            HandleFoot(leftFoot, ref leftLegPos);
            HandleClapping();
        }
    }

    private void HandleFoot(GameObject foot, ref LegPos currentPos)
    {
        const float tolerance = 0.3f;
        var flatPos = new Vector2(foot.transform.position.x, foot.transform.position.z);
        
        Debug.Log(flatPos);
        
        if (foot.transform.position.y > 0.1f) return;

        // Neutral
        if (currentPos != LegPos.Neutral)
        {
            if (Mathf.Abs(flatPos.x) < tolerance && Mathf.Abs(flatPos.y) < tolerance)
            {
                currentPos = LegPos.Neutral;
            }
        }

        // Forward
        if (currentPos != LegPos.Forward)
        {
            if (Mathf.Abs(flatPos.x) < tolerance && flatPos.y > tolerance)
            {
                currentPos = LegPos.Forward;
                Move(-1);
            }
        }

        // Backward
        if (currentPos != LegPos.Backward)
        {
            if (Mathf.Abs(flatPos.x) < tolerance && flatPos.y < -tolerance)
            {
                currentPos = LegPos.Backward;
                Move(1);
            }
        }
        
        // Left
        if (currentPos != LegPos.Left)
        {
            if (flatPos.x < -tolerance && Mathf.Abs(flatPos.y) < tolerance)
            {
                currentPos = LegPos.Left;
                Move(-1);
            }
        }

        // Right
        if (currentPos != LegPos.Right)
        {
            if (flatPos.x > tolerance && Mathf.Abs(flatPos.y) < tolerance)
            {
                currentPos = LegPos.Right;
                Move(1);
            }
        }
    }

    private void HandleClapping()
    {
        float handsSeparation = Vector3.Distance(rightWrist.transform.position, leftWrist.transform.position);

        if (handsClapping)
        {
            if (handsSeparation > 0.2f)
            {
                handsClapping = false;
            }
        }
        else
        {
            if (handsSeparation < 0.15f)
            {
                handsClapping = true;
                Confirm();
            }
        }
    }
}
