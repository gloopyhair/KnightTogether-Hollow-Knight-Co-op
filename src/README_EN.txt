KNIGHT TOGETHER   /   1.0.4 TEST
Hollow Knight 1.5.12620, Windows x64

This build uses Hollow Knight Modding API v78, a pre-release for game version 1.5.12620. The plugin and installer have file version 1.0.4.0. The overlay helper is unchanged at 1.0.3.0 and uses the existing 1.0.3 network protocol. Use matching mod builds on both PCs.

Installation

1. Close Hollow Knight. Back up your game saves separately. The setup backup covers the game installation only.
2. Open the unsigned KnightTogether-1.0.4.0-ModdingAPI-RU-EN.exe installer and select the folder containing hollow_knight.exe. Use Ctrl + L to change languages and Ctrl + M to toggle animation.
3. Choose Install or Switch loader and review the confirmation. Setup stores the original Assembly-CSharp.dll and TeamCherry.Localization.dll in KT-backup and installs Modding API v78. All required files are included for offline installation.
4. For a recognized Knight Together 1.0.3 installation, setup moves the old BepInEx directory, winhttp.dll, doorstop_config.ini and .doorstop_version into KT-backup. Additional legacy plugins or unrecognized files stop migration. Use a separate clean copy in that case. Existing matching Modding API files are preserved.
5. Keep KT-backup and KnightTogether\installed-files.txt. Launch the game normally and check for Knight Together 1.0.4 in the mod list.

Playing together

Start Steam with its in-game overlay enabled. Both players should load ordinary saves and wait for control. The host invites a friend with Shift + Tab. The guest accepts in Steam. This experimental connection uses Spacewar (AppID 480). Mod notifications remain in Russian.

The host saves the world. Players share geo, purchases and abilities. Guest abilities may persist in the host's save, so consider a separate co-op slot. Each player has individual health and soul. A fallen player returns after 30 seconds if the other player survives. If both die, both return to the checkpoint. Special dream areas use the game's own death rules. Steel Soul and boss sequences are excluded. Both pause menus must close to resume. Each player advances dialogue separately.

Press Ctrl + F8 to end a session. The guest should return to the title menu and reload their own save.

Restoring the previous installation

Close the game. Reopen this installer, select the same folder and choose Restore. Confirm the prompt. Setup restores the previous game libraries and the legacy loader if it was moved. Removed files go into a dated KT-backup archive. Uninstall any additional mods that require this copy of Modding API before restoring. This operation does not roll back save progress.

Plugin   hollow_knight_Data\Managed\Mods\KnightTogether\KnightTogether.dll
Overlay  KnightTogether\KnightOverlay.exe
Log      %USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight\ModLog.txt

Two local game instances were tested with a simulated Steam transport. Online play and overlay interaction between two real Steam accounts remain unverified.