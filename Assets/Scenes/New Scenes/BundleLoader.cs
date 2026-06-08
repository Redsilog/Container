using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using System.Collections;
using System.IO;
using TMPro;

public class BundleLoader : MonoBehaviour
{
    [Header("Server Info")]
    public string serverRoot = "https://raw.githubusercontent.com/Redsilog/ContainerServer/main/Start/";

    [Header("Status UI (Optional)")]
    public TextMeshProUGUI statusText;

    [Header("Dynamic UI Settings")]
    [Tooltip("Drag your MenuButton Prefab here")]
    public GameObject buttonPrefab;

    [Tooltip("Drag your circular Back Button Prefab here")]
    public GameObject backButtonPrefab;

    [Tooltip("Drag your MenuContainer with the Vertical Layout Group here")]
    public Transform uiContainer;

    [Tooltip("Drag your BackButtonHolder here. This should be separate from MenuContainer.")]
    public Transform backButtonParent;

    private AssetBundle currentLoadedBundle = null;
    private ServerManifest manifest = null;

    // These variables keep track of where the user is in the menu flow
    private GradeData selectedGrade = null;
    private UnitData selectedUnit = null;

    void Start()
    {
        // Automatically fetch the available structure when the container app opens
        StartCoroutine(DownloadManifest());
    }

    private IEnumerator DownloadManifest()
    {
        UpdateStatus("Loading course directory...");
        string manifestUrl = $"{serverRoot}manifest.json";

        using (UnityWebRequest request = UnityWebRequest.Get(manifestUrl))
        {
            yield return request.SendWebRequest();

            if (request.isNetworkError || request.isHttpError)
            {
                Debug.LogError($"[BundleLoader] Failed to fetch manifest: {request.error}");
                UpdateStatus("Failed to load menu. Check internet connection.");
            }
            else
            {
                // Parse the JSON data into our C# objects
                manifest = JsonUtility.FromJson<ServerManifest>(request.downloadHandler.text);
                UpdateStatus("Select a Grade to begin!");
                GenerateMainMenuUI();
            }
        }
    }

    /// <summary>
    /// PUBLIC TRIGGER FUNCTION: Call this from your UI dynamic lesson buttons!
    /// </summary>
    public void LoadGame(LessonData lesson)
    {
        StartCoroutine(MasterDownloadSequence(lesson));
    }

    private IEnumerator MasterDownloadSequence(LessonData lesson)
    {
        UpdateStatus("Checking local cache...");

        // Combines base URL with the relative bundle path from JSON
        string downloadUrl = $"{serverRoot}{lesson.bundlePath}";

        // Extract just the file name so it saves nicely in persistent data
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
                File.WriteAllBytes(savePath, request.downloadHandler.data);
                yield return StartCoroutine(LoadBundleAndPlay(savePath));
            }
        }
    }

    private IEnumerator LoadBundleAndPlay(string bundlePath)
    {
        UpdateStatus("Loading game...");

        if (currentLoadedBundle != null)
        {
            currentLoadedBundle.Unload(true);
            currentLoadedBundle = null;
        }

        AssetBundleCreateRequest bundleLoadRequest = AssetBundle.LoadFromFileAsync(bundlePath);

        while (!bundleLoadRequest.isDone)
        {
            yield return null;
        }

        currentLoadedBundle = bundleLoadRequest.assetBundle;

        if (currentLoadedBundle != null)
        {
            string[] scenePaths = currentLoadedBundle.GetAllScenePaths();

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

                AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneToLoad);

                while (!asyncLoad.isDone)
                {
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
            UpdateStatus("Platform Error! Incompatible file.");
        }
    }

    private void UpdateStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
    }

    private void GenerateMainMenuUI()
    {
        // When the app boots and manifest downloads successfully, show the Grade screen options first
        ShowGradeSelection();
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
        UpdateStatus($"Grade {selectedGrade.gradeNumber} > Select a Unit");

        // Back button is separate from the menu button layout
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
        UpdateStatus($"Grade {selectedGrade.gradeNumber} > Unit {selectedUnit.unitNumber} > Lessons");

        // Back button is separate from the menu button layout
        CreateBackButton(ShowUnitSelection);

        foreach (LessonData lesson in selectedUnit.lessons)
        {
            GameObject btnObj = Instantiate(buttonPrefab, uiContainer);
            MenuButton menuBtn = btnObj.GetComponent<MenuButton>();

            menuBtn.SetupAsLesson(lesson, this);
            AdjustButtonTextSize(menuBtn);
        }
    }

    // Helper: Makes menu button text smaller by 0.5 for each character over 7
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

    // Helper: Clears both the menu buttons and the separate back button
    private void ClearPage()
    {
        ClearMenuButtons();
        ClearBackButton();
    }

    // Helper: Clears old generated menu buttons out of the layout group
    private void ClearMenuButtons()
    {
        if (uiContainer == null) return;

        foreach (Transform child in uiContainer)
        {
            Destroy(child.gameObject);
        }
    }

    // Helper: Clears the old generated back button
    private void ClearBackButton()
    {
        if (backButtonParent == null) return;

        foreach (Transform child in backButtonParent)
        {
            Destroy(child.gameObject);
        }
    }

    // Helper: Generates a separate circular Back button
    private void CreateBackButton(UnityEngine.Events.UnityAction backAction)
    {
        if (backButtonPrefab == null)
        {
            Debug.LogError("[BundleLoader] Back Button Prefab is missing. Assign your circular back button prefab in the Inspector.");
            return;
        }

        if (backButtonParent == null)
        {
            Debug.LogError("[BundleLoader] Back Button Parent is missing. Create a BackButtonHolder and assign it in the Inspector.");
            return;
        }

        GameObject backBtnObj = Instantiate(backButtonPrefab, backButtonParent);

        UnityEngine.UI.Button btnComp = backBtnObj.GetComponent<UnityEngine.UI.Button>();

        if (btnComp == null)
        {
            Debug.LogError("[BundleLoader] Back Button Prefab needs a Button component.");
            return;
        }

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
    public System.Collections.Generic.List<LessonData> lessons;
}

[System.Serializable]
public class GradeData
{
    public int gradeNumber;
    public System.Collections.Generic.List<UnitData> units;
}

[System.Serializable]
public class ServerManifest
{
    public System.Collections.Generic.List<GradeData> grades;
}