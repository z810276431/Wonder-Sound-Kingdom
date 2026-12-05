using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WonderSound
{
    public enum GameCommand { Confirm, Cancel, Pause, Interact, Listen, Repeat, Help }
    public sealed partial class InputService : MonoBehaviour
    {
        private InputActionAsset actions;
        private InputAction navigate;
        private InputActionMap music;
        public bool MusicMode { get; private set; }
        private InputActionRebindingExtensions.RebindingOperation rebinding;
        private Vector2 held;
        private float nextDirection;
        private const float InitialDelay = 0.48f;
        private const float RepeatDelay = 0.32f;
        public event Action<Vector2> Navigate;
        public event Action<int> Note;
        public event Action<GameCommand> Command;
        public event Action<bool> GamepadConnectionChanged;
        public event Action<string, string> BindingChanged;
        public bool RepeatDirections = true;
        private int suppressCommandsThroughFrame;
        public bool IsRebinding { get { return rebinding != null; } }
        public void Initialize(string overrides)
        {
            var template = Resources.Load<InputActionAsset>("WonderSound");
            if (template == null) throw new InvalidOperationException("Shared input actions missing.");
            actions = Instantiate(template);
            navigate = actions.FindAction("Navigate", true);
            music = actions.FindActionMap("Music", true);
            learningInput = actions.FindActionMap("Learning", true);
            foreach (InputAction action in actions) if (action.name != "Navigate") action.performed += OnAction;
            if (!string.IsNullOrEmpty(overrides))
            {
                try { actions.LoadBindingOverridesFromJson(overrides); }
                catch (Exception ex) { Debug.LogWarning("Reset invalid input overrides: " + ex.Message); actions.RemoveAllBindingOverrides(); }
            }
            actions.Enable(); music.Disable(); learningInput.Disable();
            InputSystem.onDeviceChange += OnDeviceChange;
        }
        private void OnAction(InputAction.CallbackContext context)
        {
            if (rebinding != null || Time.frameCount <= suppressCommandsThroughFrame) return;
            if (context.action.actionMap == learningInput) { HandleLearningAction(context); return; }
            if (LearningMode && context.control.device is Keyboard) return;
            if (context.action.name == "Up" || context.action.name == "Down" || context.action.name == "Left" || context.action.name == "Right")
            {
                Vector2 direction = context.action.name == "Up" ? Vector2.up : context.action.name == "Down" ? Vector2.down : context.action.name == "Left" ? Vector2.left : Vector2.right;
                if (Navigate != null) Navigate(direction);
                return;
            }
            if (context.action.actionMap == music)
            {
                int note;
                if (MusicMode && int.TryParse(context.action.name.Substring(4), out note) && Note != null) Note(note - 1);
                return;
            }
            if (MusicMode && context.control.device is Gamepad)
            {
                string control = context.control.name;
                if (control == "buttonSouth" || control == "buttonEast" || control == "buttonWest" || control == "buttonNorth" ||
                    control == "leftShoulder" || control == "rightShoulder" || control == "leftTrigger" || control == "rightTrigger") return;
            }
            GameCommand command;
            if (Enum.TryParse(context.action.name, out command) && Command != null) Command(command);
        }
        private void Update()
        {
            if (actions == null) return;
            if (rebinding != null)
            {
                if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                    (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)) rebinding.Cancel();
                return;
            }
            Vector2 raw = navigate.ReadValue<Vector2>();
            Vector2 direction = raw.sqrMagnitude < 0.36f ? Vector2.zero : Mathf.Abs(raw.x) > Mathf.Abs(raw.y) ? new Vector2(Mathf.Sign(raw.x), 0) : new Vector2(0, Mathf.Sign(raw.y));
            if (direction == Vector2.zero) { held = direction; return; }
            if (direction != held)
            {
                held = direction; nextDirection = Time.unscaledTime + InitialDelay;
                if (Navigate != null) Navigate(direction);
            }
            else if (RepeatDirections && Time.unscaledTime >= nextDirection)
            {
                nextDirection = Time.unscaledTime + RepeatDelay;
                if (Navigate != null) Navigate(direction);
            }
        }
        public void SetMusicMode(bool enabled)
        {
            if (enabled && LearningMode) SetLearningMode(false);
            if (MusicMode == enabled) return;
            MusicMode = enabled;
            if (music == null) return;
            if (enabled) music.Enable(); else music.Disable();
            held = Vector2.zero;
        }
        public string BindingLabel(string name)
        {
            var action = actions.FindAction(name, true);
            return action.GetBindingDisplayString();
        }
        public void Rebind(string name)
        {
            if (rebinding != null) return;
            InputAction action = actions.FindAction(name, true);
            // One custom slot can be a keyboard key or gamepad button. Factory bindings stay available.
            int slot = action.bindings.Count - 1;
            if (action.bindings[slot].name != "Custom") throw new InvalidOperationException("Missing custom binding slot.");
            actions.Disable();
            rebinding = action.PerformInteractiveRebinding(slot)
                .WithControlsHavingToMatchPath("<Keyboard>/*")
                .WithControlsHavingToMatchPath("<Gamepad>/*")
                .WithControlsExcluding("<Pointer>")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .OnPotentialMatch(operation =>
                {
                    InputControl control = operation.selectedControl;
                    if (control == null) return;
                    string path = control.path.ToLowerInvariant();
                    bool reserved = path.Contains("arrow") || path.Contains("enter") || path.Contains("escape") || path.Contains("dpad") || path.Contains("stick") || path.Contains("buttonsouth") || path.Contains("buttoneast") || path.Contains("/start") || (control.device is Keyboard && (System.Text.RegularExpressions.Regex.IsMatch(control.name, "^[1-8]$") || System.Text.RegularExpressions.Regex.IsMatch(control.name, "^numpad[1-8]$")));
                    bool conflict = false;
                    foreach (InputAction other in actions)
                        if (other != action)
                            foreach (InputControl bound in other.controls) if (bound == control) conflict = true;
                    if (reserved || conflict)
                    {
                        operation.RemoveCandidate(control);
                        if (BindingChanged != null) BindingChanged(reserved ? "rebind_reserved" : "rebind_conflict", null);
                    }
                    else operation.Complete();
                })
                .OnComplete(operation => FinishRebind(operation, "rebind_success"))
                .OnCancel(operation => FinishRebind(operation, "rebind_cancel"));
            rebinding.Start();
        }
        private void FinishRebind(InputActionRebindingExtensions.RebindingOperation operation, string message)
        {
            operation.Dispose(); rebinding = null; suppressCommandsThroughFrame = Time.frameCount + 1; actions.Enable();
            if (!MusicMode) music.Disable();
            if (!LearningMode) learningInput.Disable();
            // Start a small release guard so the captured key cannot activate a menu item.
            nextDirection = Time.unscaledTime + InitialDelay;
            if (BindingChanged != null) BindingChanged(message, actions.SaveBindingOverridesAsJson());
        }
        public string ResetBindings() { actions.RemoveAllBindingOverrides(); return actions.SaveBindingOverridesAsJson(); }
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad) || GamepadConnectionChanged == null) return;
            if (change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed) GamepadConnectionChanged(false);
            else if (change == InputDeviceChange.Reconnected || change == InputDeviceChange.Added) GamepadConnectionChanged(true);
        }
        private void OnDestroy()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            if (rebinding != null) rebinding.Dispose();
            if (actions == null) return;
            foreach (InputAction action in actions) if (action.name != "Navigate") action.performed -= OnAction;
            actions.Disable(); Destroy(actions);
        }
    }
}
