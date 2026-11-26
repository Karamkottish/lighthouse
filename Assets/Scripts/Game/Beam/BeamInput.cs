using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lighthouse.Game
{
    /// <summary>One frame of beam controls, read once and passed around by value.</summary>
    public readonly struct BeamInputFrame
    {
        public readonly float Turn;          // -1 = turn left (counter-clockwise), +1 = turn right
        public readonly float Focus;         // +1 = narrow (reach further), -1 = widen
        public readonly int ScrollSteps;     // +1 / -1 per wheel notch this frame (sign only)
        public readonly bool HasPointer;
        public readonly Vector2 PointerPosition; // screen pixels
        public readonly bool PointerMoved;

        public BeamInputFrame(float turn, float focus, int scrollSteps, bool hasPointer, Vector2 pointerPosition, bool pointerMoved)
        {
            Turn = turn;
            Focus = focus;
            ScrollSteps = scrollSteps;
            HasPointer = hasPointer;
            PointerPosition = pointerPosition;
            PointerMoved = pointerMoved;
        }
    }

    /// <summary>
    /// Reads keyboard / gamepad / mouse / touch for the beam.
    /// A plain C# class (not a MonoBehaviour): LighthouseBeam creates it in OnEnable and disposes it in OnDisable.
    /// Actions are defined in code: one file, easy to diff, no .inputactions asset to configure.
    /// </summary>
    public sealed class BeamInput : IDisposable
    {
        readonly InputAction turnAction;
        readonly InputAction focusAction;
        readonly InputAction scrollAction;
        Vector2 lastPointer;
        bool hasLastPointer;

        public BeamInput()
        {
            turnAction = new InputAction("Turn", InputActionType.Value);
            turnAction.AddCompositeBinding("1DAxis")
                .With("negative", "<Keyboard>/a")
                .With("positive", "<Keyboard>/d");
            turnAction.AddCompositeBinding("1DAxis")
                .With("negative", "<Keyboard>/leftArrow")
                .With("positive", "<Keyboard>/rightArrow");
            turnAction.AddBinding("<Gamepad>/leftStick/x");

            focusAction = new InputAction("Focus", InputActionType.Value);
            focusAction.AddCompositeBinding("1DAxis")
                .With("negative", "<Keyboard>/s")
                .With("positive", "<Keyboard>/w");
            focusAction.AddCompositeBinding("1DAxis")
                .With("negative", "<Keyboard>/downArrow")
                .With("positive", "<Keyboard>/upArrow");
            focusAction.AddCompositeBinding("1DAxis")
                .With("negative", "<Gamepad>/leftTrigger")
                .With("positive", "<Gamepad>/rightTrigger");

            // Scroll is a per-frame delta. Browsers and operating systems report very different
            // magnitudes (1, 3, 100, 120 per notch...), so we only trust its sign.
            scrollAction = new InputAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");

            turnAction.Enable();
            focusAction.Enable();
            scrollAction.Enable();
        }

        public BeamInputFrame Read()
        {
            float turn = turnAction.ReadValue<float>();
            float focus = focusAction.ReadValue<float>();
            float scroll = scrollAction.ReadValue<float>();
            int scrollSteps = scroll > 0.01f ? 1 : scroll < -0.01f ? -1 : 0;

            // Pointer = mouse on desktop, primary finger on touch screens. One code path for both.
            Pointer pointer = Pointer.current;
            bool hasPointer = pointer != null;
            Vector2 pos = hasPointer ? pointer.position.ReadValue() : default;
            // Not "moved" on the very first frame: an untouched pointer often reports (0,0) = bottom-left corner.
            bool moved = hasPointer && hasLastPointer && (pos - lastPointer).sqrMagnitude > 0.25f;
            lastPointer = pos;
            hasLastPointer = hasPointer;

            return new BeamInputFrame(turn, focus, scrollSteps, hasPointer, pos, moved);
        }

        public void Dispose()
        {
            turnAction.Dispose();
            focusAction.Dispose();
            scrollAction.Dispose();
        }
    }
}
