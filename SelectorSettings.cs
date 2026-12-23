using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Blish_HUD.Graphics.UI;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using Quoxdoo.UI;
using Microsoft.Xna.Framework.Input;

namespace MountSelector
{
    internal sealed class SelectorSettings : View
    {
        private readonly Preferences _prefs;
        private readonly Func<IReadOnlyCollection<string>> _current;
        private readonly Func<WheelArt> _art;
        private Panel _panel;

        internal SelectorSettings(Preferences prefs, Func<IReadOnlyCollection<string>> current, Func<WheelArt> art)
        { _prefs = prefs; _current = current; _art = art; }

        protected override void Build(Container buildPanel)
        {
            // Blish 1.3 gives the settings view 700 x 277 logical pixels.
            _panel = new Panel { Size = new Point(668, 272), Parent = buildPanel };
            var wheel = new Tab("Wheel", 0, 72) { Parent = _panel };
            var behavior = new Tab("Behavior", 78, 90) { Parent = _panel };
            var shortcuts = new Tab("Shortcuts", 174, 104) { Parent = _panel };
            var editor = new WheelEditor(_prefs, _current, _art) { Location = new Point(0, 36), Parent = _panel };
            var actions = new BehaviorPanel(_prefs, _current) { Location = editor.Location, Parent = _panel };
            var options = new OptionsPanel(_prefs, _current) { Location = editor.Location, Parent = _panel };
            var auto = new PixelCheckbox
            {
                Text = "Use account mounts", Location = new Point(358, 9),
                Checked = _prefs.List.Value == MountList.Automatic, Parent = _panel,
                BasicTooltipText = "Fade locked mounts using Blish account and unlocks access."
            };
            auto.CheckedChanged += (s, e) => _prefs.List.Value = auto.Checked ? MountList.Automatic : MountList.Manual;
            var reset = new PixelButton
            {
                Text = "Reset order", Location = new Point(546, 3), Width = 120, Parent = _panel,
                BasicTooltipText = "Reset positions only. Keep selections and keys."
            };
            reset.Click += (s, e) => editor.ResetOrder();

            void Select(Tab selected)
            {
                wheel.Selected = editor.Visible = auto.Visible = reset.Visible = selected == wheel;
                behavior.Selected = actions.Visible = selected == behavior;
                shortcuts.Selected = options.Visible = selected == shortcuts;
            }
            wheel.Click += (s, e) => Select(wheel);
            behavior.Click += (s, e) => Select(behavior);
            shortcuts.Click += (s, e) => Select(shortcuts);
            Select(wheel);
        }

        private sealed class Tab : Control
        {
            private readonly string _title;
            internal bool Selected;

            internal Tab(string title, int left, int width)
            {
                _title = title;
                SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
                Location = new Point(left, 0);
                Size = new Point(width, 32);
            }

            protected override void Paint(SpriteBatch batch, Rectangle bounds)
            {
                var color = Selected || MouseOver ? new Color(255, 221, 158) : Color.White * .8f;
                float ui = GameService.Graphics.UIScaleMultiplier;
                var area = PixelText.Bounds(this, ui);
                var font = PixelText.Fit(_title, PixelText.Font(16, ui), area.Width);
                PixelText.Draw(batch, this, _title, font, area, color, HorizontalAlignment.Center);
                batch.DrawOnCtrl(this, ContentService.Textures.Pixel,
                    PixelText.Rect(this, new Rectangle(0, Height - 2, Width, 2), ui),
                    color * (Selected ? 1 : .16f));
            }
        }

        protected override void Unload()
        {
            _panel?.Dispose();
            _panel = null;
            base.Unload();
        }

        private sealed class BehaviorPanel : Panel
        {
            private readonly Func<IReadOnlyCollection<string>> _current;
            private IReadOnlyCollection<string> _account;
            private readonly PixelDropdown _tap;

            internal BehaviorPanel(Preferences prefs, Func<IReadOnlyCollection<string>> current)
            {
                _current = current;
                Size = new Point(668, 236);
                Toggle("Contextual mounts", 0, prefs.Contextual,
                    "Filter for WvW, water and flight.\nCombat limits always apply.");
                var ids = new[] { "", "first", "last" }.Concat(MountBindings.ControlOrder.Select(m => m.Id)).ToArray();
                _tap = new PixelDropdown { Location = new Point(83, 70), Width = 175, Parent = this };
                _tap.Items.Add("Off");
                _tap.Items.Add("First on wheel");
                _tap.Items.Add("Last used");
                foreach (var mount in MountBindings.ControlOrder) _tap.Items.Add(mount.Name);
                _tap.SelectedItem = _tap.Items[Math.Max(0, Array.IndexOf(ids, prefs.QuickTap.Value))];
                _tap.ValueChanged += (s, e) =>
                {
                    int index = _tap.Items.IndexOf(_tap.SelectedItem);
                    if (index >= 0) prefs.QuickTap.Value = ids[index];
                    FadeSelection(index);
                };
                TextAt("Quick tap", 10, 70, 71, 26);
                Description("Tap on foot to ride a favorite. Hold to choose.", 58);
                Toggle("Last mount in center", 116, prefs.CenterLast,
                    "On foot, release in the center to ride again.");
                Toggle("Action Camera", 174, prefs.ActionCamera,
                    "Bind your Hold key or button to Disable Action Camera in GW2.");
            }

            public override void UpdateContainer(GameTime gameTime)
            {
                base.UpdateContainer(gameTime);
                var account = _current();
                if (account == _account) return;
                _account = account;
                // Blish draws all popup items in the same color. Mark locked
                // entries there and dim the selected value without losing its ID.
                int selected = _tap.Items.IndexOf(_tap.SelectedItem);
                for (int i = 0; i < MountBindings.ControlOrder.Length; i++)
                {
                    var mount = MountBindings.ControlOrder[i];
                    _tap.Items[i + 3] = mount.Name + (WheelLayout.IsLocked(mount, account) ? " (locked)" : "");
                }
                if (selected >= 0) _tap.SelectedItem = _tap.Items[selected];
                FadeSelection(selected);
            }

            private void FadeSelection(int index) => _tap.Opacity = index >= 3 &&
                WheelLayout.IsLocked(MountBindings.ControlOrder[index - 3], _account) ? .5f : 1f;

            private void Toggle(string title, int y, Blish_HUD.Settings.SettingEntry<bool> setting, string help)
            {
                var box = new PixelCheckbox
                {
                    Text = title, Location = new Point(10, y + 17), Checked = setting.Value, Parent = this
                };
                box.CheckedChanged += (s, e) => setting.Value = box.Checked;
                Description(help, y);
            }

            private void Description(string text, int y) => TextAt(text, 265, y, 398, 56);

            private void TextAt(string text, int x, int y, int width, int height)
            {
                _ = new PixelLabel()
                {
                    Location = new Point(x, y), Size = new Point(width, height), Text = text, WrapText = true,
                    ShowShadow = true, VerticalAlignment = VerticalAlignment.Middle,
                    TextColor = new Color(226, 222, 205), Parent = this
                };
            }
        }

        private sealed class OptionsPanel : Panel
        {
            private readonly Preferences _prefs;
            private readonly Dictionary<Mount, KeybindingAssigner> _edit = new Dictionary<Mount, KeybindingAssigner>();
            private readonly StandardButton _read, _apply, _cancel;
            private readonly StandardButton _setKey;
            private readonly Label _status, _help, _keyTip;
            private readonly PixelDropdown _hold;
            private KeybindingAssignmentWindow _capture;
            private readonly KeybindingAssigner _dismount;
            private readonly Func<IReadOnlyCollection<string>> _current;
            private IReadOnlyCollection<string> _account;
            private Task<Profile> _reading;
            private bool _review;

            internal OptionsPanel(Preferences prefs, Func<IReadOnlyCollection<string>> current)
            {
                _prefs = prefs;
                _current = current;
                Size = new Point(668, 236);
                _hold = Choice("Hold", 10, 6, 150, new[] { "Middle mouse", "Mouse 4", "Mouse 5", "Keyboard" },
                    (int)prefs.Button.Value, i =>
                    {
                        prefs.Button.Value = (Trigger)i;
                        ShowHold();
                        Validate();
                    });
                var sizes = new[] { WheelSize.Compact, WheelSize.Regular, WheelSize.Large };
                Choice("Size", 209, 6, 115, new[] { "Compact", "Regular", "Large" },
                    Array.IndexOf(sizes, prefs.Size.Value), i => prefs.Size.Value = sizes[i]);
                var motion = Check("Animate wheel", 10, 45, prefs.Motion.Value);
                motion.CheckedChanged += (s, e) => prefs.Motion.Value = motion.Checked;
                _help = Line(10, 76, 351, 52);
                _help.WrapText = true;
                _help.TextColor = new Color(226, 222, 205);
                _help.Text = "Press to dismount. Hold to switch.\nAim at a mount and release to ride.";
                _setKey = Button("Set hold key", 10, 74, 188, AssignHold);
                _setKey.BasicTooltipText = "Choose one key without Ctrl, Alt or Shift.";
                _keyTip = Line(10, 102, 351, 26);
                _keyTip.TextColor = _help.TextColor;
                _keyTip.Text = "Use a free key or Disable Action Camera.";
                ShowHold();
                _read = Button("Read latest export", 10, 137, 165, Read);
                _read.BasicTooltipText = "Reads the newest GW2 Control Options export.";
                _apply = Button("Apply", 181, 137, 86, () => Finish(true));
                _cancel = Button("Cancel", 273, 137, 88, () => Finish(false));
                _status = Line(10, 170, 351, 62);
                _status.WrapText = true;
                _status.Text = HoldProblem() ?? "Export from GW2 or double-click a key to edit.";
                const int x = 377, row = 23;
                for (int i = 0; i < MountBindings.ControlOrder.Length; i++)
                {
                    var m = MountBindings.ControlOrder[i];
                    int y = 4 + (i + 1) * row;
                    var editor = new KeybindingAssigner(Copy(prefs.KeysByMount[m].Value))
                    {
                        Location = new Point(x, y), Size = new Point(289, 21), NameWidth = 124,
                        KeyBindingName = m.Name, BasicTooltipText = "Double-click to match GW2.", Parent = this
                    };
                    editor.BindingChanged += (s, e) => EditShortcut(editor, prefs.KeysByMount[m]);
                    _edit[m] = editor;
                }
                _dismount = new KeybindingAssigner(Copy(prefs.Dismount.Value))
                {
                    Location = new Point(x, 4), Size = new Point(289, 21), NameWidth = 124,
                    KeyBindingName = "Mount/Dismount", Parent = this,
                    BasicTooltipText = "Fallback for mounts without a shortcut."
                };
                _dismount.BindingChanged += (s, e) => EditShortcut(_dismount, prefs.Dismount);
                _apply.Visible = _cancel.Visible = false;
                Sync();
            }

            private string HoldProblem() => _prefs.Button.Value == Trigger.Keyboard
                ? _prefs.HoldProblem(_prefs.HoldKey.Value) : null;

            private void ShowHold()
            {
                _setKey.Visible = _keyTip.Visible = _prefs.Button.Value == Trigger.Keyboard;
                _help.Visible = !_setKey.Visible;
                var key = _prefs.HoldKey.Value;
                _setKey.Text = WheelInput.SupportedHold(key)
                    ? "Change key · " + KeysUtil.GetFriendlyName(key) : "Set hold key";
            }

            private void AssignHold()
            {
                if (_capture != null) return;
                var dialog = new KeybindingAssignmentWindow("Hold", ModifierKeys.None, _prefs.HoldKey.Value)
                    { Parent = GameService.Graphics.SpriteScreen };
                _capture = dialog;
                dialog.AssignmentCanceled += (s, e) => _capture = null;
                dialog.AssignmentAccepted += (s, e) =>
                {
                    _capture = null;
                    var key = dialog.PrimaryKey;
                    if (dialog.ModifierKeys != ModifierKeys.None)
                        _status.Text = "Choose one key without Ctrl, Alt or Shift.";
                    else if (key != Keys.None && _prefs.HoldProblem(key) is string error)
                        _status.Text = error;
                    else
                    {
                        _prefs.HoldKey.Value = key;
                        ShowHold();
                        Validate();
                    }
                };
                dialog.Show();
            }

            protected override void DisposeControl()
            {
                _capture?.Dispose();
                _capture = null;
                base.DisposeControl();
            }

            private void Sync()
            {
                var account = _current();
                if (account == _account) return;
                _account = account;
                foreach (var pair in _edit)
                {
                    bool locked = WheelLayout.IsLocked(pair.Key, account);
                    pair.Value.Opacity = locked ? .42f : 1f;
                    pair.Value.BasicTooltipText = locked ? "Locked on this account." : "Double-click to match GW2.";
                }
            }

            private static KeyBinding Copy(KeyBinding key) => new KeyBinding(key.ModifierKeys, key.PrimaryKey);

            private void EditShortcut(KeybindingAssigner editor, Blish_HUD.Settings.SettingEntry<KeyBinding> saved)
            {
                if (_review)
                {
                    CheckPreview();
                    return;
                }
                if (UsesHold(editor))
                {
                    editor.KeyBinding = Copy(saved.Value);
                    _status.Text = "Key already used for Hold. Choose another.";
                    return;
                }
                saved.Value = Copy(editor.KeyBinding);
                Validate();
            }

            private bool UsesHold(KeybindingAssigner editor) =>
                _prefs.Button.Value == Trigger.Keyboard && _prefs.HoldKey.Value != Keys.None &&
                editor.KeyBinding.PrimaryKey == _prefs.HoldKey.Value;

            private void CheckPreview()
            {
                var conflict = UsesHold(_dismount) ? _dismount : _edit.Values.FirstOrDefault(UsesHold);
                _apply.Enabled = conflict == null;
                _status.Text = conflict == null ? "US layout. Apply clears blank rows." :
                    $"Hold conflicts with {conflict.KeyBindingName}.\nEdit the shortcut or cancel and change Hold.";
            }

            private void Read()
            {
                if (_reading != null || _review) return;
                _hold.Enabled = _setKey.Enabled = _read.Enabled = false;
                _status.Text = "Reading controls…";
                _reading = Task.Run(Profile.ReadLatest);
            }

            public override void UpdateContainer(GameTime gameTime)
            {
                base.UpdateContainer(gameTime);
                Sync();
                if (_reading == null || !_reading.IsCompleted) return;
                var task = _reading;
                _reading = null;
                _hold.Enabled = _setKey.Enabled = _read.Enabled = true;
                if (task.IsFaulted)
                {
                    _ = task.Exception;
                    _status.Text = "Export unreadable. Enter keys manually.";
                    return;
                }
                var file = task.Result;
                _status.Text = file.Message;
                if (file.Keys.Count == 0) return;
                _review = _apply.Visible = _cancel.Visible = true;
                _hold.Enabled = _setKey.Enabled = _read.Enabled = false;
                foreach (var pair in _edit)
                    pair.Value.KeyBinding = file.Keys.TryGetValue(pair.Key.Id, out var key) ? Copy(key) : new KeyBinding();
                _dismount.KeyBinding = file.Keys.TryGetValue("dismount", out var generic) ? Copy(generic) : new KeyBinding();
                CheckPreview();
                if (_apply.Enabled) _status.Text = file.Message + "\n" + _status.Text;
            }

            private void Finish(bool save)
            {
                if (!_review || (save && !_apply.Enabled)) return;
                if (save) _prefs.Dismount.Value = Copy(_dismount.KeyBinding);
                else _dismount.KeyBinding = Copy(_prefs.Dismount.Value);
                foreach (var pair in _edit)
                {
                    if (save) _prefs.KeysByMount[pair.Key].Value = Copy(pair.Value.KeyBinding);
                    else pair.Value.KeyBinding = Copy(_prefs.KeysByMount[pair.Key].Value);
                }
                _review = _apply.Visible = _cancel.Visible = false;
                _hold.Enabled = _setKey.Enabled = _read.Enabled = true;
                if (save) Validate();
                else _status.Text = HoldProblem() ?? "Canceled. Keys unchanged.";
            }

            private void Validate()
            {
                if (HoldProblem() is string error)
                {
                    _status.Text = error;
                    return;
                }
                var bad = MountBindings.ControlOrder.FirstOrDefault(m => _prefs.Status(m) == Hint.CheckKey);
                if (bad == null && _prefs.DismountStatus == Hint.CheckKey)
                {
                    _status.Text = "Change or clear the dismount key.";
                    return;
                }
                _status.Text = bad == null ? "Shortcuts saved." : $"Choose another key for {bad.Name}.";
            }

            private Checkbox Check(string title, int x, int y, bool value) => new PixelCheckbox
                { Text = title, Location = new Point(x,y), Checked = value, Parent = this };

            private Label Line(int x, int y, int w, int h) => new PixelLabel()
            {
                Location = new Point(x,y), Size = new Point(w,h), ShowShadow = true,
                TextColor = new Color(252, 219, 149), Parent = this
            };

            private StandardButton Button(string title, int x, int y, int width, Action action)
            {
                var button = new PixelButton { Text = title, Location = new Point(x,y), Width = width, Parent = this };
                button.Click += (s,e) => { if (button.Enabled) action(); };
                return button;
            }

            private PixelDropdown Choice(string title, int x, int y, int w, string[] values, int index, Action<int> change)
            {
                Line(x, y, 40, 26).Text = title;
                var menu = new PixelDropdown { Location = new Point(x + 38, y), Width = w, Parent = this };
                foreach (var item in values) menu.Items.Add(item);
                menu.SelectedItem = values[index >= 0 && index < values.Length ? index : 0];
                menu.ValueChanged += (s, e) =>
                {
                    int next = menu.Items.IndexOf(menu.SelectedItem);
                    if (next >= 0) change(next);
                };
                return menu;
            }
        }
    }
}
