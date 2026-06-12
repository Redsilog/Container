using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using TMPro;

public class BundleLoader : MonoBehaviour
{
    [Header("Server Info")]
    public string serverRoot = "https://raw.githubusercontent.com/Redsilog/ContainerServer/main/";

    [Header("Screen Panels")]
    public GameObject startScreenPanel;
    public GameObject menuPanel;

    [Header("Status UI (Optional)")]
    public TextMeshProUGUI statusText;

    [Header("Dynamic UI Settings")]
    public GameObject buttonPrefab;
    public GameObject backButtonPrefab;
    public Transform uiContainer;
    public Transform backButtonParent;

    // 🔥 THE GLOBAL FIX: Track all actively loaded bundles across scene reloads.
    // Being static prevents this list from being wiped out when returning to the Hub.
    private static Dictionary<string, AssetBundle> loadedBundlesCache = new Dictionary<string, AssetBundle>();
    
    private ServerManifest manifest = null;
    private GradeData selectedGrade = null;
    private UnitData selectedUnit = null;

    void Start()
    {
        if (startScreenPanel != null) startScreenPanel.SetActive(true);
        if (menuPanel != null) menuPanel.SetActive(false);

        UpdateStatus(""); 
        StartCoroutine(DownloadManifest());
    }

    private IEnumerator DownloadManifest()
    {
        UpdateStatus("Connecting to server...");
        string manifestUrl = $"{serverRoot}manifest.json";

        using (UnityWebRequest request = UnityWebRequest.Get(manifestUrl))
        {
            yield return request.SendWebRequest();

            if (request.isNetworkError || request.isHttpError)
            {
                Debug.LogError($"[BundleLoader] Failed to fetch manifest: {request.error}");
                UpdateStatus("Connection error. Check internet connection.");
            }
            else
            {
                manifest = JsonUtility.FromJson<ServerManifest>(request.downloadHandler.text);
                UpdateStatus(""); 
            }
        }
    }

    public void OnStartButtonPressed()
    {
        if (manifest == null)
        {
            UpdateStatus("Still connecting... Please wait a moment.");
            return;
        }

        if (startScreenPanel != null) startScreenPanel.SetActive(false);
        if (menuPanel != null) menuPanel.SetActive(true);

        ShowGradeSelection();
    }

    public void LoadGame(LessonData lesson)
    {
        StartCoroutine(MasterDownloadSequence(lesson));
    }

    private IEnumerator MasterDownloadSequence(LessonData lesson)
    {
        UpdateStatus("Checking local cache...");

        string downloadUrl = $"{serverRoot}{lesson.bundlePath}";
        string fileName = Path.GetFileName(lesson.bundlePath);
        string cacheFilePath = Path.Combine(Application.persistentDataPath, fileName);

        if (File.Exists(cacheFilePath))
        {
            Debug.Log($"[BundleLoader] Found cached bundle locally at: {cacheFilePath}");
            yield return StartCoroutine(LoadBundleAndPlay(cacheFilePath));
        }
        else
        {
            Debug.Log($"[BundleLoader] Bundle not found locally. Downloading from: {downloadUrl}");
            yield return StartCoroutine(DownloadWithProgress(downloadUrl, cacheFilePath));
        }
    }

    private IEnumerator DownloadWithProgress(string url, string savePath)
    {
        UpdateStatus("Downloading game files...");
        string webSafeUrl = url.Replace(" ", "%20");

        using (UnityWebRequest request = UnityWebRequest.Get(webSafeUrl))
        {
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();

            while (!operation.isDone)
            {
                if (statusText != null)
                {
                    int progressPercentage = Mathf.RoundToInt(request.downloadProgress * 100f);
                    statusText.text = $"Downloading: {progressPercentage}%";
                }
                yield return null;
            }

            if (request.isNetworkError || request.isHttpError)
            {
                Debug.LogError($"[BundleLoader] Download failed: {request.error}");
                UpdateStatus("Download Failed!");
            }
            else
            {
                UpdateStatus("Saving files to device...");
                
                if (File.Exists(savePath))
                {
                    File.Delete(savePath);
                }

                File.WriteAllBytes(savePath, request.downloadHandler.data);
                yield return StartCoroutine(LoadBundleAndPlay(savePath));
            }
        }
    }

    private IEnumerator LoadBundleAndPlay(string bundlePath)
    {
        UpdateStatus("Loading game...");
        AssetBundle targetBundle = null;

        // Clean up string formatting to prevent dictionary key mismatches
        string normalizedPath = bundlePath.Replace("\\", "/").ToLower();

        // 1. CHECK STATIC DICTIONARY CACHE: 
        // If the bundle is already registered as loaded, reuse it!
        if (loadedBundlesCache.ContainsKey(normalizedPath) && loadedBundlesCache[normalizedPath] != null)
        {
            Debug.Log($"[BundleLoader] Reusing already active instance for: {normalizedPath}");
            targetBundle = loadedBundlesCache[normalizedPath];
        }
        else
        {
            // If the path was tracked but the underlying reference became null, purge the dead key
            if (loadedBundlesCache.ContainsKey(normalizedPath))
            {
                loadedBundlesCache.Remove(normalizedPath);
            }

            // 2. BACKBOARD LOAD PATTERN:
            // Attempt an async direct file read first to see if Unity's registry is clear
            AssetBundleCreateRequest bundleLoadRequest = AssetBundle.LoadFromFileAsync(bundlePath);
            while (!bundleLoadRequest.isDone)
            {
                yield return null;
            }

            targetBundle = bundleLoadRequest.assetBundle;

            // 3. SECURE FALLBACK:
            // If direct file loading returned null because of a lingering memory handle registration,
            // request the file via web request with streaming options to handle the locked file cleanly.
            if (targetBundle == null)
            {
                Debug.LogWarning("[BundleLoader] File lock detected. Switching to local web request bypass...");
                string localUri = "file://" + normalizedPath;
                
                using (UnityWebRequest bundleRequest = UnityWebRequestAssetBundle.GetAssetBundle(localUri))
                {
                    yield return bundleRequest.SendWebRequest();

                    if (!bundleRequest.isNetworkError && !bundleRequest.isHttpError)
                    {
                        targetBundle = DownloadHandlerAssetBundle.GetContent(bundleRequest);
                    }
                }
            }

            // Save the valid bundle pointer to the global cache dictionary
            if (targetBundle != null)
            {
                loadedBundlesCache.Add(normalizedPath, targetBundle);
            }
        }

        // 4. SCENE MANIFEST LAUNCH ROUTINE
        if (targetBundle != null)
        {
            string[] scenePaths = targetBundle.GetAllScenePaths();

            if (scenePaths.Length > 0)
            {
                string sceneToLoad = scenePaths[0];

                foreach (string path in scenePaths)
                {
                    if (path.ToLower().Contains("title"))
                    {
                        sceneToLoad = path;
                        break;
                    }
                }

                UpdateStatus("Launching scene...");
                yield return null; // Force text render pipeline refresh

                AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneToLoad);

                while (!asyncLoad.isDone)
                {
                    if (statusText != null)
                    {
                        float normalizedProgress = Mathf.Clamp01(asyncLoad.progress / 0.9f);
                        int progressPercentage = Mathf.RoundToInt(normalizedProgress * 100f);
                        statusText.text = $"Launching scene... {progressPercentage}%";
                    }
                    yield return null;
                }
            }
            else
            {
                UpdateStatus("Error: No scenes found.");
            }
        }
        else
        {
            UpdateStatus("Loading Error! Please try again.");
        }
    }

    private void UpdateStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
    }

    public void ShowGradeSelection()
    {
        ClearPage();
        UpdateStatus("Select a Grade");

        if (manifest == null || manifest.grades == null) return;

        foreach (GradeData grade in manifest.grades)
        {
            GameObject btnObj = Instantiate(buttonPrefab, uiContainer);
            MenuButton menuBtn = btnObj.GetComponent<MenuButton>();

            menuBtn.SetupAsGrade(grade, this);
            AdjustButtonTextSize(menuBtn);
        }
    }

    public void SelectGrade(GradeData grade)
    {
        selectedGrade = grade;
        ShowUnitSelection();
    }

    private void ShowUnitSelection()
    {
        ClearPage();
        UpdateStatus($"Select a Unit");

        CreateBackButton(ShowGradeSelection);

        foreach (UnitData unit in selectedGrade.units)
        {
            GameObject btnObj = Instantiate(buttonPrefab, uiContainer);
            MenuButton menuBtn = btnObj.GetComponent<MenuButton>();

            menuBtn.SetupAsUnit(unit, this);
            AdjustButtonTextSize(menuBtn);
        }
    }

    public void SelectUnit(UnitData unit)
    {
        selectedUnit = unit;
        ShowLessonSelection();
    }

    private void ShowLessonSelection()
    {
        ClearPage();
        UpdateStatus($"Select a Lesson");

        CreateBackButton(ShowUnitSelection);

        foreach (LessonData lesson in selectedUnit.lessons)
        {
            GameObject btnObj = Instantiate(buttonPrefab, uiContainer);
            MenuButton menuBtn = btnObj.GetComponent<MenuButton>();

            menuBtn.SetupAsLesson(lesson, this);
            AdjustButtonTextSize(menuBtn);
        }
    }

    private void AdjustButtonTextSize(MenuButton menuBtn)
    {
        if (menuBtn == null || menuBtn.buttonText == null) return;

        int characterCount = menuBtn.buttonText.text.Length;
        if (characterCount > 7)
        {
            int extraCharacters = characterCount - 7;
            menuBtn.buttonText.fontSize -= extraCharacters * 0.5f;
        }
    }

    private void ClearPage()
    {
        ClearMenuButtons();
        ClearBackButton();
    }

    private void ClearMenuButtons()
    {
        if (uiContainer == null) return;

        foreach (Transform child in uiContainer)
        {
            Destroy(child.gameObject);
        }
    }

    private void ClearBackButton()
    {
        if (backButtonParent == null) return;

        foreach (Transform child in backButtonParent)
        {
            Destroy(child.gameObject);
        }
    }

    private void CreateBackButton(UnityEngine.Events.UnityAction backAction)
    {
        if (backButtonPrefab == null || backButtonParent == null) return;

        GameObject backBtnObj = Instantiate(backButtonPrefab, backButtonParent);
        UnityEngine.UI.Button btnComp = backBtnObj.GetComponent<UnityEngine.UI.Button>();

        if (btnComp == null) return;

        btnComp.onClick.RemoveAllListeners();
        btnComp.onClick.AddListener(backAction);
    }
}

[System.Serializable]
public class LessonData
{
    public string lessonName;
    public string bundlePath;
}

[System.Serializable]
public class UnitData
{
    public int unitNumber;
    public List<LessonData> lessons;
}

[System.Serializable]
public class GradeData
{
    public int gradeNumber;
    public List<UnitData> units;
}

[System.Serializable]
public class ServerManifest
{
    public List<GradeData> grades;
}