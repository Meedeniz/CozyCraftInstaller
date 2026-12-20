# Minecraft Launcher integration

## What to expect

1. Install the [official Minecraft Launcher](https://help.minecraft.net/hc/en-us/articles/23907917790093) for Windows. Start Java Edition once to initialize the installation list, then close Minecraft and the launcher. Keep them closed throughout setup.
2. Review and approve the CozyCraft plan. The installer creates a separate game directory for each matching release of Minecraft Java. A new release leaves your previous installation and worlds available under their original version.
3. Reopen the launcher and choose **Minecraft: Java Edition → Installations → CozyCraft 26.3** for a 26.3 installation. Look for the **lit furnace** icon. Allow modded installations in the launcher's view filters if necessary. You can also choose the saved installation from the [Play screen](https://help.minecraft.net/hc/en-us/articles/360034754852-Changing-game-versions-).
4. Sign in only through the official launcher with your licensed account. Allow downloads on first play. The launcher manages the Java runtime, base game, assets and loader libraries. It may show a warning for modified installations. CozyCraft leaves the default selection, filters and account files alone.

## Files and safeguards

The Windows app checks the Microsoft Store package family or the standard desktop launcher executable location. It expects one initialized profile list under `%APPDATA%\.minecraft`. Both file names supported by Fabric are recognized. Setup stops if both files exist because writing to the wrong one could leave the profile invisible. It also declines to rewrite legacy profile lists with embedded authentication fields.

| Relative path | Purpose |
| --- | --- |
| `launcher_profiles.json` or `launcher_profiles_microsoft_store.json` | Adds or updates the single entry `cozycraft-<game>`. Preserves other entries and global settings byte for byte. |
| `versions/cozycraft-fabric-loader-<loader>-<game>/` | Contains the Fabric client definition with a separate ID. Existing Fabric installations keep their definitions. |
| `CozyCraft/instances/<game>/` | Holds the installation's own mods, packs, game settings and worlds. The keyless preview uses 26.3. Approved live checks can select a newer shared release. |

Setup checks the [Fabric Meta client profile](https://meta.fabricmc.net/v2/versions/loader/26.3/0.20.1/profile/json) for the selected game and loader, the Knot client entry point, known JVM flags and approved Fabric Maven coordinates. Only the local version ID changes. A previously installed definition must match the provider data except for the two timestamps that Fabric regenerates. Unsupported changes in the Fabric schema or JVM flags require a CozyCraft update.

Registration stages and verifies the metadata on disk before replacing the launcher list. It refuses conflicting IDs or game directories, detected running clients, links in managed paths, malformed metadata and concurrent changes to the launcher list. A registration failure rolls back a newly created version definition. The installer does not read process command lines. Close even a custom Java client before starting setup because a client without a recognizable window title or bundled runtime can evade process detection.

## Integration references and release check

The integration follows Fabric's [client installer](https://github.com/FabricMC/fabric-installer/blob/master/src/main/java/net/fabricmc/installer/client/ClientInstaller.java) and [launcher profile installer](https://github.com/FabricMC/fabric-installer/blob/master/src/main/java/net/fabricmc/installer/client/ProfileInstaller.java). Fabric documents the [profile endpoint](https://meta.fabricmc.net/) and the need to [close both applications](https://docs.fabricmc.net/players/installing-fabric/windows). The local launcher profile format may change with launcher updates.

Before release, check the installation in the actual launcher, use its folder button to confirm the isolated game directory, then start a disposable world. Verify the selected shader, resource packs and mod features in the running client. Reinstall after closing the game and confirm that the same world is still present and there is only one matching launcher entry. A successful metadata test alone cannot establish that the launcher displayed the entry or the game loaded.
