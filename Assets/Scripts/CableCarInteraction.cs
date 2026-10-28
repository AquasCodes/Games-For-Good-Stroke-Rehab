using System.Collections;
using UnityEngine;

public class CableCarInteraction : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The map panel that scales in from the center of the screen.")]
    [SerializeField] private GameObject mapUIPanel;

    [Header("Animation Settings")]
    [Tooltip("Seconds it takes the map to fully grow in.")]
    [SerializeField] private float growDuration = 0.6f;
    [Tooltip("Scale the map grows to when fully open (x and y).")]
    [SerializeField] private Vector2 openScale = new Vector2(0.61f, 0.92f);

    private Coroutine growRoutine;
    private CanvasGroup panelGroup;
    private Vector3 openScaleVec;

    private void Start()
    {
        if (mapUIPanel != null)
        {
            panelGroup = mapUIPanel.GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = mapUIPanel.AddComponent<CanvasGroup>();
            openScaleVec = new Vector3(openScale.x, openScale.y, 1f);
            mapUIPanel.SetActive(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && mapUIPanel != null)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            mapUIPanel.SetActive(true);
            mapUIPanel.transform.localScale = Vector3.zero;
            if (growRoutine != null) StopCoroutine(growRoutine);
            growRoutine = StartCoroutine(GrowMap(true));
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") && mapUIPanel != null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (growRoutine != null) StopCoroutine(growRoutine);
            growRoutine = StartCoroutine(GrowMap(false));
        }
    }

    private IEnumerator GrowMap(bool open)
    {
        Vector3 startScale = mapUIPanel.transform.localScale;
        Vector3 openVec = openScaleVec;
        Vector3 startLerp = open ? startScale : openVec;
        Vector3 endLerp = open ? openVec : Vector3.zero;

        float aStart = panelGroup != null ? panelGroup.alpha : 1f;
        float aEnd = open ? 1f : 0f;

        float elapsed = 0f;
        while (elapsed < growDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / growDuration));
            mapUIPanel.transform.localScale = Vector3.LerpUnclamped(startLerp, endLerp, t);
            if (panelGroup != null) panelGroup.alpha = Mathf.Lerp(aStart, aEnd, t);
            yield return null;
        }

        mapUIPanel.transform.localScale = endLerp;
        if (panelGroup != null) panelGroup.alpha = aEnd;
        if (!open) mapUIPanel.SetActive(false);
    }
}