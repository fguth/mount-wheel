using Microsoft.Xna.Framework.Input;

namespace MountSelector
{
    // Read the host's input snapshot without registering or swallowing a hotkey.
    // GW2 must receive this same key for chat and Disable Action Camera.
    internal sealed class WheelInput
    {
        private Trigger _source;
        private Keys _key;
        private bool _ready;

        internal static bool SupportedPrimary(Keys key) =>
            (key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9) ||
            (key >= Keys.F1 && key <= Keys.F12) || (key >= Keys.NumPad0 && key <= Keys.NumPad9) ||
            (key >= Keys.OemSemicolon && key <= Keys.OemTilde) ||
            (key >= Keys.OemOpenBrackets && key <= Keys.OemQuotes) || key == Keys.OemBackslash ||
            key == Keys.Add || key == Keys.Subtract || key == Keys.Multiply;

        // An MMO mouse may send additional function keys. Hold is input only.
        internal static bool SupportedHold(Keys key) => SupportedPrimary(key) ||
            (key >= Keys.F13 && key <= Keys.F24) || key == Keys.Decimal || key == Keys.Divide ||
            key == Keys.Insert || key == Keys.Home || key == Keys.End || key == Keys.Delete ||
            key == Keys.PageUp || key == Keys.PageDown || key == Keys.Space ||
            key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down;

        internal void Reset() => _ready = false;

        internal bool Read(Trigger source, Keys key, MouseState mouse, KeyboardState keyboard,
                           bool available, bool typing, bool modified, out bool held)
        {
            held = source switch
            {
                Trigger.MiddleButton => mouse.MiddleButton == ButtonState.Pressed,
                Trigger.Mouse4 => mouse.XButton1 == ButtonState.Pressed,
                Trigger.Mouse5 => mouse.XButton2 == ButtonState.Pressed,
                Trigger.Keyboard => SupportedHold(key) && keyboard.IsKeyDown(key),
                _ => false
            };
            // A modifier, chat or rebinding must cancel a gesture, never look
            // like releasing over a mount. Wheel.Step requires a fresh up to rearm.
            bool ready = available && !typing && (source != Trigger.Keyboard ||
                (SupportedHold(key) && !modified && !keyboard.IsKeyDown(Keys.LeftWindows) &&
                 !keyboard.IsKeyDown(Keys.RightWindows)));
            bool same = _source == source && (source != Trigger.Keyboard || _key == key);
            // A single observed up after an interruption is enough to rearm.
            // A button that was already held still cannot start a gesture.
            bool valid = ready && same && (_ready || !held);
            _ready = ready;
            _source = source;
            _key = key;
            return valid;
        }
    }
}
