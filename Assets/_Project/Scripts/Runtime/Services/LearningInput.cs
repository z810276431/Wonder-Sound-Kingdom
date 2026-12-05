using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WonderSound
{
    public enum LearningInputCommand { Submit, Space, Delete, Focus, Help, Listen, Read, Cancel }
    public sealed partial class InputService
    {
        private InputActionMap learningInput;
        public bool LearningMode { get; private set; }
        public event Action<char> Letter;
        public event Action<LearningInputCommand> LearningCommand;
        public void SetLearningMode(bool enabled)
        {
            if (LearningMode == enabled) return;
            if (enabled) SetMusicMode(false);
            LearningMode = enabled;
            if (learningInput != null) { if (enabled) learningInput.Enable(); else learningInput.Disable(); }
            held = Vector2.zero;
            // A key that opened this page must not also type/submit in the new mode.
            suppressCommandsThroughFrame = Time.frameCount;
        }
        private void HandleLearningAction(InputAction.CallbackContext context)
        {
            if (!LearningMode) return;
            string name = context.action.name;
            if (name.StartsWith("Letter", StringComparison.Ordinal)) { if (Letter != null) Letter(char.ToLowerInvariant(name[name.Length - 1])); return; }
            if (name.StartsWith("Digit", StringComparison.Ordinal)) { if (Letter != null) Letter(name[name.Length - 1]); return; }
            LearningInputCommand command;
            if (Enum.TryParse(name, out command) && LearningCommand != null) LearningCommand(command);
        }
    }
}
