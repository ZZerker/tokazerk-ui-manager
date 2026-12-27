# TokaZerk UI Manager

Installs, updates and configures the [TokaZerk UI](https://github.com/tokajer/TokaZerkUI) for Dark Age of Camelot. One file, nothing to install, for Windows and Linux.

Works with **Eden** and **Blackthorn**. Both get the same UI and the same maps.

> The manager is in beta. Please report problems under [Issues](https://github.com/ZZerker/tokazerk-ui-manager/issues).

## Quick start

1. Download the newest version from [Releases](https://github.com/ZZerker/tokazerk-ui-manager/releases):
   - Windows: `TokaZerkUIManager-win-x64.exe`
   - Linux: `TokaZerkUIManager-linux-x64`
2. Close the game and start the file.
3. Check the game folder. If yours was not found, click **Browse...** and choose the folder that contains `camelot.exe`.
4. Click **Install TokaZerk UI**.
5. Start the game.

**Windows:** the file is not signed, so Windows may warn you. Click **More info**, then **Run anyway**.

**Linux:** make the file executable first:

```bash
chmod +x TokaZerkUIManager-linux-x64
./TokaZerkUIManager-linux-x64
```

## What it can do

| Page | Options |
|---|---|
| **Installation** | Install or update the UI, restore a previous UI, update the manager, include beta releases |
| **Maps** | Zone maps in 256, 512 or 1024 px, with or without labels. War maps with or without zone names |
| **Fonts & Windows** | Font sizes and other versions of some windows, with a preview (see below) |

Choose what you like and click **Apply**. Restart the game if it was open.

When a new UI or new maps are out, the manager tells you at the start. Your fonts, windows and map choices are kept when you update.

### Window options

| Option | Choices (the first one is the default) |
|---|---|
| Floating bars | Round or square ends |
| Target window | Blue or purple |
| Summary window | Normal or compact |
| New Summary window | Normal or HUD |
| Performance meter | Normal or signal bars |
| Your arrow on the maps | Pink, red or the classic red drop |
| War map symbols | 3D or classic |

### Maps in the Eden launcher (Windows only)

The Maps page can also put our maps into the Eden launcher.

- Close the launcher first. Windows asks for permission.
- Launcher updates can overwrite these maps. The manager notices that and offers to install them again.
- Untick the box and click **Apply** to get the original maps back.

## Your files are safe

- The manager replaces the folder `ui/custom` as a whole. Whatever was in it is first saved as a zip in `ui/backups`.
- To go back, use **Restore a previous UI** on the Installation page.
- Of older TokaZerk UI versions, only the newest backup is kept. Backups of other UIs are never deleted.
- If you cancel or a download fails, your current UI stays as it was.

**Did you change files in `ui/custom` yourself?** An update replaces them. You find them in the backup zip.

## Problems

| Problem | What to do |
|---|---|
| The game folder is not found | Click **Browse...** and choose the folder with `camelot.exe` |
| The manager may not write to the game folder | Click **Restart as administrator** (Windows), or give your user write access |
| No stable release is found | Tick **Include beta releases** |
| Something else goes wrong | Click **Copy details** and paste the text into a new [issue](https://github.com/ZZerker/tokazerk-ui-manager/issues) |

The log and the settings of the manager are here:

- Windows: `%APPDATA%\TokaZerkUIConfig`
- Linux: `~/.config/TokaZerkUIConfig`

## Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). The preview comes from [daoc-ui-forge-core](https://github.com/tokajer/daoc-ui-forge-core), which is a submodule:

```bash
git clone --recurse-submodules https://github.com/ZZerker/tokazerk-ui-manager.git
cd tokazerk-ui-manager
dotnet run --project src/App
dotnet test TokaZerkUIConfig.slnx
```

| Folder | Content |
|---|---|
| `src/Domain` | Rules and data: options, versions, map packs, error messages |
| `src/Application` | What the manager does: install, update, apply, find updates |
| `src/Infrastructure` | Files, GitHub, finding the game, preview |
| `src/App` | The windows, made with Avalonia |
| `tests` | Tests for Domain, Application and Infrastructure |

### Where the downloads come from

| Content | Repository | File in the release |
|---|---|---|
| UI | [tokajer/TokaZerkUI](https://github.com/tokajer/TokaZerkUI) | `TokaZerkUI-nomaps-v<version>.zip` |
| Zone maps | [ZZerker/daoc-ui-maps](https://github.com/ZZerker/daoc-ui-maps) | `daoc-ui-maps-<size>-<labels or nolabels>.zip` |
| War maps | same | `daoc-ui-maps-warmaps-<labels or nolabels>.zip` |
| Launcher maps | same | `daoc-ui-maps-launcher-maps.zip` |

The manager finds these files by name. If a name changes, it no longer finds the download.

### Adding a UI option

The options for windows are listed in `src/Domain/Variant.cs`. Each choice names a folder below `Options/` in the UI and the files it replaces. A new option also needs a property in `src/Domain/VariantSelection.cs`, the page and the preview then show it by themselves. If such a folder or file is renamed in the UI, change it here too.

### Publishing a release

Every push to `main` builds the manager and runs the tests on Windows and Linux. A version tag also publishes a release:

```bash
git tag v1.0.0-beta.4
git push origin v1.0.0-beta.4
```

- `v1.2.3` is a stable release, `v1.2.3-beta.4` is a beta.
- Push only the one tag, never all of them.
- The manager updates itself, so every published release reaches the users.
