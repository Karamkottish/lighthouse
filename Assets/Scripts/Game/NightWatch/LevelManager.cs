using Lighthouse.Core;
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
        static bool pendingReset;

        void Start()
        {
            Time.timeScale = 1f;
            if (pendingReset) WipeProgress();
            foreach (GameObject go in level1Objects) if (go != null) go.SetActive(false);
            foreach (GameObject go in level2Objects) if (go != null) go.SetActive(false);

            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            select = root.Q("select");
            root.Q<Button>("play-level1").clicked += () => Choose(1);
            root.Q<Button>("play-level2").clicked += () => Choose(2);
            root.Q<Label>("level1-progress").text = $"Shift {PlayerPrefs.GetInt("lh.level1.shift", 1)} of 3";
            int bestNight = PlayerPrefs.GetInt(NightWatchDirector.BestNightKey, 0);
            root.Q<Label>("level2-progress").text = $"Night {PlayerPrefs.GetInt("lh.level2.night", 1)}" +
                (bestNight > 0 ? $"  ·  best: survived night {bestNight}, ${PlayerPrefs.GetInt(NightWatchDirector.BestEarnedKey, 0):N0} in one night" : "");
            root.Q<Label>("select-money").text = $"Savings: ${PlayerPrefs.GetInt("lh.money", 0):N0}";
            Label version = root.Q<Label>("version");
            if (version != null) version.text = $"v{Application.version}";   // PlayerSettings.bundleVersion (M10)
        }

        void Choose(int level)
        {
            select.AddToClassList("hidden");
            select.style.display = DisplayStyle.None;
            if (timeOfDay != null) timeOfDay.SetMode(level == 1 ? TimeOfDay.Mode.Day : TimeOfDay.Mode.Night);
            foreach (GameObject go in level == 1 ? level1Objects : level2Objects)
                if (go != null) go.SetActive(true);
        }

        /// <summary>
        /// M8 (settings menu): erase money, upgrades, shifts, nights and records, but keep the settings.
        /// The wipe happens AFTER the reload: while the old scene unloads, the level directors save their money in
        /// OnDestroy, and wiping first would let them write it straight back.
        /// </summary>
        public static void ResetAllProgress()
        {
            pendingReset = true;
            ReturnToLevelSelect();
        }

        static void WipeProgress()
        {
            pendingReset = false;
            foreach (string key in new[] { "lh.money", "lh.level1.shift", "lh.level2.night", "lh.level2.seed",
                                           NightWatchDirector.BestNightKey, NightWatchDirector.BestEarnedKey })
                PlayerPrefs.DeleteKey(key);
            foreach (UpgradeDefinition d in UpgradeCatalog.All) PlayerPrefs.DeleteKey(UpgradeState.Key(d.Id));
            PlayerPrefs.Save();
            Debug.Log("[Lighthouse] All progress reset (settings kept).");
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
