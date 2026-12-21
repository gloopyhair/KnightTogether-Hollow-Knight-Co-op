# Knight Together — Hollow Knight Two-Player Co-op Mod

[Русский](#русский) | [English](#english)

---

https://github.com/user-attachments/assets/ba9c37ce-6c27-4c8b-bf96-7ae78dd6be35


## Русский

**Knight Together** — кооперативный мод на двоих для **Hollow Knight** (сборка **1.5.12620**), работающий на базе официального **Hollow Knight Modding API v78** и использующий **Steam P2P** (через тестовый AppID 480 / Spacewar) для соединения между игроками.

Мод поставляется вместе с автономным анимированным графическим установщиком на C# (поддерживает русский и английский языки), который выполняет полную установку в один клик без необходимости вручную настраивать загрузчики и библиотеки.

> ⚠️ **Примечание:** Проект является экспериментальной любительской модификацией. Мод использует стандартный тестовый **AppID 480 (Spacewar)** из библиотеки Steamworks.NET исключительно для работы P2P-сети и оверлея приглашений Steam, так как в оригинальной игре отсутствует встроенный мультиплеер.

### Основные возможности
* **Работа на базе Modding API v78:** Мод больше не использует BepInEx — плагин устанавливается как нативный мод в стандартную директорию `hollow_knight_Data\Managed\Mods\KnightTogether\`.
* **Полностью автономная установка (Offline Setup):** Установщик уже содержит все необходимые компоненты (`Modding API v78`, `Steamworks.NET 2025.165.0`, `KnightOverlay.exe` и `KnightTogether.dll`) и проверяет целостность каждого архива по контрольным суммам SHA-256.
* **Подключение через друзей в Steam:** Приглашайте напарника прямо через оверлей Steam (`Shift + Tab`). Не требуются Radmin VPN, Hamachi или проброс портов.
* **Автоматические резервные копии и откат (Restore):** Перед заменой оригинальных библиотек игры (`Assembly-CSharp.dll` и `TeamCherry.Localization.dll`) установщик сохраняет их в папку `KT-backup`. Если вы ранее пользовались старой версией мода на BepInEx, программа предложит автоматически перенести её в резерв и перейти на Modding API. В любой момент можно нажать кнопку **«Откат» (Restore)** в окне установщика, чтобы вернуть игру в исходное состояние.
* **Двуязычный интерфейс и горячие клавиши:** Мгновенное переключение между русским и английским языками (`Ctrl + L`), управление анимацией фона (`Ctrl + M`) и быстрый выбор файла игры (`Ctrl + O`).

### Системные требования
* **Hollow Knight** сборки **1.5.12620** (Windows x64) или предустановленный **Modding API v78**. На других версиях игры оригинальные файлы останутся нетронутыми во избежание поломок.
* Установленный и запущенный клиент **Steam**.
* Установленный в библиотеке Steam тестовый клиент **Spacewar** (если он не установлен, нажмите `Win + R` и выполните команду `steam://install/480`).
* **.NET Framework 4.x** (встроен в Windows 10 и Windows 11).

### Пошаговая инструкция по установке и запуску
1. Скачайте актуальный установщик **`KnightTogether-1.0.4.0-ModdingAPI-RU-EN.exe`** во вкладке **[Releases](https://github.com/gloopyhair/KnightTogether-Hollow-Knight-Co-op/releases/tag/v1.0.4.0)**.
2. Убедитесь, что **Hollow Knight** и процесс `KnightOverlay.exe` закрыты.
3. Запустите установщик (при необходимости — от имени администратора, если игра расположена в защищённой системной папке).
4. Установщик попытается автоматически найти папку с игрой. Если путь не определился, нажмите **«Обзор…» (Browse…)** и укажите файл **`hollow_knight.exe`**.
5. Нажмите **«Установить» (Install)** и подтвердите создание резервной копии.
6. Запустите **Steam** (и убедитесь, что вы в сети).
7. Запустите **Hollow Knight**, загрузите сохранение и нажмите **`Shift + Tab`**, чтобы пригласить друга в игру через оверлей Steam.

*Важно: мод должен быть установлен на компьютерах обоих игроков.*

### Обновление, восстановление и удаление
* **Восстановление (Repair):** Если какие-то файлы мода или оверлея были случайно удалены, повторно запустите установщик и нажмите **«Восстановить» (Repair)** — программа проверит и вернёт недостающие компоненты.
* **Полный откат (Restore):** Чтобы удалить мод и вернуть оригинальные файлы игры до установки 1.0.4, откройте установщик, укажите папку с игрой и нажмите кнопку **«Откат» (Restore)**. Текущие файлы мода при этом аккуратно переедут в архивную папку `KT-backup` с отметкой даты и времени.

### Срабатывание антивирусов и Windows SmartScreen
Поскольку `.exe` установщик является любительским проектом без платной цифровой подписи, **Windows Defender SmartScreen** может показать стандартное предупреждение о неизвестном издателе при первом запуске. Вы всегда можете проверить релизный файл на **[VirusTotal](https://virustotal.com)** перед запуском.

### Лицензии и сторонние компоненты
* [Hollow Knight Modding API v78](https://github.com/hk-modding/api/releases/tag/1.5.12620-78)
* [Steamworks.NET 2025.165.0](https://github.com/rlabrecque/Steamworks.NET/releases/tag/2025.165.0) (MIT License)

---

## English

**Knight Together** is a two-player co-op mod for **Hollow Knight** (build **1.5.12620**) powered by the official **Hollow Knight Modding API v78** and **Steam P2P** networking (via Steamworks test AppID 480 / Spacewar).

The mod ships with a standalone animated C# GUI installer (supporting English and Russian) that handles the entire setup offline in one click—no manual loader configuration required.

> ⚠️ **Note:** This is an experimental fan-made modification. It utilizes the standard Steamworks SDK test **AppID 480 (Spacewar)** solely for P2P matchmaking and Steam friend invites, as the base game does not include native multiplayer.

### Key Features
* **Powered by Modding API v78:** No longer relies on BepInEx. The plugin deploys natively into `hollow_knight_Data\Managed\Mods\KnightTogether\`.
* **100% Offline Setup:** All required dependencies (`Modding API v78`, `Steamworks.NET 2025.165.0`, `KnightOverlay.exe`, and `KnightTogether.dll`) are bundled inside the installer and verified via SHA-256 checksums before extraction.
* **Steam Overlay Invites:** Invite your friend directly through the Steam overlay (`Shift + Tab`)—no Hamachi, Radmin VPN, or port forwarding needed.
* **Automatic Backups & One-Click Rollback:** Before replacing original game assemblies (`Assembly-CSharp.dll` and `TeamCherry.Localization.dll`), the installer backs them up into `KT-backup`. If you are upgrading from an older BepInEx version, the installer automatically migrates legacy files into a backup folder. You can click **Restore** at any time to revert your game files.
* **Bilingual UI & Shortcuts:** Switch between English and Russian on the fly (`Ctrl + L`), toggle background animations (`Ctrl + M`), or browse for your game executable (`Ctrl + O`).

### Requirements
* **Hollow Knight** build **1.5.12620** (Windows x64) or an existing **Modding API v78** installation. Original files are left untouched if an incompatible build is detected.
* Running **Steam** client.
* **Spacewar** installed in Steam (if missing, press `Win + R` and run `steam://install/480`).
* **.NET Framework 4.x** (pre-installed on Windows 10 / 11).

### Installation & Usage
1. Download **`KnightTogether-1.0.4.0-ModdingAPI-RU-EN.exe`** from the **[Releases](https://github.com/gloopyhair/KnightTogether-Hollow-Knight-Co-op/releases/tag/v1.0.4.0)** tab.
2. Make sure **Hollow Knight** and `KnightOverlay.exe` are completely closed.
3. Run the installer (run as Administrator if your game is located in a protected system directory).
4. The installer will attempt to auto-detect your game folder. If not found, click **Browse…** and select **`hollow_knight.exe`**.
5. Click **Install** and confirm the backup prompt.
6. Make sure **Steam** is running and you are online.
7. Launch **Hollow Knight**, load a save file, and press **`Shift + Tab`** to invite your friend via the Steam overlay.

*Note: Both players must have the mod installed.*

### Repair & Rollback
* **Repair:** If any mod or overlay files go missing, run the installer again and click **Repair** to restore them.
* **Restore (Uninstall):** To roll back your game files to their pre-1.0.4 state, open the installer, select your game folder, and click **Restore**. Current mod files will be safely archived into a dated `KT-backup` folder.

### Windows SmartScreen Notice
Because this `.exe` installer is an unsigned community release, Windows Defender SmartScreen may display an "Unrecognized app" warning on first launch. You can inspect and verify the binary on **[VirusTotal](https://virustotal.com)** at any time.

### Third-Party Credits & Licenses
* [Hollow Knight Modding API v78](https://github.com/hk-modding/api/releases/tag/1.5.12620-78)
* [Steamworks.NET 2025.165.0](https://github.com/rlabrecque/Steamworks.NET/releases/tag/2025.165.0) (MIT License)
