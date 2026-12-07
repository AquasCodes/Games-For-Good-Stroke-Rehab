using UnityEngine;

public class BodyVisibilityEnabler : MonoBehaviour
{
    private bool madeBodyVisible = false;
    private SkinnedMeshRenderer bodyRenderer = null;

    void Update()
    {
        if (madeBodyVisible) return;

        GameObject body = UserBodyInterface.GetBodyObject();
        if (!body) return;
        
        foreach (Transform childTransform in body.transform)
        {
            GameObject child = childTransform.gameObject;
                
            SkinnedMeshRenderer childRenderer = child.GetComponent<SkinnedMeshRenderer>();
            if (!childRenderer) continue;
                
            childRenderer.enabled = true;
            bodyRenderer = childRenderer;
        }

        madeBodyVisible = true;
    }
    
    void OnDestroy()
    {
        if (madeBodyVisible && bodyRenderer) bodyRenderer.enabled = false;
    }
}
