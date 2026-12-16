# NewAge QoL

> 📧 По любым вопросам о моде пишите нам на почту **[newage.qol@gmail.com](mailto:newage.qol@gmail.com)**

Мод для клиента игры New Age: удобные окна, горячие клавиши, бой во Flash-виде, новые локации и многое другое.

Проще всего поставить готовую сборку: архив `NewAgeQoL-<версия>.zip` на странице [Releases](https://github.com/newageqol/newagemod/releases) распаковать в папку игры с заменой файлов.

Ниже — как собрать мод самому из этого кода.

## Что понадобится

1. **Windows** и установленная игра **New Age** (Steam).
2. **.NET SDK 8** или новее — [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download). Нужен именно SDK, а не Runtime.
3. **BepInEx 5.4.23.5 для Windows x64** — архив `BepInEx_win_x64_5.4.23.5.zip` со [страницы релиза BepInEx](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5).
4. **Этот код** — зелёная кнопка **Code → Download ZIP** вверху страницы, затем распаковать. Или `git clone https://github.com/newageqol/newagemod.git`.

## Шаги

### 1. Поставить BepInEx в игру

Распакуй `BepInEx_win_x64_5.4.23.5.zip` в папку игры — туда, где лежит `NewAgeClient.exe`. Рядом должны появиться папка `BepInEx`, `winhttp.dll` и `doorstop_config.ini`.

Папка игры в Steam: правый щелчок по игре → **Управление → Просмотреть локальные файлы**. Обычно это `C:\Program Files (x86)\Steam\steamapps\common\New Age`.

### 2. Собрать мод

Открой командную строку в папке с кодом (там, где лежит папка `src`) и выполни:

```
dotnet build src/NewAgeQoL/NewAgeQoL.csproj -c Release
dotnet build src/NewAge2D/NewAge2D.csproj -c Release
```

Если игра стоит не в папке Steam по умолчанию, добавь к обеим командам путь к ней:

```
dotnet build src/NewAgeQoL/NewAgeQoL.csproj -c Release -p:GameDir="D:\Games\New Age"
dotnet build src/NewAge2D/NewAge2D.csproj -c Release -p:GameDir="D:\Games\New Age"
```

В конце каждой сборки должно быть `Ошибок: 0` (`0 Error(s)`). Предупреждения можно не смотреть.

### 3. Разложить файлы

В папке игры создай `BepInEx\plugins\NewAge2D\swf`, если её нет, и скопируй:

| Откуда (папка с кодом) | Куда (папка игры) |
| --- | --- |
| `src\NewAgeQoL\bin\Release\NewAgeQoL.dll` | `BepInEx\plugins\` |
| все `.dll` из `src\NewAge2D\bin\Release\` | `BepInEx\plugins\NewAge2D\` |
| `release\NewAge2D\swf\clips.txt` | `BepInEx\plugins\NewAge2D\swf\` |

Файлы `.json` из `bin\Release` не нужны.

### 4. Запустить игру

Запускай игру как обычно.

## Как убрать мод

Удали из папки игры `BepInEx`, `winhttp.dll`, `doorstop_config.ini` и `.doorstop_version`. Файлы самой игры мод не меняет.
