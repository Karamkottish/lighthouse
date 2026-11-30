using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// Two tiny UI animations (M9, docs/09), done the web way: add a class, and let a USS transition animate the change.
    /// - Pop: briefly scale an element up (a number just changed: look here).
    /// - ShowSliding: un-hide an element, then add "slide-in" one frame later so the transition has a start state to animate FROM
    ///   (the same trick as adding a class in requestAnimationFrame after setting display in JavaScript).
    /// </summary>
    public static class UiAnim
    {
        public static void Pop(VisualElement e)
        {
            if (e == null) return;
            e.AddToClassList("pop");
            e.schedule.Execute(() => e.RemoveFromClassList("pop")).StartingIn(140);
        }

        public static void ShowSliding(VisualElement e)
        {
            if (e == null) return;
            e.RemoveFromClassList("slide-in");
            e.RemoveFromClassList("hidden");
            e.schedule.Execute(() => e.AddToClassList("slide-in")).StartingIn(16);
        }

        public static void Hide(VisualElement e)
        {
            if (e == null) return;
            e.AddToClassList("hidden");
            e.RemoveFromClassList("slide-in");
        }
    }
}
