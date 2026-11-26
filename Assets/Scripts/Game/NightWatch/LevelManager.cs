using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// Title and level select. Both levels live in the same Bay scene: each level is a set of GameObjects
    /// (director, UI, level props) that start inactive. Choosing a level switches day/night and switches its objects on.
    /// "Back to level select" simply reloads the scene: a clean slate, like refreshing a web page.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class LevelManager : MonoBehaviour
    {
        [SerializeField] GameObject[] level1Objects = new GameObject[0];
        [SerializeField] GameObject[] level2Objects = new GameObject[0];
        [SerializeField] TimeOfDay timeOfDay;

        VisualElement select;

        void Start()
        {
            Time.timeScale = 1f;
            foreach (GameObject go in level1Objects) if (go != null) go.SetActive(false);
            foreach (GameObject go in level2Objects) if (go != null) go.SetActive(false);

            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            select = root.Q("select");
            root.Q<Button>("play-level1").clicked += () => Choose(1);
            root.Q<Button>("play-level2").clicked += () => Choose(2);
            root.Q<Label>("level1-progress").text = $"Shift {PlayerPrefs.GetInt("lh.level1.shift", 1)} of 3";
            root.Q<Label>("level2-progress").text = $"Night {PlayerPrefs.GetInt("lh.level2.night", 1)}";
            root.Q<Label>("select-money").text = $"Savings: ${PlayerPrefs.GetInt("lh.money", 0):N0}";
        }

        void Choose(int level)
        {
            select.AddToClassList("hidden");
            select.style.display = DisplayStyle.None;
            if (timeOfDay != null) timeOfDay.SetMode(level == 1 ? TimeOfDay.Mode.Day : TimeOfDay.Mode.Night);
            foreach (GameObject go in level == 1 ? level1Objects : level2Objects)
                if (go != null) go.SetActive(true);
        }

        /// <summary>Reload the scene to get back to this screen (used by the "LEVELS" buttons).</summary>
        public static void ReturnToLevelSelect()
        {
            Time.timeScale = 1f;
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
