# Quoxdoo's Mount Wheel

**Hold the middle mouse button, point at a mount and release to ride.** Already riding? Tap to dismount or keep holding to switch straight from your Jackal to your Griffon.

In **1.8.3**, the same wheel lets you [equip your fishing rod or summon your skiff](#fishing-and-skiff) and tells you when your [Skyscale needs Combat Launch](#mounting-in-combat).

![The pointer highlights the Griffon on the mount wheel under a starry sky in Guild Wars 2.](Listing/griffon-hover.png)

## Set up in three steps

You can use [Quoxdoo's Mount Wheel](https://blishhud.com/modules/?module=fguth.mountselector) without an extra account or API key.

1. **Install in Blish HUD.** Open **Settings → Module Repo**, find **Quoxdoo's Mount Wheel** and click **Install**. Enable it under **Manage Modules**.
2. **Export from GW2.** In **F11 → Control Options → Mounts**, give each mount you use its own keyboard shortcut. Leave middle mouse free. For Fishing and Skiff, set separate keys for **Start Fishing** and **Summon Skiff** under **Mastery Skills**. Click **Export** at the bottom of Control Options.
3. **Import into Mount Wheel.** In the module’s **Shortcuts** tab, select **Read latest export**, review the keys and click **Apply**. If you change your GW2 shortcuts, repeat the export and import or double-click a key to edit it manually.

Try it on foot with the cursor visible. By default, release in the center to cancel. While riding, you dismount as soon as you press the button, so releasing in the center leaves you on foot.

## Fishing and Skiff

**At the shore**, hold the wheel open and point to either icon below the mounts. Its name appears in the center. Release over the **fish** on the left to equip your rod or the **sailboat** on the right to summon your skiff.

![Fishing highlighted on the left, with Skiff on the right at the water’s edge.](Listing/shore-fishing.jpg)

Here’s how the wheel changes with both shortcuts set to **Near water**.

| Swimming at the surface | On higher ground |
| --- | --- |
| ![Skiff is the only icon below the wheel while swimming at the surface.](Listing/swimming-skiff.jpg) | ![Griffon highlighted on higher ground with only mount portraits visible.](Listing/land-griffon.jpg) |
| Skiff moves to the center below the wheel. | Both icons disappear, leaving just your mounts. |

In **Shortcuts**, choose when each icon appears. **Near water** uses your elevation, so try **Always** at a high dock or inland lake. **Off** hides the icon. You can use either shortcut on its own. An action without a key stays hidden.

Fish from shore or the deck of an anchored skiff. You cast and reel in each catch yourself.

## Make it yours

- **Wheel** · Drag portraits to swap places. Click a mount to show or hide it.
- **Shortcuts → Hold** · Choose a mouse button or select **Keyboard → Set hold key**. Pick one free key without modifiers. If your MMO mouse sends a keystroke, choose that same key.
- **Behavior → Quick tap** · Choose a favorite to ride with a tap on foot. Hold to open the wheel as usual.
- **Behavior → Last mount in center** · On foot, release in the center to ride your last mount again.
- **Behavior → Action Camera** · Bind the same key or button to **Disable Action Camera** in GW2. Holding shows the cursor. Releasing returns you to aiming.

If a shortcut such as `Shift + \` is missing, read your export again or double-click that mount’s key. Check the preview before applying, especially on non-US keyboards.

## Mounting in combat

Mounts blocked by combat dim in place. Hover over a portrait to see **In combat**.

Your Skyscale uses its regular shortcut in combat. GW2 requires [Combat Launch](https://wiki.guildwars2.com/wiki/Combat_Launch) and handles the three-minute recharge. In **1.8.3**, hover over the Skyscale to check your mastery.

- **Train Combat Launch** means you need tier 5 of Flight Training.
- **Check Combat Launch** means the wheel couldn’t verify your training. You can still try.

For automatic checks, turn on **Wheel → Use account mounts**. In Blish HUD, allow **Account** and **Progression** for Combat Launch. Allow **Account** and **Unlocks** to hide locked mounts from the wheel and dim them in settings.

## How it was made

Quoxdoo designed the wheel and used AI to write the code and generate the mount portraits. The wheel’s brush strokes and layout are drawn programmatically.

## License

The module source code and tests are available under the [MIT License](LICENSE). This license excludes the artwork, icons, screenshots and other media. Third-party dependencies keep their own licenses.

## Build from source

On Windows with the .NET SDK, run `dotnet build -c Release` in the project root.
The Blish HUD build target creates `bin/Release/net472/MountSelector.bhm`.

Run `dotnet run --project Checks -c Release` with the .NET 10 SDK to test input, shortcut imports, layout, combat and mount selection. The tests use simulated input and do not require a running game.

The [listing files](Listing/) include the [module icon](Listing/hero.png), [profile](Listing/Profile.md), [summary](Listing/Summary.txt) and [release notes](Listing/ReleaseNotes.md). Blish HUD manages installation and updates.
