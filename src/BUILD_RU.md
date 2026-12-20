# Сборка Knight Together 1.0.4

Мод использует точку входа Modding.Mod и типизированные события On.* в Hollow Knight Modding API v78. В ModEntry.cs находятся обработчики и их снятие. Компонент Unity остаётся активным между уровнями. Steam-оверлей собирается отдельно. Протокол SteamRoom 1.0.3 сохранён для прежнего помощника.

## Зависимости

Для сборки нужны Windows x64, PowerShell 7, .NET SDK 8 или новее и локальная копия Hollow Knight 1.5.12620. Для сборки WinForms используется пакет Microsoft.NETFramework.ReferenceAssemblies.net472 версии 1.0.3 из локального кэша NuGet. Сборка считывает Managed из переданной папки игры. Каталог bin создаётся рядом с исходниками.

В installer находятся исходные архивы сторонних компонентов. Сборка и установщик сверяют SHA-256 до распаковки.

| Архив | Источник | SHA-256 |
|---|---|---|
| moddingapi.v78.windows.zip | [Hollow Knight Modding API v78](https://github.com/hk-modding/api/releases/tag/1.5.12620-78) | 2215288bdff23f2cd5df4df1af81da09238c67bef4318ea61bc132523d19b4f0 |
| Steamworks.NET-Standalone_2025.165.0.zip | [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET/releases/expanded_assets/2025.165.0) | 9b86dda48b257013a350c8fea87edf3ab3f6f8fd6a812563fddec73fb1189fee |

## Команды

Запустите из папки с исходным кодом, указав свой путь к игре.

    .\Build-All.ps1 -GameDir 'D:\Games\Hollow Knight'

Для двух тестов установщика нужна папка с исходными библиотеками игры 1.5.12620. Скрипты создают тестовые папки в bin и не устанавливают мод в указанный каталог игры. Проверка миграции с прежнего коопа выполняется, если в игре присутствует поддерживаемая установка Knight Together 1.0.3. Закройте игру перед проверкой установщика.

    .\tests\Test-Migration.ps1 -GameDir 'D:\Games\Hollow Knight'
    .\tests\Test-Installer.ps1 -GameDir 'D:\Games\Hollow Knight'

В архив выпуска включайте только готовый установщик либо исходное дерево без bin. Папка bin может содержать локальные файлы игры, используемые при тестировании. Скрипты из tests, имитатор Steam и снимки интерфейса в EXE не встраиваются.
