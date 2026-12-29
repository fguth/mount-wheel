# Quoxdoo's Mount Wheel

**Switch from Jackal to Griffon in one motion.** Hold **middle mouse**, point at your next mount, and release. A quick click dismounts you. Release outside the wheel to cancel.

Drag your favorite mounts into place and hide the ones you rarely ride. Use the outer ring to **start fishing** or **summon your skiff**. With **1.9**, you can also **set a Jade Bot waypoint**, **scan for rifts**, and move the mastery icons around the rim.

[Install through Blish HUD](https://blishhud.com/modules/?module=fguth.mountselector) · No extra account or API key required.

![The pointer highlights Griffon under a starry sky in Guild Wars 2.](Listing/griffon-hover.png)

## Set up once

1. In **Blish HUD → Module Repo**, install **Quoxdoo's Mount Wheel**. Enable it under **Manage Modules**.
2. In GW2, open **F11 → Control Options**. Assign a separate key to each mount and mastery you use under **Mounts** and **Mastery Skills**. Leave middle mouse free, then click **Export**.
3. In Mount Wheel, open **Shortcuts → Read latest export**. Review the keys and click **Apply**.

These examples show **1.9.4** with sample keys. If you change a key in GW2, export again or double-click its entry in **Shortcuts** to match it.

![Shortcuts with example keys for mounts and masteries and the Read latest export button.](Listing/1.9.4/shortcuts.png)

## Reorder your mounts

In **Mounts**, drag one portrait onto another to swap them. Here, Griffon takes Raptor’s spot at the top. Drop a portrait in the center to hide it, or click its tile to bring it back.

![Griffon moves to the top of the wheel and swaps places with Raptor.](Listing/1.9.4/mounts-drag.gif)

## Move your masteries

In **Masteries**, drag an outer icon around the rim and release to place it. Here, Jade Waypoint moves to the bottom. Fishing and Skiff slide aside together.

![Jade Waypoint moves from the left to the bottom as Fishing and Skiff move to the right.](Listing/1.9.4/masteries-drag.gif)

Drag either water icon to move the pair. To cancel a mastery drag, release in the center. **Reset order** restores both rings and keeps your shortcuts.

## Choose how the wheel opens

In **Behavior**, set **Hold to open** to a mouse button or keyboard key. **Quick release** is optional. With **First on wheel** selected, press and release quickly on foot to ride your first mount. Keep holding to choose another.

![Behavior with middle mouse set to open the wheel and First on wheel selected for Quick release.](Listing/1.9.4/behavior.png)

**Quick release** is off by default. It triggers within 0.2 seconds if the pointer stays still. **Last mount in center** lets you hold the wheel open and release in the center to ride your previous mount.

For **Action Camera**, bind the same button or key to **Disable Action Camera** in GW2. This shows the pointer while you hold the wheel open.

[View still screenshots of a mount swap](Listing/1.9.4/mounts-drag.png) and [a mastery move](Listing/1.9.4/masteries-drag.png).

## Mastery shortcuts

Assign each skill its own key in **F11 → Control Options → Mastery Skills**. The shared **Activate Mastery Skill** binding won’t work. All four icons appear in the editor so you can plan your layout. In game, an unbound skill stays hidden.

| GW2 action | Default position | When you can use it |
| --- | --- | --- |
| Set Jade Bot Waypoint | Left | On open-world ground outside combat |
| Scan for Rift | Right | In the open world, even in combat |
| Start Fishing | Bottom left | Outside combat, on land or an anchored skiff |
| Summon Skiff | Bottom right | Outside combat, on land or swimming at the surface |

Dimmed icons stay in place. Hover to check their status. Releasing over one closes the wheel. Choose **Off** in **Masteries** to hide an icon without losing its key.

After you use **Scan for Rift** from the wheel, hover over the icon to see **Scanning...** during the cast. The [eight-second recharge](https://wiki.guildwars2.com/wiki/Scan_for_Rift) starts after the estimated 3.5-second cast. Blish can’t see interruptions or casts made outside the wheel.

## Fishing and Skiff

**Near water** uses elevation, so try **Always** at a high dock or inland lake. While swimming at the surface, Fishing dims and Skiff stays available. You still cast and reel in each catch yourself.

## Mounting in combat

Hover over a dimmed portrait to check its status. **In combat** means you need to leave combat to use it.

Skyscale uses its regular shortcut. GW2 requires [Combat Launch](https://wiki.guildwars2.com/wiki/Combat_Launch) and handles the three-minute recharge.

- **Train Combat Launch** means you need tier 5 of Flight Training.
- **Check Combat Launch** means the wheel couldn’t verify your training. You can still try.

For automatic checks, enable **Mounts → Use account mounts**. In Blish HUD, allow **Account** and **Unlocks** to hide locked mounts, plus **Progression** to check Combat Launch and mastery unlocks.

## How it was made

Quoxdoo designed the wheel and used AI to write the code and generate the mount portraits. The wheel’s brush strokes and layout are drawn programmatically.

## License

The module source code and tests are available under the [MIT License](LICENSE). This license excludes the artwork, icons, screenshots and other media. Third-party dependencies keep their own licenses.

Guild Wars 2 mastery icons © ArenaNet, LLC. Sources on the Guild Wars 2 Wiki include [Jade Bot](https://wiki.guildwars2.com/wiki/File:Jade_Bot-_Personal_Waypoint.png), [Scan for Rift](https://wiki.guildwars2.com/wiki/File:Scan_for_Rift.png), [Start Fishing](https://wiki.guildwars2.com/wiki/File:Start_Fishing.png) and [Summon Skiff](https://wiki.guildwars2.com/wiki/File:Summon_Skiff.png).

## Build from source

On Windows with the .NET SDK, run `dotnet build -c Release` in the project root.
The Blish HUD build target creates `bin/Release/net472/MountSelector.bhm`.

Run `dotnet run --project Checks -c Release` with the .NET 10 SDK to test input, shortcut imports, layout, combat and mount selection. The tests use simulated input and do not require a running game.

The [listing files](Listing/) include the [module icon](Listing/hero.png), [profile](Listing/Profile.md), [summary](Listing/Summary.txt) and [release notes](Listing/ReleaseNotes.md). Blish HUD manages installation and updates.
