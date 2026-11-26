using System.Collections;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Makes upgrades visible in the world: cranes appear on the pier, the captains' lounge grows on the quay,
    /// a coast guard cutter moors in the harbor, and the lantern glows brighter with a better lens.
    /// Newly built objects "pop" into place with an ease-out-back scale animation (docs/04, formula 6).
    /// </summary>
    public sealed class BaseUpgradeVisuals : MonoBehaviour
    {
        [SerializeField] GameObject[] cranes = new GameObject[0];        // one per Container cranes level
        [SerializeField] GameObject[] loungeStages = new GameObject[0];  // one per Captains' lounge level
        [SerializeField] GameObject recordsAntenna;
        [SerializeField] GameObject coastGuardCutter;
        [SerializeField] Renderer lanternGlass;
        [SerializeField] Color lanternGlow = new Color(1f, 0.784f, 0.38f);
        [SerializeField] float baseGlow = 4f;
        [SerializeField] float buildSeconds = 0.7f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;

        public void Apply(UpgradeState upgrades, bool animate)
        {
            SetLevel(cranes, upgrades.Level(UpgradeId.ContainerCranes), animate);
            SetLevel(loungeStages, upgrades.Level(UpgradeId.CaptainsLounge), animate);
            Show(recordsAntenna, upgrades.HasRecordsTerminal, animate);
            Show(coastGuardCutter, upgrades.Level(UpgradeId.CoastGuardCutter) > 0, animate);

            if (lanternGlass != null)
            {
                block ??= new MaterialPropertyBlock();
                lanternGlass.GetPropertyBlock(block);
                block.SetColor(EmissionId, lanternGlow * (baseGlow * upgrades.LightBudgetMultiplier * upgrades.LightBudgetMultiplier));
                lanternGlass.SetPropertyBlock(block);
            }
        }

        void SetLevel(GameObject[] stages, int level, bool animate)
        {
            for (int i = 0; i < stages.Length; i++) Show(stages[i], i < level, animate);
        }

        void Show(GameObject go, bool visible, bool animate)
        {
            if (go == null || go.activeSelf == visible) return;
            go.SetActive(visible);
            if (visible && animate && isActiveAndEnabled) StartCoroutine(BuildPop(go.transform));
        }

        IEnumerator BuildPop(Transform t)
        {
            Vector3 target = t.localScale;
            for (float time = 0f; time < buildSeconds; time += Time.unscaledDeltaTime)
            {
                t.localScale = target * EaseOutBack(time / buildSeconds);
                yield return null;
            }
            t.localScale = target;
        }

        /// <summary>Formula 6: overshoots ~10% then settles, which reads as "built with a bounce".</summary>
        public static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = x - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
