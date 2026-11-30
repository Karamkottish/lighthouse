using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Lighthouse.Game
{
    /// <summary>
    /// Keeps Lighthouse smooth on any device (M11, docs/11).
    /// 1. Frame rate per platform: phones/tablets (native) 60 FPS (Unity's mobile default is only 30) and never dim the
    ///    screen mid-game; browsers follow the display (-1); desktops use vsync. Battery saver: 30 FPS everywhere.
    /// 2. Adaptive resolution (formula 1): a feedback loop on the smoothed frame time. Too slow for 2 s → render the 3D
    ///    scene at 10% lower resolution (min 60%); comfortably fast for 6 s → creep back up by 5%. The dead band between
    ///    the two thresholds and the different waiting times (hysteresis) stop it from flickering up and down.
    ///    UI Toolkit draws on top at full resolution, so text stays sharp.
    /// 3. Last resort: still slow at 60% → switch Graphics to Low once and say so.
    /// </summary>
    public sealed class PerformanceGovernor : MonoBehaviour
    {
        [SerializeField] float minRenderScale = 0.6f;
        [SerializeField] float maxRenderScale = 1f;
        [SerializeField] float stepDown = 0.1f;
        [SerializeField] float stepUp = 0.05f;
        [Tooltip("Ignore the first seconds (loading, shader warm-up) before judging.")]
        [SerializeField] float warmupSeconds = 5f;

        UniversalRenderPipelineAsset urp;
        float originalScale = 1f;
        float average = 1f / 60f, slowFor, fastFor, settle;

        /// <summary>Current 3D render scale (1 = full resolution). Shown in the F3 overlay.</summary>
        public static float RenderScale { get; private set; } = 1f;
        public static int TargetFps { get; private set; } = 60;

        static bool IsMobileApp => Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;

        void OnEnable()
        {
            urp = UniversalRenderPipeline.asset;
            if (urp != null) originalScale = urp.renderScale;
            settle = warmupSeconds;
            ApplyFrameRate();
            GameSettingsService.Changed += ApplyFrameRate;
        }

        void OnDisable()
        {
            GameSettingsService.Changed -= ApplyFrameRate;
            if (urp != null) urp.renderScale = originalScale;   // the asset is shared: never leave the editor at 60%
            RenderScale = 1f;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        void ApplyFrameRate()
        {
            bool saver = GameSettingsService.Current.BatterySaver;
            TargetFps = saver ? 30 : 60;
            if (IsMobileApp)
            {
                QualitySettings.vSyncCount = 0;                       // mobile: targetFrameRate is what counts
                Application.targetFrameRate = TargetFps;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;        // no screen dimming while guiding ships
            }
            else if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                Application.targetFrameRate = saver ? 30 : -1;        // -1: the browser's display rate (requestAnimationFrame)
            }
            else
            {
                Application.targetFrameRate = -1;
                QualitySettings.vSyncCount = saver ? 2 : 1;           // every 2nd refresh = 30 FPS on a 60 Hz screen
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.25f) return;                       // ignore hitches (loading, alt-tab)
            average += (dt - average) * (1f - Mathf.Exp(-dt / 0.5f)); // the same moving average as the F3 overlay

            if (settle > 0f) { settle -= dt; return; }
            if (!GameSettingsService.Current.AutoQuality || urp == null || Time.timeScale == 0f) { slowFor = fastFor = 0f; return; }

            float budget = 1f / TargetFps;
            if (average > budget * 1.05f) { slowFor += dt; fastFor = 0f; }
            else if (average < budget * 0.75f) { fastFor += dt; slowFor = 0f; }
            else { slowFor = 0f; fastFor = 0f; }                      // the dead band: "good enough", change nothing

            if (slowFor > 2f)
            {
                slowFor = 0f;
                settle = 1.5f;                                        // give the change time to show in the average
                if (urp.renderScale > minRenderScale + 0.001f)
                    SetScale(urp.renderScale - stepDown);
                else if (GameSettingsService.Current.Graphics == Lighthouse.Core.GraphicsQuality.High)
                {
                    GameSettingsService.Current.Graphics = Lighthouse.Core.GraphicsQuality.Low;
                    GameSettingsService.Save();
                    SettingsMenu.ShowCaption("Switched to Low graphics for smoother play (MENU to change).");
                }
            }
            else if (fastFor > 6f)
            {
                fastFor = 0f;
                if (urp.renderScale < maxRenderScale - 0.001f) SetScale(urp.renderScale + stepUp);
            }
        }

        void SetScale(float value)
        {
            urp.renderScale = Mathf.Clamp(value, minRenderScale, maxRenderScale);
            RenderScale = urp.renderScale;
        }

    }
}
