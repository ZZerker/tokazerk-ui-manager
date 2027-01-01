<p align="center">
  <img src="src/App/Assets/logo/tokazerk-banner-transparent.png" alt="TokaZerk UI Manager" width="600">
</p>

# TokaZerk UI Manager

Installs, updates and configures the [TokaZerk UI](https://github.com/tokajer/TokaZerkUI) for Dark Age of Camelot. One file, nothing to install, for Windows and Linux.

The UI is made for **Eden**. You can also install it on **Blackthorn** and get the maps and the war map that fit there, but some windows and information may be wrong or missing.

> Please report problems under [Issues](https://github.com/ZZerker/tokazerk-ui-manager/issues).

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
| **Installation** | Install or update the UI, restore a previous UI, update the manager |
| **Maps** | Zone maps in 256, 512 or 1024 px, with or without labels. War maps with or without zone names. On Blackthorn you only choose the size. The page shows a zone map and the war maps of all realms |
| **Fonts & Windows** | Font sizes and other versions of some windows (see below). A game screen next to them shows every change at once: open and move windows, switch tabs, use the chat. Point at an option to see which windows it changes |
| **Settings** | Include beta releases of the UI, of the manager, or of both |

Choose what you like and click **Apply**. Restart the game if it was open.

When a new UI or new maps are out, the manager tells you at the start. Your fonts, windows and map choices are kept when you update.

### Window options

The tool marks our own choice with "TokaZerk (standard)". Choices that your installed UI does not have yet are greyed out.

| Option | Choices (the first one is the default) |
|---|---|
| Floating bars | Round or square ends |
| Floating bar size | Health, endurance and power bar in normal, medium or small |
| Colour-blind mode | Off or on. On, bars and group windows avoid red and green, and choices without a colour-blind version (purple targets, bar colours) are greyed out. Your own selection comes back when you turn it off |
| Health bar colour | Red, green, blue or purple. Like the next three, for the floating bars, the Summary windows and the target windows; the group windows keep their colours |
| Power bar colour | Yellow, blue or purple |
| Endurance bar colour | Green, yellow or orange |
| Target bar colour | Blue, purple, red, green or orange |
| Experience bars | Normal, one line or segments only |
| Target window | Blue or purple |
| Summary window | Normal, compact or wide, each with a blue or purple target bar |
| New Summary window | Normal or HUD |
| Performance meter | Normal or signal bars |
| Floating group | List, healer (3 x 3 tiles with yourself in the middle), two columns, two rows or a slim list. Each also inverted: only the missing health is red, a full bar is invisible. Healer, two columns and two rows also with status colours: bar and frame take the colour of mez, stun, root, disease, poison or nearsight |
| Group buffs | Normal, wide (four members side by side), one row or one column |
| Group Helper | Normal, inverted (only the missing health is red, a full bar is invisible) or with status colours: the health bar and the frame take the colour of mez, stun, root, disease, poison or nearsight |
| Healers Helper | Normal, wide tiles, one row, with buffs, with your target in the middle, large or small tiles with power and endurance bars (also inverted: only the missing health is red, and each of them with status colours), with a frame in the colour of the status, or with colours and patterns for colour-blind players |
| Mini group | Two columns, horizontal or one column. The two columns and the one column also mirrored for the right edge of the screen |
| Floating target | With buttons (Face, Follow, Stick, Invite, Assist, Attack), compact or wide |
| Pet window | Normal, small or wide |
| Mini stats and resists | Three columns or one |
| Compass | Round, bar, transparent bar, 3D ring or transparent ring, each normal, small or large |
| Concentration | Normal, small, long, transparent or only the bar |
| Merchant window | Normal or long |
| Commands | Normal, horizontal or vertical |
| Pulse icon | Normal or small |
| Status window | Normal or small |
| Clock | Normal, small or large |
| Money | Small, large, or with ping and FPS |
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
| No stable release is found | Tick **Include beta releases of the UI** on the Settings page |
| Something else goes wrong | Click **Copy details** and paste the text into a new [issue](https://github.com/ZZerker/tokazerk-ui-manager/issues) |

The log and the settings of the manager are here:

- Windows: `%APPDATA%\TokaZerkUIConfig`
- Linux: `~/.config/TokaZerkUIConfig`
