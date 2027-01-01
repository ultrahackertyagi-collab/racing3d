#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using VelocityRush.OpenWorld;

namespace VelocityRush.EditorTools
{
    /// <summary>Editor-only Play Mode checks for the currently loaded open-world session.</summary>
    public static class OpenWorldPlayModeValidatorMenu
    {
        [MenuItem("Velocity Rush/Validate Open World (current Play Mode city)", priority = 30)]
        private static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("Velocity Rush validation: enter Play Mode after starting the desired city and mode, then run this command again.");
                return;
            }
            OpenWorldManager manager = UnityEngine.Object.FindObjectOfType<OpenWorldManager>();
            if (manager == null)
            {
                Debug.LogError("Velocity Rush validation needs an OpenWorldManager in the active scene.");
                return;
            }
            if (UnityEngine.Object.FindObjectOfType<OpenWorldPlayModeValidator>() != null)
            {
                Debug.LogWarning("Velocity Rush validation is already running in this scene.");
                return;
            }
            GameObject host = new GameObject("OpenWorldPlayModeValidator");
            host.transform.SetParent(manager.transform, false);
            OpenWorldPlayModeValidator validator = host.AddComponent<OpenWorldPlayModeValidator>();
            if (validator == null)
            {
                Debug.LogError("Velocity Rush could not attach the runtime OpenWorldPlayModeValidator component.");
                UnityEngine.Object.DestroyImmediate(host);
                return;
            }
            validator.Manager = manager;
            Debug.Log("Velocity Rush validation started for " + manager.name + ". Watch the Console for contact, driving, reset and route results.");
        }
    }
}
#endif
