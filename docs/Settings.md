# Profile preset

`PackSettings.Apply` runs in the isolated staging directory after artifact verification. It reads archive entries in place. It never unpacks mods, copies global settings or opens a world. An unknown data version, missing built-in pack or changed shader option stops the install before registration.

## Startup

Setup writes these values only to the CozyCraft instance's `options.txt` on installation and update.

| Key | Value | Effect |
|---|---|---|
| `fullscreen` | `true` | Request fullscreen at launch. |
| `exclusiveFullscreen` | `false` | Use [Minecraft 26.3 borderless fullscreen](https://www.minecraft.net/en-us/article/minecraft-java-edition-26-3) on Windows. |
| `onboardAccessibility` | `false` | Skip the initial Welcome to Minecraft prompt about Narrator and accessibility settings. |

The three keys were checked against the 26.3 client's `Options` class. Completing the welcome screen sets `onboardAccessibility` to false. The installer preserves the player's Narrator mode and keyboard shortcut. It also leaves Minecraft's crash recovery flag alone. A failed startup can cause Minecraft to return to windowed mode for recovery.

## Player footsteps

The installer caps `volume.clientPlayerVolume` at 25 in `config/presencefootsteps/userconfig.json5` or the legacy `.json` file. This is a 75% reduction in gain relative to the default 100. A quieter setting survives repeated installations. Other players, mobs, music and master gain are unaffected. See [the volume options](https://github.com/Sollace/Presence-Footsteps/blob/1.15.0%2B26.3/src/main/java/eu/ha3/presencefootsteps/PFConfig.java), [sound engine](https://github.com/Sollace/Presence-Footsteps/blob/1.15.0%2B26.3/src/main/java/eu/ha3/presencefootsteps/sound/SoundEngine.java) and [Kirin file precedence](https://github.com/MineLittlePony/Kirin/blob/1.22.2%2B26.3/src/main/java/com/minelittlepony/common/util/settings/HeirarchicalJsonConfigAdapter.java). The parser supports the comments and trailing commas found in generated Kirin files. Hand-edited JSON5 extensions such as unquoted keys may need correction before installing.

## What the player sees

The installer writes the following priority order to `options.txt`. Minecraft stores the lowest priority first, so the in-game list shows the reverse. The installer checks the preset against the staged files for 26.3. Each embedded pack was also located in its owning mod's archive.

| Priority, low to high | Entry in a clean profile | Source |
|---|---|---|
| 1 | `vanilla` | Minecraft |
| 2 | `continuity:default` | [Default Connected Textures](https://modrinth.com/mod/continuity/version/Jt2sCWTQ) |
| 3 | `continuity:glass_pane_culling_fix` | [Glass Pane Culling Fix](https://modrinth.com/mod/continuity/version/Jt2sCWTQ) |
| 4 | `file/animated-items 1.21.x-26.4 - v1.7.1.zip` | [Animated Items](https://api.modrinth.com/v2/version/dTBLoIsL), includes 26.3 in its supported versions |
| 5 | `file/Actually 3D Stuff.zip` | [Actually 3D Stuff](https://modrinth.com/resourcepack/405SacPR/version/4V80raWR) |
| 6 | `file/FreshAnimations_v1.11.2_26.1+.zip` | [Fresh Animations](https://modrinth.com/resourcepack/50dA9Sha/version/xfE3qfr5) |
| 7 | `subtle_effects:biome_color_water_particles` | [Biome Water Color Particles](https://modrinth.com/mod/4q8UOK1d/version/igsrd43g) |
| 8 | `holdmyitems:pack_test` | [Example Pack!](https://modrinth.com/mod/hold-my-items/version/oPZbBEqa) |
| 9 | `file/Visual Effects+.zip` | [Visual Effects+](https://modrinth.com/resourcepack/visual-effects-plus/version/gWRRuDUY), highest priority |

The four ZIP names come from the approved plan. If the CozyCraft profile has other selected packs, they retain their relative order above vanilla and below this preset. Reinstalling reapplies these selections and the three preferences below.

| File relative to the CozyCraft instance | Preference | Verification |
|---|---|---|
| `config/holdmyitems.json` | `blocksAs3D` set to JSON `true` | [Hold My Items 6.0.1](https://modrinth.com/mod/hold-my-items/version/oPZbBEqa) uses the mod ID `hmi_animations` and registers its example pack under a different namespace. The file and field were checked in its shipped `HmiConfig`. Keep the [Iris crash fix](https://www.curseforge.com/minecraft/mc-mods/hold-my-items-iris-crash-fix/files/10247669) installed for [3D cutout blocks](https://github.com/IrisShaders/Iris/issues/3554). |
| `config/iris.properties` | `enableShaders=true` and `shaderPack=ComplementaryReimagined_r5.10.1.zip` | [Iris 1.12.3](https://modrinth.com/mod/iris/version/fvZhQOqk) reads both keys in [IrisConfig](https://github.com/IrisShaders/Iris/blob/26.3/common/src/main/java/net/irisshaders/iris/config/IrisConfig.java). |
| `shaderpacks/ComplementaryReimagined_r5.10.1.zip.txt` | `HELD_LIGHTING_MODE=2` | [Complementary r5.10.1](https://modrinth.com/shader/complementary-reimagined/version/fokAwHpM) maps this value to **Dynamic Handheld Lighting → Normal** in `shaders/lang/en_US.lang`. The setting appears in `shaders/shaders.properties`. [Iris](https://github.com/IrisShaders/Iris/blob/26.3/common/src/main/java/net/irisshaders/iris/Iris.java) reads the adjacent text file and may remove it when the values equal the defaults. |

## Visual checks

Check a diamond in the inventory as well as a held item. Actually 3D Stuff can supply a different model in the player's hand. The Animated Items file includes its own animation metadata. Continuity supplies optional emissive textures.

Visual Effects+ uses Polytone. Its author recommends top priority, which Setup applies. The installer leaves fog occlusion and viewing distance at the player's settings. The author recommends disabling fog occlusion on faster systems. The selected Iris shader and weather mods can change how clouds, fog, rain and particles look. Check in game before publishing.

## Validation and limits

Setup uses options version **5023** for 26.3, **5136** for 26.4 and **5141** for 26.4.1. All three require Java 25. On a newer release, after installation approval, Setup verifies the Mojang metadata and client hashes and reads the data version, Java version and required options constants in memory. An unexpected format, missing preset entries, or a client larger than 128 MiB stops the install before the profile changes. The example filenames above are for the reference installation. To verify a data version, follow the release entry in [Mojang's version manifest](https://piston-meta.mojang.com/mc/game/version_manifest_v2.json), verify the client JAR against the [version metadata](https://piston-meta.mojang.com/v1/packages/8a56e718e635b6285e362744be29149f3402cc6c/26.3.json), then read `world_version` from its internal `version.json`. Knowing the format for another game version does not establish pack compatibility.

For a release check, open the CozyCraft installation in the official Launcher, inspect the active pack list, confirm Iris loaded the shader, then hold a torch and a campfire in a new test world. File verification alone cannot establish GPU compatibility, successful shader compilation or correct in-game rendering.
