using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ReturnToHub : MonoBehaviour
{
    public static ReturnToHub Instance;

    [Header("UI Settings")]
    [Tooltip("Drag the child Button GameObject or Panel here so we can hide/show it")]
    public GameObject buttonVisuals;

    [Tooltip("The exact name of your main container menu scene")]
    public string hubSceneName = "MainContainerScene";

    private void Awake()
    {
        // Singleton pattern: Ensure only one persistent back button exists
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // Prevents this UI from being destroyed when a bundle loads
            SceneManager.sceneLoaded += OnSceneLoaded; // Listen for scene changes
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Automatically hide the button if we are in the Hub/Main Menu
        if (scene.name == hubSceneName)
        {
            ShowButton(false);
        }
        else
        {
            // Show the button if we are inside an AssetBundle game scene
            ShowButton(true);
        }
    }

    public void ShowButton(bool state)
    {
        if (buttonVisuals != null)
        {
            buttonVisuals.SetActive(state);
        }
    }

    // LINK THIS TO YOUR PERSISTENT BUTTON'S ON CLICK EVENT
    public void BackToHub()
    {
        // 1. Wipe the loaded AssetBundles from memory safely
        AssetBundle.UnloadAllAssetBundles(true);

        // 2. Jump back to your container's menu scene
        SceneManager.LoadScene(hubSceneName);
    }
}