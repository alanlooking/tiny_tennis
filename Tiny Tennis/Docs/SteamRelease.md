# Steam-интеграция Tiny Tennis

## Что уже сделано

- Официальный Steamworks SDK v1.65 перенесён из `Assets/sdk` в папку `sdk/` в корне проекта.
  Unity больше не импортирует C++-заголовки, примеры и инструменты SDK.
- В `Assets/Plugins/x86_64/steam_api64.dll` лежит runtime-библиотека Steam,
  которая автоматически попадает в Windows x64 билд.
- Добавлен `SteamManager`: инициализация Steamworks, `SteamAPI_RunCallbacks`,
  корректное завершение и безопасный фолбэк, если Steam не запущен.
- Локальные достижения игры связаны со Steam достижениями: при выдаче
  достижения оно отправляется в Steam, а уже открытые локальные достижения
  синхронизируются при запуске.
- Достижения, открытые ранее в Steam, переносятся в локальное состояние
  без повторных всплывающих уведомлений.
- Добавлены инструменты Unity Editor для настройки плагина и сборки
  Windows x64: меню `Tools → Tiny Tennis → Steam`.

## 1. App ID и Steamworks

1. Создайте приложение в Steamworks Partner и получите **App ID**.
2. Для теста из Unity Editor создайте файл `steam_appid.txt` в корне проекта
   (рядом с `Assets`) и запишите в него только цифры App ID. Пример лежит в
   `steam_appid.txt.example`.
3. Для теста отдельной сборки положите `steam_appid.txt` рядом с
   `Tiny Tennis.exe`. Steam-клиент должен быть запущен и выполнен вход.
4. В релизный депот `steam_appid.txt` не включайте: при запуске через
   Steam-клиент App ID передаётся автоматически.

Если указать App ID в константе `SteamManager.AppId`, то в standalone-сборке
будет работать `SteamAPI_RestartAppIfNecessary`: запуск мимо Steam
перезапустит игру через Steam-клиент. Это необязательно, если игру всегда
запускают через Steam.

## 2. Достижения Steamworks

В Steamworks создайте 11 достижений. **API Name должны точно совпадать**
с идентификаторами ниже — по ним игра вызывает `SetAchievement`.

| API Name | Русское название | English name |
|---|---|---|
| `start_story` | Начать режим истории | Start Story Mode |
| `hits_100` | Сделать 100 ударов по мячу | Hit the ball 100 times |
| `hits_1000` | Сделать 1000 ударов по мячу | Hit the ball 1,000 times |
| `hits_10000` | Сделать 10000 ударов по мячу | Hit the ball 10,000 times |
| `defeat_alan_final` | Победить Алана в последнем матче | Defeat Alan in the final match |
| `story_good_ending` | Пройти режим истории с хорошей концовкой | Complete Story Mode with the good ending |
| `story_bad_ending` | Пройти режим истории с плохой концовкой | Complete Story Mode with the bad ending |
| `tournament_easy` | Пройти турнир на легкой сложности | Win the tournament on Easy difficulty |
| `tournament_medium` | Пройти турнир на средней сложности | Win the tournament on Medium difficulty |
| `tournament_hard` | Пройти турнир на тяжелой сложности | Win the tournament on Hard difficulty |
| `tournament_extra_hard` | Пройти турнир на очень тяжелой сложности | Win the tournament on Very Hard difficulty |

Дополнительно заполните описания, языки и иконки достижений на стороне
Steamworks. Иконки и описания хранятся в Steamworks, в игре их нет.

## 3. Сборка Windows x64

В Unity откройте меню:

- `Tools → Tiny Tennis → Steam → Build Windows x64 Release` — обычная сборка.
  Она сама удаляет `steam_appid.txt` из папки сборки, если файл там остался.
- `Tools → Tiny Tennis → Steam → Build Windows x64 for Local Steam Test` —
  сборка с копированием `steam_appid.txt` из корня проекта для локальной
  проверки вне Steam.
- `Tools → Tiny Tennis → Steam → Configure Steam Plugin` — принудительно
  перенастраивает импорт `steam_api64.dll` под Windows x64 и Editor.

Результат сборки: `Builds/Windows64/Tiny Tennis.exe`.
Плагин лежит в `Tiny Tennis_Data/Plugins/x86_64/steam_api64.dll` — Unity
копирует его автоматически. Удалять этот файл из сборки нельзя.
Техническая папка `*_BurstDebugInformation_DoNotShip` автоматически удаляется
из сборки.

Сборка из командной строки:

```powershell
& "D:\Progs\Unity Elizabeth\Editor\6000.0.82f1\Editor\Unity.exe" `
  -batchmode -nographics `
  -projectPath "D:\Progs\Unity Elizabeth\Projects\tiny_tennis\Tiny Tennis" `
  -executeMethod SteamBuildTools.BuildWindows64Release `
  -logFile "Logs\steam-release-build.log"
```

В сборку попадает только `steam_api64.dll`. Папку `sdk/` и C++-заголовки
в депот загружать не нужно.

## 4. Проверка

1. Запустите Steam-клиент и войдите в аккаунт.
2. Для локального теста положите `steam_appid.txt` рядом с exe.
3. Запустите игру. В логе игрока должно появиться сообщение
   `[Steam] Steamworks инициализирован.`; при запуске без Steam —
   предупреждение, но игра продолжит работать.
4. Проверьте оверлей Steam (обычно `Shift+Tab`) и выдачу достижений.
5. Проверьте, что достижения отображаются в Steamworks.

## 5. Загрузка через SteamPipe

Используйте `sdk/tools/ContentBuilder/builder/steamcmd.exe` и примеры
из `sdk/tools/ContentBuilder/scripts/`. Минимальный шаблон `app_build.vdf`:

```text
"appbuild"
{
    "appid" "YOUR_APP_ID"
    "desc" "Tiny Tennis release"
    "buildoutput" "D:\Progs\Unity Elizabeth\Projects\tiny_tennis\Tiny Tennis\sdk\tools\ContentBuilder\output"
    "contentroot" "D:\Progs\Unity Elizabeth\Projects\tiny_tennis\Tiny Tennis\Builds\Windows64"
    "setlive" ""
    "preview" "0"
    "local" ""
    "depots"
    {
        "YOUR_DEPOT_ID" "depot_build_YOUR_DEPOT_ID.vdf"
    }
}
```

Шаблон `depot_build.vdf`:

```text
"depotbuild"
{
    "DepotID" "YOUR_DEPOT_ID"
    "contentroot" "D:\Progs\Unity Elizabeth\Projects\tiny_tennis\Tiny Tennis\Builds\Windows64"
    "FileMapping"
    {
        "LocalPath" "*"
        "DepotPath" "."
        "recursive" "1"
    }
}
```

Загрузка:

```powershell
& "sdk\tools\ContentBuilder\builder\steamcmd.exe" `
  +login ВАШ_ЛОГИН_STEAMWORKS `
  +run_app_build "путь\к\app_build.vdf" +quit
```

После загрузки укажите в Steamworks исполняемый файл запуска
`Tiny Tennis.exe` и протестируйте установку из Steam.

## Ограничения текущей интеграции

- Поддерживается только Windows x64 (установленный build support Unity).
- Steam Cloud, лидерборды, rich presence и Steam Input не настроены.
- Вне Steam игра работает полноценно, достижения хранятся локально и будут
  отправлены в Steam при следующем успешном запуске с Steam.
