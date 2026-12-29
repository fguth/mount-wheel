using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics;
using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Blish_HUD.Modules;
using Blish_HUD.Settings;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MountType = Gw2Sharp.Models.MountType;
using Vk = Blish_HUD.Controls.Extern.VirtualKeyShort;
using Output = Blish_HUD.Controls.Intern.Keyboard;

namespace MountSelector
{
    internal sealed class Preferences
    {
        internal readonly SettingEntry<Trigger> Button;
        internal readonly SettingEntry<Keys> HoldKey;
        internal readonly SettingEntry<WheelSize> Size;
        internal readonly SettingEntry<MountList> List;
        internal readonly SettingEntry<SkiffMode> Skiff, Fishing;
        internal readonly SettingEntry<string> Layout, MasteryPositions;
        internal readonly SettingEntry<bool> Jade, Rift;
        private string _savedPositions;
        private MasteryLayout _positions;
        internal MasteryLayout Positions
        {
            get
            {
                var saved = MasteryPositions.Value;
                if (_positions == null || _savedPositions != saved)
                {
                    _positions = MasteryLayout.Read(saved);
                    _savedPositions = saved;
                }
                return _positions;
            }
        }
        internal readonly SettingEntry<bool> Motion;
        internal readonly SettingEntry<bool> Contextual, CenterLast, ActionCamera;
        internal readonly SettingEntry<string> QuickTap;
        internal readonly SettingEntry<KeyBinding> Dismount;
        internal readonly Dictionary<Mount, SettingEntry<KeyBinding>> KeysByMount = new Dictionary<Mount, SettingEntry<KeyBinding>>();
        internal readonly Dictionary<Mount, SettingEntry<bool>> Manual = new Dictionary<Mount, SettingEntry<bool>>();

        internal Preferences(SettingCollection settings)
        {
            Button = settings.DefineSetting("Button", Trigger.MiddleButton);
            HoldKey = settings.DefineSetting("HoldKey", Keys.None);
            Size = settings.DefineSetting("Size", WheelSize.Regular);
            List = settings.DefineSetting("List", MountList.Automatic);
            Skiff = settings.DefineSetting("SkiffMode", SkiffMode.NearWater);
            Fishing = settings.DefineSetting("FishingMode", SkiffMode.NearWater);
            Jade = settings.DefineSetting("ShowJade", true);
            Rift = settings.DefineSetting("ShowRift", true);
            MasteryPositions = settings.DefineSetting("MasteryPositions", "");
            Layout = settings.DefineSetting("WheelLayout", "");
            Motion = settings.DefineSetting("Motion", true);
            Contextual = settings.DefineSetting("Contextual", false);
            QuickTap = settings.DefineSetting("QuickTap", "");
            CenterLast = settings.DefineSetting("CenterLast", false);
            ActionCamera = settings.DefineSetting("ActionCamera", false);
            Dismount = settings.DefineSetting("Key_dismount", new KeyBinding(Keys.X));
            foreach (var m in Mount.All)
            {
                Manual[m] = settings.DefineSetting("Show_" + m.Id, m.Art < 6);
                // These are outputs, never global shortcut listeners.
                KeysByMount[m] = settings.DefineSetting("Key_" + m.Id, new KeyBinding());
            }
            foreach (var m in Mount.Masteries)
                KeysByMount[m] = settings.DefineSetting("Key_" + m.Id, new KeyBinding());
        }

        internal WheelLayout GetLayout(IReadOnlyCollection<string> account) =>
            new WheelLayout(Layout.Value, List.Value == MountList.Automatic ? account : null, m => Manual[m].Value);

        internal Hint Status(Mount mount) => Status(KeysByMount[mount].Value, mount);
        internal Hint DismountStatus => Status(Dismount.Value, null);

        // Dismount is sent while Hold is still down. Even a modified shortcut
        // using the same primary would need a second press of that physical key.
        internal string HoldProblem(Keys key)
        {
            if (key == Keys.None) return "Choose a key to hold.";
            if (!WheelInput.SupportedHold(key)) return "Use a single letter, number or function key.";
            if (Dismount.Value.PrimaryKey == key) return "Hold and Mount/Dismount need different keys.";
            foreach (var pair in KeysByMount)
                if (pair.Value.Value.PrimaryKey == key) return $"Hold and {pair.Key.Name} need different keys.";
            return null;
        }

        // An individual GW2 shortcut toggles its own mount. Use the generic
        // shortcut only when the current mount has no usable individual key.
        internal KeyBinding Shortcut(Mount mount, bool dismount)
        {
            if (mount.IsMastery && dismount) return null;
            if (Status(mount) == Hint.Release) return KeysByMount[mount].Value;
            return dismount && DismountStatus == Hint.Release ? Dismount.Value : null;
        }

        private Hint Status(KeyBinding key, Mount mount)
        {
            if (key.PrimaryKey == Keys.None) return Hint.SetKey;
            if (!MountStroke.Supported(key)) return Hint.CheckKey;
            if (mount?.IsMastery == true && Dismount.Value.PrimaryKey == key.PrimaryKey &&
                Dismount.Value.ModifierKeys == key.ModifierKeys) return Hint.CheckKey;
            foreach (var pair in KeysByMount)
            {
                var other = pair.Value.Value;
                if (pair.Key != mount && other.PrimaryKey == key.PrimaryKey && other.ModifierKeys == key.ModifierKeys)
                    return Hint.CheckKey;
            }
            return Hint.Release;
        }
    }

    // One shortcut per input edge. A short, frame-based hold lets the game
    // see it. Never queue another action or retry a failed toggle.
    internal sealed class MountStroke
    {
        private readonly Vk[] _pressed = new Vk[4];
        private int _count;
        private double _release;
        private IntPtr _window;
        internal bool Active => _count > 0;
        private bool SameGame => GameService.GameIntegration.Gw2Instance.Gw2IsRunning &&
            _window != IntPtr.Zero && GameService.GameIntegration.Gw2Instance.Gw2WindowHandle == _window;

        internal static bool Supported(KeyBinding binding)
        {
            var key = binding.PrimaryKey;
            var mod = binding.ModifierKeys;
            if ((mod & ~(ModifierKeys.Alt | ModifierKeys.Ctrl | ModifierKeys.Shift)) != 0 ||
                (key == Keys.F4 && (mod & ModifierKeys.Alt) != 0)) return false;
            return WheelInput.SupportedPrimary(key);
        }

        internal bool Begin(KeyBinding binding, double now)
        {
            if (Active || !Supported(binding)) return false;
            var input = GameService.Input.Keyboard;
            var mods = binding.ModifierKeys;
            if (input.State.IsKeyDown(binding.PrimaryKey) || (input.ActiveModifiers & ~mods) != 0 ||
                input.State.IsKeyDown(Keys.LeftWindows) || input.State.IsKeyDown(Keys.RightWindows)) return false;
            _window = GameService.GameIntegration.Gw2Instance.Gw2WindowHandle;
            if (!SameGame || !GameService.GameIntegration.Gw2Instance.Gw2HasFocus) return false;
            var needed = mods & ~input.ActiveModifiers;
            _release = now + 50;
            if ((needed & ModifierKeys.Ctrl) != 0) Press(Vk.CONTROL);
            if ((needed & ModifierKeys.Alt) != 0) Press(Vk.MENU);
            if ((needed & ModifierKeys.Shift) != 0) Press(Vk.SHIFT);
            Press((Vk)binding.PrimaryKey);
            return Active;
        }

        private void Press(Vk key)
        {
            if (!SameGame) return;
            _pressed[_count++] = key;
            Output.Press(key);
        }

        internal void Finish(double now, bool cancel)
        {
            if (!Active || (!cancel && now < _release)) return;
            while (_count > 0)
            {
                var key = _pressed[--_count];
                if (SameGame) Output.Release(key);
            }
            _window = IntPtr.Zero;
        }
    }

    [Export(typeof(Module))]
    public sealed class MountModule : Module
    {
        private readonly Wheel _wheel = new Wheel();
        private readonly MountContext _context = new MountContext();
        private readonly MountStroke _stroke = new MountStroke();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private Preferences _options;
        private MountUnlocks _unlocks;
        private WheelView _view;
        private readonly WheelInput _input = new WheelInput();
        private Func<Mount[]> _roster;
        private Func<Mount, Hint> _binding;
        private readonly RiftRecharge _riftRecharge = new RiftRecharge();
        private double _lastUpdate;
        private readonly MountHistory _history = new MountHistory();

        [ImportingConstructor]
        public MountModule([Import("ModuleParameters")] ModuleParameters parameters) : base(parameters) { }

        protected override void DefineSettings(SettingCollection settings) => _options = new Preferences(settings);

        public override Blish_HUD.Graphics.UI.IView GetSettingsView() =>
            new SelectorSettings(_options, () => _unlocks?.Current, () => _view?.Art);

        protected override void OnModuleLoaded(EventArgs e)
        {
            _wheel.Cancel();
            _input.Reset();
            _roster = Roster;
            _binding = _options.Status;
            _view = new WheelView(_wheel, ModuleParameters.ContentsManager);
            base.OnModuleLoaded(e);
        }

        private Mount[] Roster()
        {
            var result = _options.GetLayout(_unlocks?.Current).Items;
            if (result.Length == 0 && ReadMasteries().Visible == Mastery.None &&
                GameService.Gw2Mumble.PlayerCharacter.CurrentMount == MountType.None)
                Notify(_unlocks?.Current?.Count == 0 ? "No mounts unlocked." : "Add a mount to the wheel.");
            return _options.Contextual.Value ? _context.Filter(result) : result;
        }

        private static bool HasPlayer()
        {
            var game = GameService.GameIntegration.Gw2Instance;
            var link = GameService.Gw2Mumble;
            return game.Gw2IsRunning && game.Gw2HasFocus && game.IsInGame &&
                   link.IsAvailable && link.Info.IsGameFocused && link.TimeSinceTick.TotalSeconds < .5;
        }

        private bool CanSelect(bool dismounting = false)
        {
            var mouse = GameService.Input.Mouse;
            // In Action Camera mode GW2 handles the physical button itself.
            // Never treat a camera drag as the hidden reticle.
            // The wheel can retain a hold through a hidden cursor during the
            // transition. The final shortcut check still requires normal input.
            bool pointer = _options.ActionCamera.Value || (dismounting && !mouse.CursorIsVisible)
                ? mouse.State.LeftButton == ButtonState.Released && mouse.State.RightButton == ButtonState.Released
                : mouse.CursorIsVisible;
            return !GameService.Overlay.InterfaceHidden && !GameService.Gw2Mumble.UI.IsMapOpen &&
                   pointer && !mouse.CameraDragging &&
                   !GameService.Input.Keyboard.State.IsKeyDown(Keys.Escape);
        }

        private MountType ObservePlayer(double now, bool ready)
        {
            var link = GameService.Gw2Mumble;
            if (!ready)
            {
                _context.Reset();
                return MountType.None;
            }
            var player = link.PlayerCharacter;
            var riding = player.CurrentMount;
            if (_history.Observe(player.Name, riding))
            {
                _riftRecharge.Reset();
                _context.Reset();
                _wheel.Cancel();
            }
            if (_options.Contextual.Value || _options.Skiff.Value != SkiffMode.Off ||
                _options.Fishing.Value != SkiffMode.Off || _options.Jade.Value || _options.Rift.Value)
            {
                var pos = player.Position;
                _context.Update(now, link.CurrentMap.Id, link.CurrentMap.Type, pos.X, pos.Y, pos.Z,
                    link.CurrentMap.IsCompetitiveMode);
            }
            else _context.Reset();
            return riding;
        }

        private static void Notify(string message) =>
            ScreenNotification.ShowNotification(message, ScreenNotification.NotificationType.Info, duration: 4);

        private MasteryState ReadMasteries()
        {
            bool Bound(Mount m) => _options.KeysByMount[m].Value.PrimaryKey != Keys.None;
            var result = Mastery.None;
            if (Bound(Mount.Skiff)) result |= Mastery.Skiff;
            if (Bound(Mount.Fishing)) result |= Mastery.Fishing;
            if (_options.Jade.Value && Bound(Mount.Jade)) result |= Mastery.Jade;
            if (_options.Rift.Value && Bound(Mount.Rift)) result |= Mastery.Rift;
            return _context.Skills(result, _options.Fishing.Value, _options.Skiff.Value, _unlocks?.Locked ?? Mastery.None);
        }

        protected override void Update(GameTime gameTime)
        {
            if (_view == null) return;
            double now = _clock.Elapsed.TotalMilliseconds;
            bool fresh = HasPlayer() && now - _lastUpdate < 500;
            _lastUpdate = now;
            var mouse = GameService.Input.Mouse.State;
            var keyboard = GameService.Input.Keyboard;
            var source = _options.Button.Value;
            var key = _options.HoldKey.Value;
            bool available = fresh && CanSelect(_wheel.Dismounting(now)) &&
                !(GameService.Input.Mouse.ActiveControl is WheelEditor editor && editor.BlocksGameplay) &&
                (source != Trigger.Keyboard || !keyboard.State.IsKeyDown(key) || _options.HoldProblem(key) == null);
            bool valid = _input.Read(source, key, mouse, keyboard.State, available, keyboard.TextFieldIsActive(),
                keyboard.ActiveModifiers != ModifierKeys.None, out bool held);
            _stroke.Finish(now, !valid);

            if (_options.List.Value == MountList.Automatic)
            {
                if (_unlocks == null) _unlocks = new MountUnlocks(ModuleParameters.Gw2ApiManager);
                _unlocks.Update();
            }
            else if (_unlocks != null)
            {
                _unlocks.Dispose();
                _unlocks = null;
            }

            var screen = GameService.Graphics.SpriteScreen;
            int size = (int)_options.Size.Value;
            if (size < 380 || size > 580) size = 480;
            // Turning the camera must not erase a descent or an actual ride.
            var riding = ObservePlayer(now, fresh);
            var behavior = new WheelBehavior(_options.QuickTap.Value, _options.CenterLast.Value, _options.ActionCamera.Value);
            var combat = fresh ? ReadCombat() : default;
            var skills = fresh ? ReadMasteries() : default;
            var choice = _wheel.Step(valid, held, mouse.X, mouse.Y,
                screen.Width, screen.Height, size, _roster, riding, now, behavior, _history.Last,
                GameService.Input.Mouse.CursorIsVisible, _stroke.Active, combat,
                skills.Eligible, _options.Positions, skills.Visible, _binding, _riftRecharge.RemainingMs(now));
            _view.Display(now, _options.Motion.Value);
            if (choice == null) return;

            // A dismount is emitted on the down edge only. A ride requires
            // button-up on foot. Recheck live state immediately before input.
            bool dismount = riding != MountType.None;
            if (!HasPlayer() || !CanSelect() || keyboard.TextFieldIsActive() ||
                GameService.Gw2Mumble.PlayerCharacter.CurrentMount != riding ||
                (dismount && choice.IsMastery) ||
                (!dismount && new WheelAvailability(ReadCombat(), ReadMasteries().Eligible, _stroke.Active, _binding,
                    _riftRecharge.RemainingMs(now)).Blocks(choice)))
            {
                _wheel.Cancel();
                return;
            }
            var shortcut = _options.Shortcut(choice, dismount);
            if (shortcut != null && _stroke.Begin(shortcut, now))
            {
                _riftRecharge.Sent(choice, now);
                return;
            }
            _wheel.Cancel();
            Notify(shortcut != null ? "Release other keys." :
                dismount ? "Set a dismount key." :
                _options.Status(choice) == Hint.SetKey ? $"Set a key for {choice.Name}." : $"Check the {choice.Name} key.");
        }

        private MountCombat ReadCombat() => new MountCombat(GameService.Gw2Mumble.PlayerCharacter.IsInCombat,
            GameService.Gw2Mumble.CurrentMap.Type, _unlocks?.CombatLaunch,
            GameService.Gw2Mumble.CurrentMap.Id, GameService.Gw2Mumble.CurrentMap.IsCompetitiveMode);

        protected override void Unload()
        {
            _input.Reset();
            _stroke.Finish(0, true);
            _wheel.Cancel();
            _context.Reset();
            _history.Observe(null, MountType.None);
            _riftRecharge.Reset();
            _view?.Dispose();
            _view = null;
            _unlocks?.Dispose();
            _unlocks = null;
        }
    }
}
