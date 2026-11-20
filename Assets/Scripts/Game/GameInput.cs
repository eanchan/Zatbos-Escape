using LetterPlatformer.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = LetterPlatformer.Sim.PlayerInput;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// Gameplay bindings (keyboard + gamepad), built in code. Presses are latched every frame and handed to the next
    /// simulation step by <see cref="Consume"/>, so a quick tap is never lost between fixed steps.
    /// </summary>
    public sealed class GameInput : System.IDisposable
    {
        private readonly InputAction _move, _jump, _shift, _down, _restart, _pause;
        private bool _jumpLatch, _shiftLatch, _restartLatch;

        public GameInput()
        {
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");
            _move.AddBinding("<Gamepad>/dpad");
            _jump = Button("<Keyboard>/space", "<Keyboard>/w", "<Keyboard>/upArrow", "<Keyboard>/z", "<Gamepad>/buttonSouth");
            _shift = Button("<Keyboard>/leftShift", "<Keyboard>/rightShift", "<Keyboard>/x", "<Keyboard>/k",
                "<Gamepad>/buttonWest", "<Gamepad>/rightShoulder");
            _down = Button("<Keyboard>/s", "<Keyboard>/downArrow");
            _restart = Button("<Keyboard>/r", "<Gamepad>/buttonNorth");
            _pause = Button("<Keyboard>/escape", "<Keyboard>/p", "<Gamepad>/start");
            foreach (var a in new[] { _move, _jump, _shift, _down, _restart, _pause }) a.Enable();
        }

        private static InputAction Button(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

        public bool PausePressed => _pause.WasPressedThisFrame();

        /// <summary>Call once per rendered frame.</summary>
        public void Poll()
        {
            if (_jump.WasPressedThisFrame()) _jumpLatch = true;
            if (_shift.WasPressedThisFrame()) _shiftLatch = true;
            if (_restart.WasPressedThisFrame()) _restartLatch = true;
        }

        public void ClearLatches() => _jumpLatch = _shiftLatch = _restartLatch = false;

        /// <summary>Input for one simulation step; clears the latched presses.</summary>
        public PlayerInput Consume()
        {
            Vector2 m = _move.ReadValue<Vector2>();
            var input = new PlayerInput
            {
                MoveX = Mathf.Abs(m.x) > 0.3f ? Mathf.Sign(m.x) : 0f,
                Down = _down.IsPressed() || m.y < -0.6f,
                JumpHeld = _jump.IsPressed(),
                JumpPressed = _jumpLatch,
                ShiftPressed = _shiftLatch,
                RestartPressed = _restartLatch,
            };
            ClearLatches();
            return input;
        }

        public void Dispose()
        {
            foreach (var a in new[] { _move, _jump, _shift, _down, _restart, _pause }) a.Dispose();
        }
    }
}
