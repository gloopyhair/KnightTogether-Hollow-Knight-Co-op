# KnightTogether-Hollow-Knight-Co-op
KnightTogether is a seamless co-op multiplayer mod for Hollow Knight that lets you explore the vast, ruined kingdom of Hallownest alongside your friends. Team up to battle fierce bosses, uncover hidden secrets, and navigate treacherous platforming challenges together.

# Knight Together — Hollow Knight Two-Player Co-op Mod

[Русский](#русский) | [English](#english)

---

## Русский

**Knight Together** — экспериментальный кооперативный мод на двоих для **Hollow Knight**, использующий Steam P2P (через тестовый AppID 480 / Spacewar) для соединения между игроками. Проект и графический установщик (RU/EN) написаны на C# с помощью ИИ.

> ⚠️ **Дисклеймер:** Проект создан в образовательных и экспериментальных целях. Мод использует стандартный тестовый **AppID 480 (Spacewar)** из библиотеки Steamworks.NET исключительно для работы P2P-сети и оверлея приглашений Steam, так как в оригинальной игре нет мультиплеера.

### Особенности
* **Простая офлайн-установка:** Графический установщик автоматически ставит загрузчик **BepInEx 5.4.23.6**, **Steamworks.NET** и сам плагин `KnightTogether.dll`, проверяя контрольные суммы SHA-256 и создавая резервные копии при обновлении.
* **Подключение через друзей в Steam:** Не требует Hamachi, Radmin VPN или настройки проброса портов.
* **Двуязычный интерфейс:** Установщик поддерживает русский и английский языки (`Ctrl + L`).

### Требования
* **Hollow Knight** версии **1.5.12620** (Windows x64). На других сборках мод может работать нестабильно.
* Установленный и запущенный клиент **Steam**.
* Установленный на ПК тестовый клиент **Spacewar** (обычно устанавливается автоматически, либо запускается через `Win + R` → `steam://install/480`).

### Как установить и играть
1. Скачайте последний релиз (`KnightTogether-1.0.3-Hallownest-Animated-RU-EN.exe`) во вкладке **[Releases](https://github.com)**.
2. Закройте Hollow Knight, если игра запущена.
3. Запустите установщик от имени администратора (если игра находится в системной папке).
4. Нажмите **Обзор (Browse)** и укажите путь к `hollow_knight.exe` (установщик попытается найти его автоматически).
5. Нажмите **Установить (Install)**.
6. Убедитесь, что **Steam запущен**, запустите игру, загрузите сохранение и нажмите **`Shift + Tab`**, чтобы пригласить друга через оверлей Steam.

*Примечание: мод необходимо установить на компьютеры обоих игроков.*

### Безопасность и антивирусы
Поскольку `.exe` инсталлятор не имеет платной цифровой подписи, **Windows SmartScreen** или антивирус могут показать стандартное предупреждение о неизвестном издателе. Исходный код полностью открыт в папке `src/`. Вы также можете самостоятельно проверить релизный файл через [VirusTotal](https://virustotal.com).

### Используемые сторонние компоненты
* [BepInEx 5.4.23.6](https://github.com) (LGPL-2.1)
* [Steamworks.NET](https://github.com) (MIT)

---

## English

**Knight Together** is an experimental two-player co-op mod for **Hollow Knight** that uses Steam P2P networking (via Steamworks test AppID 480 / Spacewar) to connect players. Both the co-op plugin and the animated C# installer (RU/EN) were created with the assistance of AI.

> ⚠️ **Disclaimer:** This project was created for educational and experimental purposes. It utilizes the standard Steamworks SDK test **AppID 480 (Spacewar)** solely for P2P matchmaking and Steam friend invites, as the base game does not include native multiplayer.

### Features
* **One-Click Offline Setup:** The GUI installer automatically deploys **BepInEx 5.4.23.6**, **Steamworks.NET**, and `KnightTogether.dll` with SHA-256 integrity checks and automatic backups.
* **Steam Overlay Invites:** No need for Radmin VPN, Hamachi, or port forwarding.
* **Bilingual Installer:** Supports English and Russian (`Ctrl + L`).

### Requirements
* **Hollow Knight** build **1.5.12620** (Windows x64). Other builds may not be compatible.
* Running **Steam** client.
* **Spacewar** installed in Steam (press `Win + R` and run `steam://install/480` if needed).

### Installation & Usage
1. Download `KnightTogether-1.0.3-Hallownest-Animated-RU-EN.exe` from the **[Releases](https://github.com)** page.
2. Make sure Hollow Knight is closed.
3. Run the installer and click **Browse** to select your `hollow_knight.exe` file.
4. Click **Install**.
5. With **Steam running**, launch the game, load a save file, and press **`Shift + Tab`** to invite your friend via the Steam overlay.

*Note: Both players must have the mod installed.*

### Antivirus False Positives
Because the `.exe` installer is unsigned, Windows Defender SmartScreen may flag it as an unrecognized app. The full C# source code is available in `src/` for inspection, and you can verify the release binary on [VirusTotal](https://virustotal.com).

### Third-Party Credits
* [BepInEx 5.4.23.6](https://github.com) (LGPL-2.1)
* [Steamworks.NET](https://github.com) (MIT)
