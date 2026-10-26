# PS5 Logo Changer

[![Release Stage](https://img.shields.io/badge/stage-Alpha-red.svg)](https://github.com/)
[![Target Framework](https://img.shields.io/badge/.NET-7.0--windows-blue.svg)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/platform-PS5%20Jailbreak-black.svg)](https://github.com/)
[![License](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

A Windows desktop utility designed for jailbroken PlayStation 5 consoles to customize home-screen assets, game logos, and concept metadata directly through an active FTP connection.

---

> [!CAUTION]
> ### ⚠️ Alpha Stage Disclaimer — Use at Your Own Risk
> **PS5 Logo Changer is currently in active ALPHA development.**
> - Expect bugs, incomplete features, and potential unexpected behavior.
> - This software modifies and overwrites `/system_data/priv/mms/app.db` on your console.
> - An interrupted write, corrupted database, or conflict can cause database rebuilds or kernel panics on the console.
> - **Always make a manual backup of `/system_data/priv/mms/app.db` before using this tool.**
> - Make sure **all games and applications are closed** on your PS5 before applying changes.

---

<img width="855" height="483" alt="image" src="https://github.com/user-attachments/assets/a5c78355-b8f0-4c47-93c2-47313ca5575b" />

## 🎮 What It Does

- **Direct PS5 FTP Integration**: Connects seamlessly to your console's FTP server (default port `2121`).
- **Database Inspection**: Automatically downloads and reads `/system_data/priv/mms/app.db` to parse installed games and their metadata.
- **SteamGridDB Integration**:
  - Search and fetch official and community transparent logos directly from SteamGridDB using the game title.
  - Interactive Logo Picker popup displaying logo previews and image resolutions to select the best match.
  - Configurable in Settings (requires a free SteamGridDB API key; keys are saved only to your local machine).
- **Custom Game Logos**:
  - Automatically loads and previews existing logos stored on the console when clicking any game entry.
  - Choose local `.png` files via **Browse PNG...** or fetch directly via **SteamGridDB**.
  - Picking an image automatically stages the logo for update—no extra button clicks required.
  - Automatic sanitization of special characters in game titles to ensure clean filesystem paths on the console.
- **Staged Edits & Batch "Apply Changes" Workflow**:
  - Edits to logos and descriptions are made to a local working copy of `app.db` first.
  - Staged logos preview instantly from local disk even when navigating between different games.
  - A dynamic **Apply Changes (N)** button displays the number of pending changes.
  - Batch uploads all staged PNGs first, and only uploads the modified `app.db` once all images succeed (preventing broken logo references).
- **Game Description Editor**:
  - View and edit the `description` column for any selected game.
  - Dedicated **Update Description** button with a 150-character limit (allows empty/null values).
- **Search & Quick Filters**:
  - Real-time search box to find titles quickly.
  - One-click **Missing Logo** filter to display only games without an assigned logo.
- **Persistent Local Settings**:
  - Configure and save your PS5 FTP IP Address, FTP Port, Logo save directory, and SteamGridDB API key.
  - Settings are saved securely to your local Windows profile (`%APPDATA%\PS5-Logo-Changer\settings.json`) and are never committed to version control.
- **Modern Dark Glass UI**:
  - Built with a sleek dark theme featuring subtle borders and smooth visual feedback.

---

## 📋 Requirements

1. **PC (Windows)**:
   - Windows 10 or 11 (64-bit)
   - Self-contained executable requires **no prerequisites** installed!
   - (Optional) [.NET 7.0 SDK](https://dotnet.microsoft.com/download/dotnet/7.0) only if compiling from source.
2. **PlayStation 5 Console**:
   - Jailbroken PS5 with homebrew/FTP server running (e.g., etaHEN, ftps5, or similar background FTP payload).
   - Write access to `/system_data/priv/mms/app.db` and `/user/data/`.
   - Both your PC and PS5 must be connected to the same local network (LAN / Wi-Fi).

---

## 🚀 How to Use

### 1. Configure Connection & API Settings
1. Launch **PS5 Logo Changer**.
2. Click **⚙ Settings** in the top-right corner.
3. Enter your PS5's local IP address (e.g., `192.168.1.100`) and FTP Port (`2121`).
4. (Optional) Set your preferred remote logo directory (default: `/user/data/GameLogos/`).
5. (Optional) Under **API Setup**, check **SteamGridDB** and enter your free API key (click the helper link in the app to get a free key).
6. Click **Save**, then click **Go Back** to return to the main screen.

### 2. Connect to Your PS5
1. On the **Logo Change** screen, click **Connect**.
2. The status indicator will turn green (`● Connected`), and the utility will download and parse `app.db`.
3. The table will populate with all installed games sorted alphabetically (A–Z).

### 3. Change a Game Logo
1. Select a game from the table.
2. If the game already has a logo assigned on the console, it will download and display in the **Logo Preview** box.
3. Choose a replacement logo using either method:
   - **⬇ SteamGridDB**: Search online for logos matching the game title, select your favorite in the popup picker, and click **Select**.
   - **Browse PNG...**: Select a local `.png` file from your PC.
4. The logo is automatically staged, previewed locally, and the **Apply Changes** button will increment (`Apply Changes (1)`).

> [!NOTE]
> - **Instant Change**: If applying a logo to a game that did *not* previously have one, the change is instant.
> - **Otherwise**: Open and close the game on the PS5 to refresh the cached logo.

### 4. Edit Game Description
1. Select a game from the table.
2. In the **Description** box on the right, edit or enter new text (maximum 150 characters).
3. Click the **Update Description** button located directly beneath the text box.
4. The change is staged locally and reflected in the table and **Apply Changes** counter.

### 5. Apply Changes to PS5
1. When you are ready to upload your modifications, click **Apply Changes (N)**.
2. Review the batch summary confirmation dialog (ensure all games/apps are closed on the PS5).
3. The utility will upload all staged PNG images to the PS5 and then commit the modified `app.db`.

---

## 🛠️ Building from Source

To compile the application as a standalone, single-file executable containing all dependencies:

```bash
# Clone the repository
git clone https://github.com/your-username/PS5-Logo-Changer.git

# Navigate into the project folder
cd PS5-Logo-Changer

# Publish single-file self-contained release executable
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The standalone executable (`PS5 Logo Changer.exe`) will be generated in:
`bin/Release/net7.0-windows/win-x64/publish/`

---

## 🗺️ Roadmap & Upcoming Features

- [x] **SteamGridDB Integration**: Automatic logo search, modal picker, and local API key management.
- [x] **Staged Edits & Batch Apply**: Edit multiple games offline and apply changes all at once.
- [ ] **API Scraper Integration** *(Work in Progress)*:
  - ScreenScraper.fr metadata & asset search.
  - Launchbox database search.
- [ ] **Icon Change Module**: Customizing application icons and square tiles.
- [ ] **Automatic Backup Manager**: One-click local backup and restore for `app.db`.

---

## ⚖️ License & Disclaimer

This project is open-source software provided under the [MIT License](LICENSE).

This tool is not affiliated with, endorsed by, or associated with Sony Interactive Entertainment Inc. PlayStation and PS5 are registered trademarks of Sony Interactive Entertainment Inc. All trademarks belong to their respective owners. Use of this utility on modified console software is undertaken at your own discretion and risk.
