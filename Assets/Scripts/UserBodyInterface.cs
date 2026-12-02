using System;
using UnityEngine;

public class UserBodyInterface : MonoBehaviour
{
    public enum InputModes
    {
        MouseAndKeyboard,
        Captury
    }
    
    public InputModes inputMode = InputModes.MouseAndKeyboard;
    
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
        if (_bodyObject) return _bodyObject;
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
        if (currentLimb.name.EndsWith(limbName)) return currentLimb;

        // Recursively search all children
        foreach (Transform childTransform in currentLimb.transform)
        {
            var child = childTransform.gameObject;
            var result = SearchLimbRecursive(limbName, child);
            if (result) return result;
        }

        // Return null if no limb with that name exists
        return null;
    }

    public static UserBodyInterface GetInstance()
    {
        return _instance; 
    }
}