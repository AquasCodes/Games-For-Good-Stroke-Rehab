using TMPro;
using UnityEngine;

public class BodyMonitor : MonoBehaviour
{
    private TextMeshPro textMesh;

    private bool hasFoundLimbs = false;
    
    private GameObject lShoulder = null;
    private GameObject rShoulder = null;
    
    private GameObject lHand = null;
    private GameObject rHand = null;
    
    private GameObject lFoot = null;
    private GameObject rFoot = null;
    
    void Awake()
    {
        textMesh = GetComponent<TextMeshPro>();
    }
    
    void Update()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                lShoulder = UserBodyInterface.GetLimb("LeftShoulder");
                lHand = UserBodyInterface.GetLimb("LeftHand");
            
                rShoulder = UserBodyInterface.GetLimb("RightShoulder");
                rHand = UserBodyInterface.GetLimb("RightHand");
            
                lFoot = UserBodyInterface.GetLimb("LeftFoot");
                rFoot = UserBodyInterface.GetLimb("RightFoot");
            }
            
            bool lArmRaised = false;
            bool rArmRaised = false;
            
            bool lLegRaised = false;
            bool rLegRaised = false;

            if (lShoulder && lHand)
            {
                if (lHand.transform.position.y > lShoulder.transform.position.y)
                {
                    lArmRaised = true;
                }
            }
            
            if (rShoulder && rHand)
            {
                if (rHand.transform.position.y > rShoulder.transform.position.y)
                {
                    rArmRaised = true;
                }
            }

            if (lFoot && lFoot.transform.position.y > 0.15f)
            {
                lLegRaised = true;
            }
            
            if (rFoot && rFoot.transform.position.y > 0.15f)
            {
                rLegRaised = true;
            }
            
            textMesh.text =
                "Body Detected\n" +
                "\n" +
                $"L Arm Raised: {lArmRaised}\n" +
                $"R Arm Raised: {rArmRaised}\n" +
                "\n" +
                $"L Leg Raised: {lLegRaised}\n" +
                $"R Leg Raised: {rLegRaised}";
        }
        else
        {
            textMesh.text = "No Body Detected";
        }
    }
}
