# Quoxdoo's Mount Wheel

**Hold middle mouse, point at a mount and release to ride.** Already mounted? Press to dismount. Keep holding to open the wheel and choose your next ride.

![The pointer highlights the Griffon on the mount wheel under a starry sky in Guild Wars 2.](Listing/griffon-hover.png)

## Set up in three steps

These instructions apply once the module is available in Blish HUD’s repository.

1. In **Blish HUD → Settings → Module Repo**, find **Quoxdoo's Mount Wheel** and select **Install**. Under **Manage Modules**, select it and click **Enable Module**.
2. In **GW2 → F11 → Control Options → Mounts**, give each mount you use its own keyboard shortcut. Leave middle mouse unbound. Select **Export** at the bottom of Control Options.
3. In **Module Settings → Quoxdoo's Mount Wheel → Shortcuts**, select **Read latest export**, check the keys and click **Apply**. You can also double-click a key to enter it manually.

Try it on foot with the cursor visible. Release in the center to cancel. If you already dismounted, you’ll stay on foot.

## Make it yours

Under **Wheel**, click portraits to show or hide mounts. Drag one onto another to swap positions. Mounts blocked by combat dim in place. Hover to see **In combat**.

No API key or extra account is required. With **Use account mounts** on, Blish’s optional **Account** and **Unlocks** permissions dim locked mounts in settings. **Progression** checks Skyscale’s Combat Launch mastery. GW2 handles cooldowns.

## Build from source

On Windows with the .NET SDK, run `dotnet build -c Release` in the project root.
The Blish HUD build target creates `bin/Release/net472/MountSelector.bhm`.

The [listing files](Listing/) include the [module icon](Listing/hero.png), [profile](Listing/Profile.md), [summary](Listing/Summary.txt) and [release notes](Listing/ReleaseNotes.md). Blish HUD manages installation and updates.
