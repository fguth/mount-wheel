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
        private static readonly Color Gold = new Color(252, 219, 149);
        private static readonly Color Muted = new Color(186, 185, 177);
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
            var mounts = new Tab("Mounts", 0) { Parent = _panel };
            var masteries = new Tab("Masteries", 1) { Parent = _panel };
            var behavior = new Tab("Behavior", 2) { Parent = _panel };
            var shortcuts = new Tab("Shortcuts", 3) { Parent = _panel };
            new Divider { Location = new Point(98, 6), Size = new Point(2, 260), Parent = _panel };
            var editor = new WheelEditor(_prefs, _current, _art) { Location = new Point(100, 0), Parent = _panel };
            int tools = editor.Left + WheelEditor.GridLeft;
            var skills = new MasteryPanel(_prefs, _art) { Location = new Point(tools, 0), Parent = _panel };
            var actions = new BehaviorPanel(_prefs, _current) { Location = editor.Location, Parent = _panel };
            var options = new OptionsPanel(_prefs, _current) { Location = editor.Location, Parent = _panel };
            var auto = new PixelCheckbox
            {
                Text = "Use account mounts", Location = new Point(tools, 6),
                Checked = _prefs.List.Value == MountList.Automatic, Parent = _panel,
                BasicTooltipText = "Use account unlocks. Enable Progression to check Combat Launch."
            };
            auto.CheckedChanged += (s, e) => _prefs.List.Value = auto.Checked ? MountList.Automatic : MountList.Manual;
            var reset = new PixelButton
            {
                Text = "Reset order", Location = new Point(0, 237), Width = 94, Parent = _panel,
                BasicTooltipText = "Reset mount and mastery positions. Keep selections and keys."
            };
            reset.Click += (s, e) => editor.ResetOrder();

            void Select(Tab selected)
            {
                mounts.Selected = auto.Visible = selected == mounts;
                masteries.Selected = editor.ShowMasteries = skills.Visible = selected == masteries;
                editor.Visible = reset.Visible = selected == mounts || selected == masteries;
                behavior.Selected = actions.Visible = selected == behavior;
                shortcuts.Selected = options.Visible = selected == shortcuts;
                if (actions.Visible) actions.RefreshHold();
                if (options.Visible) options.RefreshStatus();
            }
            mounts.Click += (s, e) => Select(mounts);
            masteries.Click += (s, e) => Select(masteries);
            behavior.Click += (s, e) => Select(behavior);
            shortcuts.Click += (s, e) => Select(shortcuts);
            Select(mounts);
        }

        private sealed class Divider : Control
        {
            internal Divider() => SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);

            protected override void Paint(SpriteBatch batch, Rectangle bounds)
            {
                var line = PixelText.Bounds(this, GameService.Graphics.UIScaleMultiplier);
                bool vertical = Height > Width;
                if (vertical) line.Width = 1;
                else line.Height = 1;
                batch.DrawOnCtrl(this, ContentService.Textures.Pixel, line, new Color(225, 214, 187) * (vertical ? .32f : .18f));
            }
        }

        private sealed class Tab : Control
        {
            private readonly string _title;
            internal bool Selected;

            internal Tab(string title, int row)
            {
                _title = title;
                SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
                Location = new Point(0, 5 + row * 34);
                Size = new Point(94, 32);
            }

            protected override void Paint(SpriteBatch batch, Rectangle bounds)
            {
                var color = Selected || MouseOver ? Gold : Color.White * .8f;
                float ui = GameService.Graphics.UIScaleMultiplier;
                var pixel = ContentService.Textures.Pixel;
                if (Selected || MouseOver)
                    batch.DrawOnCtrl(this, pixel, PixelText.Bounds(this, ui), color * (Selected ? .13f : .07f));
                var area = PixelText.Rect(this, new Rectangle(10, 0, Width - 12, Height), ui);
                PixelText.Draw(batch, this, _title, PixelText.Fit(_title, PixelText.Font(16, ui), area.Width), area, color);
            }
        }

        protected override void Unload()
        {
            _panel?.Dispose();
            _panel = null;
            base.Unload();
        }

        private abstract class SettingsPanel : Panel
        {
            protected const int LeftColumn = 18, RightColumn = 302, ColumnWidth = 258;
            protected const int FirstRow = 37;
            protected SettingsPanel() => Size = new Point(568, 272);

            protected void Toggle(string title, int x, int y, Blish_HUD.Settings.SettingEntry<bool> setting,
                                  string tooltip = null)
            {
                var box = new PixelCheckbox
                {
                    Text = title, Location = new Point(x, y), Height = 26, Checked = setting.Value, Parent = this,
                    BasicTooltipText = tooltip
                };
                box.CheckedChanged += (s, e) => setting.Value = box.Checked;
            }

            protected Label Line(int x, int y, int w, int h, int size = 14) => new PixelLabel(size)
            {
                Location = new Point(x, y), Size = new Point(w, h), ShowShadow = true,
                TextColor = Color.White, Parent = this
            };

            protected void Heading(string title, int x, int y = 4, int width = ColumnWidth)
            {
                var label = Line(x, y, Math.Min(Width - x, width), 28, 18);
                label.TextColor = Gold;
                label.Text = title;
            }

            protected StandardButton Button(string title, int x, int y, int width, Action action)
            {
                var button = new PixelButton { Text = title, Location = new Point(x, y), Width = width, Parent = this };
                button.Click += (s, e) => { if (button.Enabled) action(); };
                return button;
            }

            protected PixelDropdown Choice(string title, int x, int y, int w, string[] values, int index,
                                           Action<int> change, int labelWidth)
            {
                Line(x, y, labelWidth, 26).Text = title;
                var menu = new PixelDropdown { Location = new Point(x + labelWidth, y), Width = w, Parent = this };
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

        private sealed class MasteryPanel : SettingsPanel
        {
            internal MasteryPanel(Preferences prefs, Func<WheelArt> art)
            {
                Size = new Point(252, 218);
                Heading("Show on wheel", 0);
                const int x = 38, label = 104, width = 109, step = 43;
                var modes = new[] { "Near water", "Always", "Off" };
                const string water = "Near water uses elevation. Choose Always for inland lakes.";
                Choice("Fishing", x, FirstRow, width, modes, (int)prefs.Fishing.Value,
                    i => prefs.Fishing.Value = (SkiffMode)i, label).BasicTooltipText = water;
                Choice("Skiff", x, FirstRow + step, width, modes, (int)prefs.Skiff.Value,
                    i => prefs.Skiff.Value = (SkiffMode)i, label).BasicTooltipText = water;
                var visibility = new[] { "Auto", "Off" };
                Choice(Mount.Jade.Name, x, FirstRow + 2 * step, width, visibility, prefs.Jade.Value ? 0 : 1,
                    i => prefs.Jade.Value = i == 0, label).BasicTooltipText = "Set a key to show it. Use on open-world ground outside combat.";
                Choice(Mount.Rift.Name, x, FirstRow + 3 * step, width, visibility, prefs.Rift.Value ? 0 : 1,
                    i => prefs.Rift.Value = i == 0, label).BasicTooltipText = "Scan in the open world, even in combat. Wheel scans show an estimated recharge.";
                for (int i = 0; i < MountBindings.MasteryOrder.Length; i++)
                    new SkillIcon(art, MountBindings.MasteryOrder[i]) { Location = new Point(0, FirstRow - 7 + step * i), Parent = this };
            }
        }

        private sealed class SkillIcon : Control
        {
            private readonly Func<WheelArt> _art;
            private readonly Mount _skill;
            internal SkillIcon(Func<WheelArt> art, Mount skill)
            {
                _art = art;
                _skill = skill;
                Size = new Point(40, 40);
                SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
            }

            protected override void Paint(SpriteBatch batch, Rectangle bounds) =>
                _art()?.SkillIcon(batch, this, _skill, PixelText.Bounds(this, GameService.Graphics.UIScaleMultiplier));
        }

        private sealed class BehaviorPanel : SettingsPanel
        {
            private const int SettingsX = 126, LabelWidth = 113, FieldWidth = 243, HoldButton = 80;
            private const int ControlsY = 8, DisplayY = 170, RowStep = 32, CheckStep = 26;
            private readonly Preferences _prefs;
            private readonly Func<IReadOnlyCollection<string>> _current;
            private IReadOnlyCollection<string> _account;
            private readonly PixelDropdown _hold, _quickRelease;
            private readonly StandardButton _setKey;
            private readonly Label _holdMessage;
            private KeybindingAssignmentWindow _capture;

            internal BehaviorPanel(Preferences prefs, Func<IReadOnlyCollection<string>> current)
            {
                _prefs = prefs;
                _current = current;
                Heading("Controls", LeftColumn, ControlsY, SettingsX - LeftColumn);
                new Divider { Location = new Point(LeftColumn, 156), Size = new Point(Width - 2 * LeftColumn, 2), Parent = this };
                Heading("Display", LeftColumn, DisplayY, SettingsX - LeftColumn);

                _hold = Choice("Hold to open", SettingsX, ControlsY, FieldWidth,
                    new[] { "Middle mouse", "Mouse 4", "Mouse 5", "Keyboard" }, (int)prefs.Button.Value, i =>
                    {
                        prefs.Button.Value = (Trigger)i;
                        RefreshHold();
                    }, LabelWidth);
                _hold.BasicTooltipText = "Press to dismount. Keep holding to switch mounts.";
                _setKey = Button("Set key", SettingsX + LabelWidth + FieldWidth - HoldButton, ControlsY, HoldButton, AssignHold);
                _setKey.BasicTooltipText = "Choose a free key without modifiers.";
                _holdMessage = Line(SettingsX, ControlsY + 2 * RowStep + 2 * CheckStep, Width - SettingsX - 10, 24, 12);
                _holdMessage.WrapText = true;
                RefreshHold();

                var ids = new[] { "", "first", "last" }.Concat(MountBindings.ControlOrder.Select(m => m.Id)).ToArray();
                var labels = new[] { "Off", "First on wheel", "Last used" }.Concat(MountBindings.ControlOrder.Select(m => m.Name)).ToArray();
                _quickRelease = Choice("Quick release", SettingsX, ControlsY + RowStep, FieldWidth, labels, Array.IndexOf(ids, prefs.QuickTap.Value), index =>
                {
                    prefs.QuickTap.Value = ids[index];
                    FadeSelection(index);
                }, LabelWidth);
                _quickRelease.BasicTooltipText = "On foot, press and release without moving the pointer to ride this mount. Hold to choose instead.";
                Toggle("Last mount in center", SettingsX, ControlsY + 2 * RowStep, prefs.CenterLast,
                    "On foot, release in the center to ride your last mount again.");
                Toggle("Action Camera", SettingsX, ControlsY + 2 * RowStep + CheckStep, prefs.ActionCamera,
                    "In GW2, bind Disable Action Camera to the button you hold for the wheel.");

                var sizes = new[] { WheelSize.Compact, WheelSize.Regular, WheelSize.Large };
                Choice("Wheel size", SettingsX, DisplayY, FieldWidth, new[] { "Compact", "Regular", "Large" },
                    Array.IndexOf(sizes, prefs.Size.Value), i => prefs.Size.Value = sizes[i], LabelWidth);
                Toggle("Animate wheel", SettingsX, DisplayY + RowStep, prefs.Motion);
                Toggle("Contextual mounts", SettingsX, DisplayY + RowStep + CheckStep, prefs.Contextual,
                    "Filter mounts for WvW, water and flight. Combat restrictions always apply.");
            }

            internal void RefreshHold()
            {
                bool keyboard = _prefs.Button.Value == Trigger.Keyboard;
                _setKey.Visible = keyboard;
                _hold.Width = FieldWidth - (keyboard ? HoldButton + 5 : 0);
                var key = _prefs.HoldKey.Value;
                _setKey.Text = WheelInput.SupportedHold(key) ? KeysUtil.GetFriendlyName(key) : "Set key";
                ShowInstructions(keyboard ? _prefs.HoldProblem(key) : null);
            }

            private void ShowInstructions(string error)
            {
                _holdMessage.TextColor = error == null ? Muted : Gold;
                _holdMessage.Text = error ?? "Release over an icon to use it. Release outside the wheel to cancel.";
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
                        ShowInstructions("Choose one key without Ctrl, Alt or Shift.");
                    else if (key != Keys.None && _prefs.HoldProblem(key) is string error)
                        ShowInstructions(error);
                    else
                    {
                        _prefs.HoldKey.Value = key;
                        RefreshHold();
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

            public override void UpdateContainer(GameTime gameTime)
            {
                base.UpdateContainer(gameTime);
                var account = _current();
                if (account == _account) return;
                _account = account;
                // Blish draws all popup items in the same color. Mark locked
                // entries there and dim the selected value without losing its ID.
                int selected = _quickRelease.Items.IndexOf(_quickRelease.SelectedItem);
                for (int i = 0; i < MountBindings.ControlOrder.Length; i++)
                {
                    var mount = MountBindings.ControlOrder[i];
                    _quickRelease.Items[i + 3] = mount.Name + (WheelLayout.IsLocked(mount, account) ? " (locked)" : "");
                }
                if (selected >= 0) _quickRelease.SelectedItem = _quickRelease.Items[selected];
                FadeSelection(selected);
            }

            private void FadeSelection(int index) => _quickRelease.Opacity = index >= 3 &&
                WheelLayout.IsLocked(MountBindings.ControlOrder[index - 3], _account) ? .5f : 1f;
        }

        // Keep Blish's input, double-click target and key assignment dialog.
        // Only the editable value needs a background.
        private sealed class ShortcutRow : KeybindingAssigner
        {
            internal ShortcutRow(string name, KeyBinding key, int x, int y, int width, int height) : base(key)
            {
                SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
                Location = new Point(x, y);
                Size = new Point(width, height);
                NameWidth = 120;
                KeyBindingName = name;
            }

            protected override void Paint(SpriteBatch batch, Rectangle bounds)
            {
                float ui = GameService.Graphics.UIScaleMultiplier;
                var font = PixelText.Font(14, ui);
                var label = PixelText.Rect(this, new Rectangle(0, 0, NameWidth, Height), ui);
                PixelText.Draw(batch, this, KeyBindingName, PixelText.Fit(KeyBindingName, font, label.Width), label, Color.White);

                int start = NameWidth + 2;
                var field = PixelText.Rect(this, new Rectangle(start, 0, Width - start, Height), ui);
                bool hover = MouseOver && RelativeMousePosition.X >= start;
                batch.DrawOnCtrl(this, ContentService.Textures.Pixel, field, hover ? Gold * .2f : Color.Black * .43f);
                bool empty = KeyBinding.PrimaryKey == Keys.None;
                string caption = empty ? "Unbound" : KeyBinding.GetBindingDisplayText();
                PixelText.Draw(batch, this, caption, PixelText.Fit(caption, font, field.Width - 6), field,
                    hover ? Gold : empty ? Muted : Color.White, HorizontalAlignment.Center);
            }
        }

        private sealed class OptionsPanel : SettingsPanel
        {
            private readonly Preferences _prefs;
            private readonly Dictionary<Mount, KeybindingAssigner> _edit = new Dictionary<Mount, KeybindingAssigner>();
            private readonly StandardButton _read, _apply, _cancel;
            private readonly Label _status;
            private readonly KeybindingAssigner _dismount;
            private readonly Func<IReadOnlyCollection<string>> _current;
            private IReadOnlyCollection<string> _account;
            private Task<Profile> _reading;
            private bool _review;
            private string _summary;

            internal OptionsPanel(Preferences prefs, Func<IReadOnlyCollection<string>> current)
            {
                _prefs = prefs;
                _current = current;
                const int row = 23, start = 36, buttons = 156;
                Heading("Mounts", LeftColumn);
                Heading("Masteries", RightColumn);

                _dismount = new ShortcutRow("Mount/Dismount", Copy(prefs.Dismount.Value), LeftColumn, start, ColumnWidth, row - 2)
                {
                    Parent = this, BasicTooltipText = "Fallback for mounts without a shortcut."
                };
                _dismount.BindingChanged += (s, e) => EditShortcut(_dismount, prefs.Dismount);
                for (int i = 0; i < MountBindings.ControlOrder.Length; i++)
                    AddShortcut(MountBindings.ControlOrder[i], LeftColumn, start + (i + 1) * row);
                for (int i = 0; i < MountBindings.MasteryOrder.Length; i++)
                    AddShortcut(MountBindings.MasteryOrder[i], RightColumn, start + i * row);

                _read = Button("Read latest export", RightColumn, buttons, 144, Read);
                _read.BasicTooltipText = "Export your controls in GW2 (F11), then review them here.";
                _apply = Button("Apply", RightColumn, buttons, 75, () => Finish(true));
                _cancel = Button("Cancel", RightColumn + 81, buttons, 75, () => Finish(false));
                _apply.Visible = _cancel.Visible = false;
                _status = Line(RightColumn, buttons + 32, ColumnWidth, 62);
                _status.WrapText = true;
                _status.VerticalAlignment = VerticalAlignment.Top;
                RefreshStatus();
                Sync();

                void AddShortcut(Mount m, int x, int y)
                {
                    string action = m == Mount.Jade ? "Set Jade Bot Waypoint" : m.Name;
                    var editor = new ShortcutRow(m.Name, Copy(prefs.KeysByMount[m].Value), x, y, ColumnWidth, row - 2)
                    {
                        Parent = this,
                        BasicTooltipText = m.IsMastery
                            ? $"Match {action} under Mastery Skills in GW2."
                            : "Double-click to match GW2."
                    };
                    editor.BindingChanged += (s, e) => EditShortcut(editor, prefs.KeysByMount[m]);
                    _edit[m] = editor;
                }
            }

            internal void RefreshStatus()
            {
                // Hold may have changed on the Behavior tab during a preview.
                if (_review) CheckPreview();
                else if (_reading == null)
                {
                    _status.TextColor = Muted;
                    _status.Text = "Double-click a key to edit it.";
                }
            }

            private void Sync()
            {
                var account = _current();
                if (account == _account) return;
                _account = account;
                foreach (var pair in _edit)
                {
                    if (pair.Key.IsMastery) continue;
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
                var conflict = Conflict(editor);
                if (conflict != null)
                {
                    editor.KeyBinding = Copy(saved.Value);
                    _status.TextColor = Gold;
                    _status.Text = conflict;
                    return;
                }
                saved.Value = Copy(editor.KeyBinding);
                Validate();
            }

            private string Conflict(KeybindingAssigner editor)
            {
                var key = editor.KeyBinding;
                if (key.PrimaryKey == Keys.None) return null;
                if (_prefs.Button.Value == Trigger.Keyboard && key.PrimaryKey == _prefs.HoldKey.Value)
                    return $"Hold conflicts with {editor.KeyBindingName}.";
                bool Match(KeybindingAssigner other) => other != editor &&
                    other.KeyBinding.PrimaryKey == key.PrimaryKey && other.KeyBinding.ModifierKeys == key.ModifierKeys;
                var duplicate = Match(_dismount) ? _dismount : _edit.Values.FirstOrDefault(Match);
                return duplicate == null ? null : $"{editor.KeyBindingName} conflicts with {duplicate.KeyBindingName}.";
            }

            private void CheckPreview()
            {
                var conflict = Conflict(_dismount) ?? _edit.Values.Select(Conflict).FirstOrDefault(message => message != null);
                _apply.Enabled = conflict == null;
                _status.TextColor = Gold;
                _status.Text = conflict == null ? _summary + "\nUS layout. Unbound keys will be cleared." :
                    conflict + "\nEdit a shortcut or cancel the import.";
            }

            private void Read()
            {
                if (_reading != null || _review) return;
                _read.Enabled = false;
                _status.TextColor = Gold;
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
                _read.Enabled = true;
                if (task.IsFaulted)
                {
                    _ = task.Exception;
                    _status.Text = "Export unreadable. Enter keys manually.";
                    return;
                }
                var file = task.Result;
                _status.Text = file.Message;
                if (file.Keys.Count == 0) return;
                _summary = file.Message;
                _review = _apply.Visible = _cancel.Visible = true;
                _read.Visible = false;
                foreach (var pair in _edit)
                    pair.Value.KeyBinding = file.Preview(pair.Key.Id, _prefs.KeysByMount[pair.Key].Value);
                _dismount.KeyBinding = file.Preview("dismount", _prefs.Dismount.Value);
                CheckPreview();
            }

            private void Finish(bool save)
            {
                if (!_review) return;
                if (save)
                {
                    CheckPreview();
                    if (!_apply.Enabled) return;
                    _prefs.Dismount.Value = Copy(_dismount.KeyBinding);
                }
                else _dismount.KeyBinding = Copy(_prefs.Dismount.Value);
                foreach (var pair in _edit)
                {
                    if (save) _prefs.KeysByMount[pair.Key].Value = Copy(pair.Value.KeyBinding);
                    else pair.Value.KeyBinding = Copy(_prefs.KeysByMount[pair.Key].Value);
                }
                _review = _apply.Visible = _cancel.Visible = false;
                _read.Visible = true;
                if (save) Validate();
                else _status.Text = "Canceled. Keys unchanged.";
            }

            private void Validate()
            {
                _status.TextColor = Gold;
                var bad = _edit.Keys.FirstOrDefault(m => _prefs.Status(m) == Hint.CheckKey);
                if (bad == null && _prefs.DismountStatus == Hint.CheckKey)
                {
                    _status.Text = "Change or clear the dismount key.";
                    return;
                }
                _status.Text = bad == null ? "Shortcuts saved." : $"Choose another key for {bad.Name}.";
            }

        }
    }
}
