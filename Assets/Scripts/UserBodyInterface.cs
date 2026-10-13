using System;
using UnityEngine;

public class UserBodyInterface : MonoBehaviour
{
    private static UserBodyInterface _instance;
    private static GameObject _bodyObject;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public static GameObject GetBodyObject()
    {
        // Return stored body if it exists
        if (!ReferenceEquals(_bodyObject, null)) return _bodyObject;
        if (!_instance) return null;
        
        // Loop through each child
        foreach (Transform childTransform in _instance.transform)
        {
            var child = childTransform.gameObject;
            
            // Ignore cameras
            if (child.GetComponent<Camera>()) continue;
            
            // Return first active child
            if (child.activeSelf) return child;
        }
        
        // No valid bodies found
        return null;
    }
    
    public static GameObject GetLimb(string limbName)
    {
        var bodyObject = GetBodyObject();
        if (!bodyObject) return null; // Don't search if no valid body exists rn

        // Start recursive search
        return SearchLimbRecursive(limbName, bodyObject);
    }

    private static GameObject SearchLimbRecursive(string limbName, GameObject currentLimb)
    {
        // Return this limb if name ends with search key
<<<<<<< HEAD
        // if (currentLimb.name.EndsWith(limbName)) Debug.Log(currentLimb);
=======
>>>>>>> 001e1aa4cc93e68417424adee28b394f291b0540
        if (currentLimb.name.EndsWith(limbName)) return currentLimb;
        
        // Recursively search all children
        foreach (Transform childTransform in currentLimb.transform)
        {
            var child = childTransform.gameObject;
<<<<<<< HEAD
            var result = SearchLimbRecursive(limbName, child);
            if (result) return result;
=======
            SearchLimbRecursive(limbName, child);
>>>>>>> 001e1aa4cc93e68417424adee28b394f291b0540
        }

        // Return null if no limb with that name exists
        return null;
    }
<<<<<<< HEAD
=======

    void Update()
    {
        var headObject = GetLimb("Head");
        Debug.Log(headObject);
    }
>>>>>>> 001e1aa4cc93e68417424adee28b394f291b0540
}
