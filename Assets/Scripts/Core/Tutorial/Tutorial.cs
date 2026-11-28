using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    /// <summary>What finishes a tutorial step: the player pressing Next, or actually doing the thing.</summary>
    public enum TutorialGoal
    {
        Next,           // read it, press Next
        ShipWaiting,    // L1: a ship has stopped at a buoy
        DossierOpened,  // L1: the player opened a ship's papers
        Decided,        // L1: approve or deny
        AimBeam,        // L2: swing the beam AimDegrees in total
        FocusBeam,      // L2: change the spread FocusDegrees in total
        LightShip,      // L2: keep a ship lit LitSeconds in total
        RockNoticed,    // L2: a captain noticed a rock in the light
        SoundHorn,      // L2: blow the foghorn
    }

    /// <summary>One coach-card: a title, a short text (with a touch-screen variant), a goal and what to point at.</summary>
    public sealed class TutorialStep
    {
        public string Title;
        public string Body;
        /// <summary>Optional text for touch screens ("tap" instead of "click", no keyboard keys).</summary>
        public string BodyTouch;
        public TutorialGoal Goal = TutorialGoal.Next;
        /// <summary>"" = nothing, "ship" = the first relevant ship in the world, otherwise a UI element name.</summary>
        public string Target = "";

        public string BodyFor(bool touch) => touch && !string.IsNullOrEmpty(BodyTouch) ? BodyTouch : Body;
    }

    /// <summary>The two tutorials: Level 1 by sunlight, Level 2 by lamplight. Plain data, easy to edit.</summary>
    public static class TutorialScripts
    {
        public static List<TutorialStep> Level1() => new List<TutorialStep>
        {
            new TutorialStep
            {
                Title = "Good morning, keeper",
                Body = "By day the lighthouse is also the harbor's customs office. Ships stop at the yellow buoys and wait for you: let them in, or send them away.",
            },
            new TutorialStep
            {
                Title = "The Harbor Bulletin",
                Body = "These are today's rules. Every decision you make is checked against them, so read them first.",
                BodyTouch = "These are today's rules. Every decision is checked against them. Tap BULLETIN at the top to open or close them any time.",
                Target = "bulletin",
            },
            new TutorialStep
            {
                Title = "A ship is coming",
                Body = "Its marker shows ? while it sails in. Wait until it stops at a buoy: the marker turns into a yellow !",
                Goal = TutorialGoal.ShipWaiting, Target = "ship",
            },
            new TutorialStep
            {
                Title = "Open its papers",
                Body = "Click the ship or its ! marker.",
                BodyTouch = "Tap the ship or its ! marker.",
                Goal = TutorialGoal.DossierOpened, Target = "ship",
            },
            new TutorialStep
            {
                Title = "Check the papers",
                Body = "Compare each line with the bulletin: the captain's licence date, crew aboard vs the registered capacity, the cargo, and the request (dock or transit). One broken rule is enough to deny.",
                Target = "dossier",
            },
            new TutorialStep
            {
                Title = "Your decision",
                Body = "APPROVE if everything is in order, DENY if anything breaks a rule. Keyboard: Y or N.",
                BodyTouch = "Tap APPROVE if everything is in order, DENY if anything breaks a rule.",
                Goal = TutorialGoal.Decided, Target = "approve-button",
            },
            new TutorialStep
            {
                Title = "Fees and fines",
                Body = "Right calls earn port fees, wrong ones cost fines. Captains won't wait forever (the green bar), so don't dawdle. Spend your money in the UPGRADE SHOP. That's it: good luck!",
                Target = "money-label",
            },
        };

        public static List<TutorialStep> Level2() => new List<TutorialStep>
        {
            new TutorialStep
            {
                Title = "The night watch",
                Body = "Tonight the captains can only see what your beam lights up. Ships are on their way, so let's warm up first.",
            },
            new TutorialStep
            {
                Title = "Swing the beam",
                Body = "Move the mouse over the sea (or use A / D) and the lamp follows.",
                BodyTouch = "Drag a finger across the sea and the lamp follows.",
                Goal = TutorialGoal.AimBeam,
            },
            new TutorialStep
            {
                Title = "Focus the light",
                Body = "Scroll the wheel (or W / S). Narrow reaches far, wide lights up what's close.",
                BodyTouch = "Slide WIDE ↔ FAR. Narrow reaches far, wide lights up what's close.",
                Goal = TutorialGoal.FocusBeam, Target = "focus-slider",
            },
            new TutorialStep
            {
                Title = "Light the ship",
                Body = "Here comes the first ship. Keep your beam on it: the gold ring around its marker means the captain can see.",
                Goal = TutorialGoal.LightShip, Target = "ship",
            },
            new TutorialStep
            {
                Title = "Show them the rocks",
                Body = "Light the rocks ahead of the ship. They glint blue when the captain spots them, and the ship steers around them.",
                Goal = TutorialGoal.RockNoticed, Target = "ship",
            },
            new TutorialStep
            {
                Title = "Watch the crew",
                Body = "The marker shows the crew's mood: cyan is calm, orange-red is panic, and !! means frozen. Light a frozen ship to get it moving again.",
                Target = "ship",
            },
            new TutorialStep
            {
                Title = "The foghorn",
                Body = "The horn calms crews near the tower. Press Space or HORN now.",
                BodyTouch = "The horn calms crews near the tower. Tap HORN now.",
                Goal = TutorialGoal.SoundHorn, Target = "horn-button",
            },
            new TutorialStep
            {
                Title = "Bring them home",
                Body = "Guide every ship into the harbor. Lose 3 hulls and the night restarts, with the same rocks, so you'll know where they are.",
            },
        };
    }

    /// <summary>
    /// Where the player is in a tutorial. The game REPORTS what happened (an event, an angle swept, seconds lit);
    /// this class decides when a step is done. Pure logic, so it's testable without Unity.
    /// </summary>
    public sealed class TutorialProgress
    {
        public const float AimDegrees = 60f;     // total |Δyaw| needed: "swing it around a bit"
        public const float FocusDegrees = 20f;   // total |Δspread| needed
        public const float LitSeconds = 1.5f;    // total time a ship must be lit

        readonly List<TutorialStep> steps;
        float accumulated;

        public TutorialProgress(List<TutorialStep> steps)
        {
            this.steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        public int Index { get; private set; }
        public int Count => steps.Count;
        public bool IsFinished => Index >= steps.Count;
        public TutorialStep Current => IsFinished ? null : steps[Index];
        /// <summary>0 … 1 progress on a measured goal (aim, focus, lit), for a little progress bar.</summary>
        public float GoalProgress { get; private set; }

        public event Action StepChanged;

        /// <summary>The Next button. Only advances steps whose goal is Next (action steps wait for the action).</summary>
        public void Next()
        {
            if (Current != null && Current.Goal == TutorialGoal.Next) Advance();
        }

        /// <summary>Something happened in the game. Advances if it's what the current step is waiting for.</summary>
        public void Report(TutorialGoal what)
        {
            if (Current != null && Current.Goal == what) Advance();
        }

        /// <summary>Report a measured amount (degrees swept, degrees of focus, seconds lit). |amount| is accumulated.</summary>
        public void ReportAmount(TutorialGoal what, float amount)
        {
            if (Current == null || Current.Goal != what) return;
            float needed = what == TutorialGoal.AimBeam ? AimDegrees : what == TutorialGoal.FocusBeam ? FocusDegrees : LitSeconds;
            accumulated += Math.Abs(amount);
            GoalProgress = Math.Min(1f, accumulated / needed);
            if (accumulated >= needed) Advance();
        }

        public void Skip()
        {
            Index = steps.Count;
            StepChanged?.Invoke();
        }

        void Advance()
        {
            Index++;
            accumulated = 0f;
            GoalProgress = 0f;
            StepChanged?.Invoke();
        }
    }
}
