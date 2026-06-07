using UnityEngine;
using TMPro; // <-- This is the crucial line Unity needs!
using UnityEngine.UI;

public class MenuButton : MonoBehaviour
{
    public TMP_Text buttonText;

    private UnityEngine.UI.Button unityButton;

    private void Awake()
    {
        unityButton = GetComponent<Button>();
    }

    // Call this if the button represents a Grade
    public void SetupAsGrade(GradeData grade, BundleLoader loader)
    {
        buttonText.text = $"Grade {grade.gradeNumber}";
        unityButton.onClick.RemoveAllListeners();
        unityButton.onClick.AddListener(() => loader.SelectGrade(grade));
    }

    // Call this if the button represents a Unit
    public void SetupAsUnit(UnitData unit, BundleLoader loader)
    {
        buttonText.text = $"Unit {unit.unitNumber}";
        unityButton.onClick.RemoveAllListeners();
        unityButton.onClick.AddListener(() => loader.SelectUnit(unit));
    }

    // Call this if the button represents a final Lesson/Game
    public void SetupAsLesson(LessonData lesson, BundleLoader loader)
    {
        buttonText.text = lesson.lessonName;
        unityButton.onClick.RemoveAllListeners();
        unityButton.onClick.AddListener(() => loader.LoadGame(lesson));
    }
}