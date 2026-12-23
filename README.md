# Quoxdoo's Mount Wheel

**Hold a key or mouse button, point at a mount and release to ride.** Already mounted? Tap to dismount or keep holding to switch. Middle mouse works by default.

![The pointer highlights the Griffon on the mount wheel under a starry sky in Guild Wars 2.](Listing/griffon-hover.png)

## Set up in three steps

1. In **Blish HUD → Settings → Module Repo**, find **Quoxdoo's Mount Wheel** and select **Install**. Under **Manage Modules**, select it and click **Enable Module**.
2. In **GW2 → F11 → Control Options → Mounts**, give each mount you use its own keyboard shortcut. Leave middle mouse unbound. Select **Export** at the bottom of Control Options.
3. In **Module Settings → Quoxdoo's Mount Wheel → Shortcuts**, select **Read latest export**, check the keys and click **Apply**. You can also double-click a key to enter it manually.

Try it on foot with the cursor visible. Release in the center to cancel. If you already dismounted, you’ll stay on foot.

## Pick your controls

Prefer a keyboard key or a button on an MMO mouse? Choose **Shortcuts → Hold → Keyboard**, then **Set hold key**. Pick one free key without modifiers. If your mouse sends a keystroke, pick that same key. Keep it separate from your mount shortcuts.

For **Action Camera**, turn it on under **Behavior** and bind the same key or button to **Disable Action Camera** in GW2. Holding shows the cursor. Releasing returns you to aiming.

If a shortcut such as `Shift + \` was missing, read your export again or double-click that mount’s key. Check the preview before applying, especially on non-US keyboards.

## Make it yours

Under **Wheel**, click portraits to show or hide mounts. Drag one onto another to swap positions. Mounts blocked by combat dim in place. Hover to see **In combat**.

No API key or extra account is required. With **Use account mounts** on, Blish’s optional **Account** and **Unlocks** permissions dim locked mounts in settings. **Progression** checks Skyscale’s Combat Launch mastery. GW2 handles cooldowns.

## How it was made

Quoxdoo designed the wheel and used AI to write the code and generate the mount portraits. The wheel’s brush strokes and layout are drawn programmatically.

## License

The module source code and tests are available under the [MIT License](LICENSE). This license excludes the artwork, icons, screenshots and other media. Third-party dependencies keep their own licenses.

## Build from source

On Windows with the .NET SDK, run `dotnet build -c Release` in the project root.
The Blish HUD build target creates `bin/Release/net472/MountSelector.bhm`.

Run `dotnet run --project Checks -c Release` with the .NET 10 SDK to test input, shortcut imports, layout, combat and mount selection. The tests use simulated input and do not require a running game.

The [listing files](Listing/) include the [module icon](Listing/hero.png), [profile](Listing/Profile.md), [summary](Listing/Summary.txt) and [release notes](Listing/ReleaseNotes.md). Blish HUD manages installation and updates.
