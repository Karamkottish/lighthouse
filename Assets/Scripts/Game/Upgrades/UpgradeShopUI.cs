using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// The Upgrade Shop window: one card per upgrade (category, name, description, level pips, next effect, price).
    /// Works in both levels: it talks to an IUpgradeShopBackend (Level 1's ClearanceDirector or Level 2's NightWatchDirector).
    /// If the page has no shop markup yet, it clones UpgradeShop.uxml into it (like a reusable HTML partial).
    /// Opens from any button named "shop-button" or "summary-shop-button"; pauses the game while open.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UpgradeShopUI : MonoBehaviour
    {
        [Tooltip("A component implementing IUpgradeShopBackend (ClearanceDirector or NightWatchDirector).")]
        [SerializeField] MonoBehaviour backendBehaviour;
        [Tooltip("UpgradeShop.uxml: cloned into the page if it has no element named 'shop'.")]
        [SerializeField] VisualTreeAsset shopTemplate;

        VisualElement root, shop, list;
        Label money;
        Button hudButton, summaryButton, closeButton, doneButton, quitButton;

        IUpgradeShopBackend Backend => backendBehaviour as IUpgradeShopBackend;
        public bool IsOpen { get; private set; }

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            if (root.Q("shop") == null && shopTemplate != null) shopTemplate.CloneTree(root);

            shop = root.Q("shop");
            list = root.Q("shop-list");
            money = root.Q<Label>("shop-money");
            hudButton = root.Q<Button>("shop-button");
            summaryButton = root.Q<Button>("summary-shop-button");
            closeButton = root.Q<Button>("shop-close");
            doneButton = root.Q<Button>("shop-done");
            quitButton = root.Q<Button>("quit-button");

            if (hudButton != null) hudButton.clicked += Open;
            if (summaryButton != null) summaryButton.clicked += Open;
            if (closeButton != null) closeButton.clicked += Close;
            if (doneButton != null) doneButton.clicked += Close;
            if (quitButton != null)
            {
                quitButton.clicked += Quit;
#if UNITY_WEBGL && !UNITY_EDITOR
                quitButton.AddToClassList("hidden");   // browsers can't "quit"; just close the tab
#endif
            }
            if (Backend != null) Backend.UpgradeBought += OnUpgradeBought;
        }

        void OnDisable()
        {
            if (hudButton != null) hudButton.clicked -= Open;
            if (summaryButton != null) summaryButton.clicked -= Open;
            if (closeButton != null) closeButton.clicked -= Close;
            if (doneButton != null) doneButton.clicked -= Close;
            if (quitButton != null) quitButton.clicked -= Quit;
            if (Backend != null) Backend.UpgradeBought -= OnUpgradeBought;
            if (IsOpen) Time.timeScale = 1f;
        }

        void Update()
        {
            if (!IsOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        public void Open()
        {
            if (Backend == null || Backend.Upgrades == null || shop == null) return;
            IsOpen = true;
            Time.timeScale = 0f;        // ships, timers and physics freeze; UI keeps working
            shop.RemoveFromClassList("hidden");
            Rebuild();
        }

        public void Close()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            shop?.AddToClassList("hidden");
        }

        void Quit()
        {
            PlayerPrefs.Save();
            Application.Quit();          // desktop builds; ignored in the editor and in browsers
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void OnUpgradeBought(UpgradeId id, int level)
        {
            if (IsOpen) Rebuild();
        }

        void Rebuild()
        {
            int cash = Backend.Money;
            money.text = $"${cash:N0}";
            list.Clear();
            foreach (UpgradeDefinition def in UpgradeCatalog.All)
                list.Add(Card(def, cash));
        }

        VisualElement Card(UpgradeDefinition def, int cash)
        {
            UpgradeState state = Backend.Upgrades;
            int level = state.Level(def.Id);
            bool maxed = state.IsMaxed(def.Id);

            var card = new VisualElement();
            card.AddToClassList("upgrade-card");
            card.EnableInClassList("upgrade-card--maxed", maxed);

            var icon = new Label(def.Name.Substring(0, 1));
            icon.AddToClassList("upgrade-icon");
            icon.AddToClassList("icon--" + def.Category.ToLowerInvariant());
            card.Add(icon);

            var body = new VisualElement();
            body.AddToClassList("upgrade-body");
            body.Add(Text(def.Category, "upgrade-category"));
            body.Add(Text(def.Name, "upgrade-name"));
            body.Add(Text(def.Description, "upgrade-desc"));
            var pips = new VisualElement();
            pips.AddToClassList("pips");
            for (int i = 0; i < def.MaxLevel; i++)
            {
                var pip = new VisualElement();
                pip.AddToClassList("pip");
                pip.EnableInClassList("pip--on", i < level);
                pips.Add(pip);
            }
            body.Add(pips);
            body.Add(Text(maxed ? $"Fully upgraded: {def.LevelEffects[def.MaxLevel - 1]}" : $"Next: {def.LevelEffects[level]}", "upgrade-next"));
            card.Add(body);

            int cost = state.NextCost(def.Id);
            var buy = new Button { text = maxed ? "MAXED" : $"${cost:N0}" };
            buy.AddToClassList("buy");
            buy.SetEnabled(!maxed && cash >= cost);
            UpgradeId id = def.Id;
            buy.clicked += () =>
            {
                if (Backend.BuyUpgrade(id)) Rebuild();
            };
            card.Add(buy);
            return card;
        }

        static Label Text(string text, string className)
        {
            var l = new Label(text);
            l.AddToClassList(className);
            return l;
        }
    }
}
