using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace NewAgeQoL
{
    [BepInPlugin(Guid, "New Age QoL", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "newage.qol";
        public const string Version = "0.81.1";

        private void Awake()
        {
            Journal.Log = Logger;
            Journal.Counted = Health.Count;
            DiskJournal.Attach(Logger);
            Mod.Instance = this;
            ModSwitch.Bind(Config);
            if (!ModSwitch.On)
            {
                _off = true;
                try { new Harmony(Guid).CreateClassProcessor(typeof(ModSwitchButtonPatch)).Patch(); }
                catch (System.Exception e) { Journal.Log.LogError("Harmony: ModSwitchButtonPatch — " + e.Message); }
                Journal.Log.LogInfo("Mod is disabled: the client runs as usual, it can be enabled with the \"Enable mod\" button in the game settings.");
                return;
            }
            Health.Listen();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
            Chars.Home(Config);
            CharSwitch.Wire();
            Lang.Bind(Config);
            AssetSync.Boot();

            Chars.Own("Inventory", "ContractsTabNumber", 40,
                "Номер вкладки «Контракты». Должен быть свободным: сервер шлёт номера 1…23.", e => Options.ContractsTabId = e);
            Chars.Own("Inventory", "ContractsTabIcon", 16,
                "Запасная картинка вкладки «Контракты» — номер чужой вкладки, у которой её одолжить, пока мод не увидел ни одного контракта.", e => Options.ContractsIcon = e);
            Options.ContractsIconImage = Config.Bind("Inventory", "ContractsTabIconImage", "",
                "Картинка предмета-контракта для вкладки. Заполняется сама при первом увиденном контракте.");
            Options.ContractCache = Config.Bind("Inventory", "ContractNumberCache", "",
                "Узнанные номера контрактов в виде «id:номер» через запятую. Заполняется сама и нужна, чтобы вкладка «Контракты» сразу открывалась по порядку, не дожидаясь названий с сервера.");

            Focus.Cfg = Config.Bind("Combat", "FocusCombo", true,
                "ВКЛ: в начале боя связка «Сосредоточенность + приём» включена. Shift+клик по «Сосредоточенности» включает и снимает её, и выбор запоминается на следующие бои для всех персонажей.");

            Chars.Own("Flasks", "RefillAfterFight", false,
                "Старая общая настройка «Пить после боя» для жизни, маны и энергии сразу. Больше не используется: при обновлении мод перенёс её в RefillLifeAfterFight, RefillManaAfterFight и RefillEnergyAfterFight.", e => Options.FlaskAfterFight = e);
            Chars.Own("Flasks", "RefillLifeAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам пьёт выбранную банку жизни до полного. Если банка не выбрана или кончилась — пишет об этом на экране.", e => Options.VitalAfterFight[0] = e);
            Chars.Own("Flasks", "RefillManaAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам пьёт выбранную банку маны до полного. Если банка не выбрана или кончилась — пишет об этом на экране.", e => Options.VitalAfterFight[1] = e);
            Chars.Own("Flasks", "RefillEnergyAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам пьёт выбранную банку энергии до полного. Если банка не выбрана или кончилась — пишет об этом на экране.", e => Options.VitalAfterFight[2] = e);
            Chars.Once("Flasks", "RefillSplit",
                "Служебная отметка: общая настройка «Пить после боя» уже разнесена на жизнь, ману и энергию по отдельности.", () =>
                {
                    if (Options.FlaskAfterFight == null || !Options.FlaskAfterFight.Value) return;
                    foreach (var one in Options.VitalAfterFight) if (one != null) one.Value = true;
                    Options.FlaskAfterFight.Value = false;
                });
            Chars.Own("Flasks", "RefillChargesAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам восполняет заряды выбранными грибами до полного. Если грибы не выбраны или кончились — пишет об этом на экране.", e => Options.ChargesAfterFight = e);
            Options.PortalForwards = Config.Bind("Portals", "RuneOptions", "",
                "Узнанные пункты портала для рун в виде «id руны:номер пункта» через запятую. Заполняется сама, когда мод однозначно видит, какой пункт портала относится к руне.");
            Chars.Fresh("Flasks", "HpThingId", 0,
                "thingId внебоевой банки ЖИЗНИ, выбирается в настройках мода. 0 — кнопки нет.", e => Options.FlaskHpId = e);
            Chars.Fresh("Flasks", "ManaThingId", 0,
                "thingId внебоевой банки МАНЫ, выбирается в настройках мода. 0 — кнопки нет.", e => Options.FlaskManaId = e);
            Chars.Fresh("Flasks", "EnergyThingId", 0,
                "thingId внебоевой банки ЭНЕРГИИ, выбирается в настройках мода. 0 — кнопки нет.", e => Options.FlaskEnergyId = e);
            Chars.Fresh("Flasks", "MushroomThingId", 0,
                "thingId грибов (пополнение зарядов), выбирается в настройках мода. 0 — кнопки нет.", e => Options.FlaskMushroomId = e);
            Chars.Fresh("Flasks", "HpThingName", "",
                "Старая настройка: названия больше не сравниваются. Если здесь что-то записано, а HpThingId = 0, мод один раз возьмёт из сумки банку жизни по списку известных id, запишет её id и очистит это поле.", e => Options.FlaskHpName = e);
            Chars.Fresh("Flasks", "ManaThingName", "",
                "Старая настройка, как HpThingName: переводится в ManaThingId по списку id банок маны.", e => Options.FlaskManaName = e);
            Chars.Fresh("Flasks", "EnergyThingName", "",
                "Старая настройка, как HpThingName: переводится в EnergyThingId по списку id банок энергии.", e => Options.FlaskEnergyName = e);
            Chars.Fresh("Flasks", "MushroomThingName", "",
                "Старая настройка, как HpThingName: переводится в MushroomThingId по списку id грибов.", e => Options.FlaskMushroomName = e);


            Chars.Own("Combat", "CounterOnPlayers", true,
                "Один раз за бой, в первой же фазе, ставить контрприём на себя, если среди врагов есть живой ИГРОК (хаотические бои, арена, нападение в мире): мобов это не касается, приёмами бьют только игроки. Дальше мод контрприём не обновляет — следующие ставишь сам. Заряды проверяются ОДИН раз, в начале боя: не хватало их на старте — в этом бою мод больше не лезет, даже если заряды потом пополнить.", e => Options.CounterAuto = e);
            Chars.Own("Combat", "CounterDodgeId", 4,
                "id приёма «Контрприем» среди приёмов. Менять не нужно: 4 — его номер в игре.", e => Options.CounterId = e);
            Options.BlockButton = Config.Bind("Combat", "BlockButton", true,
                "Кнопка блока на панели боя рядом с ударом: блок на голову и, если хватает очков действия, на одну случайную точку.");
            Options.HaulWindow = Config.Bind("Haul", "Window", "",
                "Положение и высота окна «Добыча» в виде «x;y;высота;ширина». Заполняется само.");
            Options.SharePrefs = Config.Bind("Report", "SharePrefs", true,
                "Раз за запуск игры отправлять разработчику настройки мода: только то, что игрок выбирает сам (строки окна «Настройки мода» и переключатели в окнах мода) с их названиями, номер персонажа и версию мода. Служебные значения не отправляются. Пароли, ники, тексты и переписка не отправляются. Выключено — мод ничего не отправляет.");

            Chars.Own("Travel", "Spots",
                "Скорпионы@1002:19, Баньши@1002:52, Сокрушители@1002:38, Тигры@1002:21, Зомби@1002:51, Ифриты@1002:34, "
                + "Рыцари смерти@1003:47, Наги@1003:63, Сатиры@1003:31, "
                + "Дриады@1005:19, Миносы@1005:57, Личи@1005:41",
                "Пункты списка: «название@участок:вершина» через запятую, в том порядке, в каком они нужны. Номер вершины — тот же, что мод подписывает на карте, а участок нужен потому, что номера у участков свои. Дорогу на другой участок мод прокладывает сам по разделу Gates. Участок можно и не писать («Руины:60») — тогда мод ищет вершину на той карте, где стоишь.", e => Options.TravelSpots = e);
            Chars.Own("Travel", "Gates",
                "1002>1003:64, 1002>1006:69, 1002>1014:75, 1002>1011:79, 1003>1002:15, 1003>1015:69, 1004>1014:69, 1005>1011:0, 1006>1002:0, 1006>1014:21, 1007>1008:14, 1007>1009:34, 1007>1024:29, 1008>1007:0, 1009>1010:22, 1009>1007:0, 1011>1002:0, 1011>1014:9, 1011>1012:28, 1011>1005:35, 1011>1021:18, 1012>1011:0, 1014>1002:0, 1014>1004:14, 1014>1011:17, 1014>1006:24, 1015>1003:0, 1015>1023:24, 1016>1017:23, 1017>1016:0, 1018>1019:17, 1018>1020:35, 1019>1018:0, 1019>1020:18, 1020>1018:0, 1020>1019:17, 1021>1011:0, 1021>1022:22, 1024>1007:0, 1025>1026:75, 1025>1027:71, 1026>1025:0, 1027>1025:0, 1000>2:0, 1002>2:0, 1004>63:0, 1006>85:16, 1007>85:0, 1012>172:23, 1013>172:0, 1015>367:17, 1016>63:0, 1018>367:0, 1021>439:15, 1025>440:0, 172>1012:0, 2>1000:0, 2>1002:0, 367>1015:0, 367>1018:0, 439>1021:0, 440>1025:0, 440>439:0, 63>1004:0, 63>1016:0, 85>1006:0, 85>1007:0",
                "Переходы между участками и проходы через локации: «откуда>куда:вершина». Участки — id от 1000, локации — меньше 1000. С участка идут через точку-вершину, из локации — её выходом или дверью, там вершина 0. По ним мод сам прокладывает дорогу к нужному участку, хоть через несколько переходов и локаций, и подтверждает каждый за игрока.", e => Options.TravelGates = e);

            Upgrade(Options.TravelSpots,
                "Скорпионы:19, Баньши:52, Сокрушители:38, Тигры:21, Зомби:51, Ифриты:34",
                "Скорпионы@1002:19, Баньши@1002:52, Сокрушители@1002:38, Тигры@1002:21, Зомби@1002:51, Ифриты@1002:34, "
                + "Рыцари смерти@1003:47, Наги@1003:63, Сатиры@1003:31");
            Upgrade(Options.TravelGates, "1002>1003:64, 1003>1002:15", "1002>1003:64, 1003>1002:15, 1002>1011:79, 1011>1002:0, 1011>1005:35, 1005>1011:0", "1002>1003:64, 1002>1006:69, 1002>1014:75, 1002>1011:79, 1003>1002:15, 1003>1015:69, 1004>1014:69, 1006>1002:0, 1006>1014:21, 1008>1007:0, 1009>1007:0, 1009>1010:22, 1011>1002:0, 1011>1014:9, 1011>1012:28, 1011>1005:35, 1011>1021:18, 1014>1002:0, 1014>1004:14, 1014>1011:17, 1014>1006:24, 1015>1003:0, 1015>1023:24, 1018>1019:17, 1018>1020:35, 1019>1018:0, 1019>1020:18, 1005>1011:0");
            Chars.Own("Travel", "TownLocation", 2,
                "id города, из которого начинается поход. 2 — Иллениум.", e => Options.TravelTown = e);
            Chars.Own("Travel", "OuterWorldLocation", 1002,
                "id участка карты, куда выводит выход из этого города. 1002 — внешний мир вокруг Иллениума.", e => Options.TravelOuter = e);





            Options.HotkeysAll = Config.Bind("Hotkeys", "Shared", "",
                "Горячие клавиши мода, общие для всех персонажей аккаунта: «действие=клавиши» через |. Окна, мир, бой, банки и приёмы: приёмы у всех персонажей одни и те же. Умения и заклинания у каждого персонажа свои и лежат в его файле. Заполняется из окна горячих клавиш.");
            Options.HotkeyOld = Config.Bind("Hotkeys", "SharedSkillKeys", "",
                "Клавиши заклинаний, которые раньше были общими на аккаунт: «действие=клавиши» через |. Теперь заклинания у каждого персонажа свои, и мод один раз раздаёт отсюда каждому персонажу те, которые тот знает. Заполняется сам.");
            Options.HotkeysDone = Config.Bind("Hotkeys", "SharedReady", false,
                "Служебная отметка: общий список клавиш аккаунта уже заведён. Пока её нет, мод один раз возьмёт общие клавиши у персонажа, которым зайдёшь первым. После этого пустой общий список — твоя настройка, старые клавиши из файлов персонажей мод больше не подтягивает.");
            Options.HotkeySeeded = Config.Bind("Hotkeys", "Seeded", "",
                "Действия, которым мод уже один раз выставил клавишу по умолчанию, через |. Нужно, чтобы новые клавиши доехали до старых настроек, но не возвращались, если ты их снял.");
            Chars.Fresh("Hotkeys", "Seeded", "",
                "Старые отметки клавиш по умолчанию этого персонажа. Мод один раз переносит их в общий файл аккаунта и дальше не использует.", e => Options.HotkeySeededOwn = e);
            Chars.Fresh("Hotkeys", "Bindings", "",
                "Клавиши умений и заклинаний этого персонажа: «действие=клавиши» через |. Они только его: на другом персонаже та же клавиша свободна. Приёмы и остальные клавиши общие для аккаунта и лежат в newage.qol.cfg.", e => Options.Hotkeys = e);
            Chars.Fresh("Hotkeys", "SkillKeysTaken", false,
                "Служебная отметка: этот персонаж уже забрал себе старые общие клавиши заклинаний из newage.qol.cfg. Дальше его клавиши заклинаний только его.", e => Options.HotkeyOldTaken = e);
            Chars.Fresh("Hotkeys", "KnownSkills", "",
                "Список умений, приёмов и заклинаний персонажа, чтобы их можно было назначить вне боя. Заполняется сам.", e => Options.HotkeySkills = e);
            Chars.Own("Mod", "SeenVersion", "",
                "Версия мода, список изменений которой уже показали. Заполняется сама.", e => Options.SeenVersion = e);
            Chars.Fresh("Town", "StashedArtifacts", "",
                "Что нужно вернуть после сдачи, в виде «вещь;слот» через запятую. Слот 0 значит, что вещь была в сумке. Заполняется и очищается кнопкой хранилища.", e => Options.Stash = e);


            Chars.Own("Inventory", "RecipeIconTabs", "5,15,17,22",
                "Номера вкладок, где рецепт показывается иконкой создаваемой вещи.", e => Options.RecipeIconTabs = e);


            Chars.Fresh("Artifacts", "Manikin", "",
                "Запасные наборы: во что переодеться, когда вещи сданы в хранилище. Наборы разделены «|», внутри набора пары «слот:номер вещи» через запятую. Заполняется само из окна «Запасной набор».", e => Options.Manikin = e);
            Chars.Fresh("Artifacts", "SpareSetActive", 0,
                "Какой запасной набор выбран, номер с нуля. Ставится сам из окна набора и при выборе набора кнопкой хранилища.", e => Options.ManikinKit = e);
            Chars.Fresh("Artifacts", "ManikinWorn", false,
                "Сейчас надет запасной набор, а прежние вещи ждут возврата. Ставится и снимается сам кнопками сдачи и возврата.", e => Options.ManikinOn = e);
            Chars.Fresh("Artifacts", "SpareSetTaken", "",
                "Что запасной набор взял из хранилища, пары «номер вещи:количество». При возврате эти вещи уезжают обратно в хранилище, остальные остаются в сумке. Заполняется само.", e => Options.ManikinTaken = e);
            Chars.Fresh("Artifacts", "SpareSetBag", "",
                "Сколько вещей из основного набора лежало в сумке до запасного набора, пары «номер вещи:количество». При возврате они не считаются частью основного набора, поэтому весь набор забирается из хранилища. Заполняется само.", e => Options.ManikinSpare = e);
            Chars.Fresh("Artifacts", "StorageCache", "",
                "Что мод в последний раз видел в хранилище, пары «номер вещи:количество». Нужно, чтобы окно запасного набора показывало вещи из хранилища, когда ты не в нём. Заполняется само.", e => Options.StorageCache = e);
            Options.OnlineClanCache = Config.Bind("Online", "ClanIconCache", "",
                "Узнанные коды значков кланов для окна «Кто в игре» в виде «значок:код» через запятую. Заполняется само, чтобы значки появлялись сразу.");
            Options.OnlineClanNames = Config.Bind("Online", "ClanNameCache", "",
                "Узнанные названия кланов в виде «значок=название» через запятую. Заполняется само, чтобы в режиме «по кланам» заголовки групп были с названиями, а не с именами значков.");
            Chars.Own("Online", "GroupByClan", true,
                "В окне «Кто в игре» группировать игроков по кланам: сначала заголовок клана, под ним его игроки. ВЫКЛ — общим списком по уровню. По умолчанию ВКЛ. Переключается кнопкой в самом окне.", e => Options.OnlineByClan = e);
            Chars.Once("Online", "GroupByClanOn",
                "Служебная отметка: группировка по кланам после обновления мода уже включена. Пока её нет, мод один раз включит её, даже если в старых настройках она была выключена. После этого выключенная группировка — твоя настройка, мод её не трогает.", () => Options.OnlineByClan.Value = true);
            ChatColors.Bind();
            Chars.Own("Combat", "WalkHexHighlight", true,
                "В фазе ходьбы подсвечивать клетку под мышью, чтобы было видно, куда именно попадёт клик.", e => Options.WalkHex = e);
            Chars.Own("Combat", "WalkKeys", true,
                "В фазе ходьбы выбирать клетку стрелками на клавиатуре, а Enter'ом идти на выбранную. Выбранная клетка обведена жёлтым; сдвинул мышь — обвод снова идёт за ней. Клавиши меняются в окне горячих клавиш.", e => Options.WalkKeys = e);
            Chars.Own("Combat", "WalkGlowFix", true,
                "Убирать залипшую подсветку клеток: в фазе боя снимаются остатки зоны ходьбы, в фазе ходьбы подсвечены только клетки, куда можно дойти с текущими очками хода. Круг вокруг монолитов, мемориалов и призванных существ мод переставляет следом за хозяином, если того перенесло по полю (например, «Изгибом реальности»), и снимает круг, когда хозяина не стало. Любая другая заливка клеток снимается как забытая: остаются только своё выделение, круги живых хозяев, прицел мода и метка открытого окна выбора действия. Заодно мод возвращает свой цвет клеткам, на которых краска осталась от выделения, которое игра забыла снять.", e => Options.WalkGlow = e);
            Chars.Own("Combat", "EffectsWindow", "",
                "Положение окна «Эффекты» в виде «x;y». Заполняется само при перетаскивании.", e => Options.EffectsWindow = e);
            Chars.Fresh("Combat", "SpellOrder", "",
                "Порядок заклинаний на панели в бою, номера через запятую. Заполняется само, когда переставляешь заклинания мышью после галочки слева от панели. Заклинания, которых тут нет, идут в конце в обычном порядке. Пусто — обычный порядок.", e => Options.SpellOrder = e);
            Chars.Own("Combat", "SpellsFolded", false,
                "Панель заклинаний в бою свёрнута. Меняется кнопкой со стрелкой слева от панели, состояние сохраняется между боями и входами в игру.", e => Options.SpellsFolded = e);
            Chars.Own("Help", "Folded", false,
                "Столбец «Помощь» справа свёрнут. Меняется кнопкой со стрелкой над столбцом, состояние сохраняется между боями и входами в игру.", e => Options.HelpFolded = e);
            Chars.Own("Sounds", "FlashVolume", 0.4f,
                "Громкость звуков боя из старого клиента (начало боя, конец раунда, рог приглашения), от 0 (тишина) до 1. Звук личных сообщений настраивается отдельно. Не зависит от громкости в настройках игры: та остаётся для звуков самой игры. Заменённые звуки игры молчат, пока этот звук мода включён.", e => Options.SoundVolume = e);
            Chars.Own("Sounds", "PrivateVolume", 0.4f,
                "Громкость звука личных сообщений и сообщений команды, от 0 (тишина) до 1. Не зависит от громкости звуков боя: можно выключить звуки боя и слышать приват. Свой звук привата игры молчит всегда, поэтому 0 — полная тишина.", e => Options.PmVolume = e);
            Chars.Own("Sounds", "TaskbarBlink", true,
                "Мигать значком игры на панели задач, когда игра свёрнута или не в фокусе, а начался твой бой, пришло личное сообщение, к тебе обратились в общем, клановом, альянсовом или командном чате, пришло объявление администрации или приглашение на ивент (кроме турниров). Вход друзей, созданные хаотические бои, контракты и журнал боя не в счёт. Мигание кончается, когда переключишься на игру.", e => Options.TaskbarBlink = e);
            Chars.Own("Sounds", "DesktopToasts", true,
                "Показывать уведомление Windows внизу справа, когда игра свёрнута или не в фокусе: текст личного сообщения, кто и где к тебе обратился, начало твоего боя, объявление или приглашение на ивент по твоему уровню. Длинный текст Windows обрезает на 255 знаках.", e => Options.DesktopToasts = e);
            Chars.Own("Sounds", "CombatMusicVolume", 0.5f,
                "Громкость музыки боя, от 0 (выключена) до 1. Музыка играет только в своём бою против живых игроков: каждый бой свой трек, когда трек кончается, плавно начинается следующий. Фоновая музыка игры при включённом моде всегда молчит.", e => Options.MusicVolume = e);
            Options.NewPlaces = Config.Bind("Interface", "NewLocations", false,
                "Новые локации мода (ночной Иллениум, банк, рынок и другие) и экран загрузки мода. Выключено — игра показывает свои локации и свои картинки загрузки локаций и боёв. Меняется со следующего захода в локацию.");
            Options.NewArenas = Config.Bind("Interface", "NewArenas", false,
                "Объёмные 3D-арены мода вместо плоских картинок поля в боях на арене. Выключено — бой идёт на обычной картинке арены, как раньше. Выключайте, если 3D-арена тормозит. Меняется со следующего боя.");
            Options.RosterFolded = Config.Bind("Interface", "CharactersFolded", false,
                "Список персонажей аккаунта справа свёрнут вправо. Меняется кнопкой «Персонажи» сбоку от списка, запоминается между заходами.");
            Options.FightsFolded = Config.Bind("Interface", "FightsFolded", false,
                "Список заявок и боёв Иллениума справа свёрнут вправо. Меняется кнопкой «Бои» сбоку от списка, запоминается между заходами.");
            Options.SmallScreen = Config.Bind("Interface", "SmallScreenScale", 1.2f,
                "Во сколько раз крупнее делать интерфейс мода (чат, приёмы, подсказки, кнопки) на экранах ниже 1080 точек по высоте: 1 — как в игре, 1.2 — на пятую часть крупнее, до 1.5. Крупнее пиксель в пиксель не растёт, на 1080p и больше ничего не меняется.");
            Options.PotionScale = Config.Bind("Interface", "PotionPanelScale", 1f,
                "Размер панели банок справа от чата в бою: 1 — как раньше, по месту рядом с чатом; больше — ячейки крупнее, панель при нехватке места растёт вверх над чатом; меньше — мельче. От 0.7 до 1.6.");
            Options.PotionScale.Value = UnityEngine.Mathf.Clamp(Options.PotionScale.Value, 0.7f, 1.6f);
            Options.ChatTextScale = Config.Bind("Interface", "ChatTextScale", 1f,
                "Размер текста сообщений чата и журнала боя: 1 — как раньше, больше — крупнее. От 0.8 до 2.");
            Options.ChatTextScale.Value = UnityEngine.Mathf.Clamp(Options.ChatTextScale.Value, ChatDock.LeastScale, ChatDock.MostScale);
            Options.ChatTextScale.SettingChanged += (_, __) => ChatDock.Rescale();
            Options.SoundVolume.Value = UnityEngine.Mathf.Clamp01(Options.SoundVolume.Value);
            Options.PmVolume.Value = UnityEngine.Mathf.Clamp01(Options.PmVolume.Value);
            Options.MusicVolume.Value = UnityEngine.Mathf.Clamp01(Options.MusicVolume.Value);
            Chars.Own("Combat", "CameraPanExtra", 0.5f,
                "Небольшой запас в единицах поля сверх того, что нужно, чтобы показать клетки под панелью чата: мод сам считает высоту панели в единицах поля и раздвигает границу камеры ровно на неё, а это число добавляется сверху (0 — ровно, до 20).", e => Options.CamPanExtra = e);
            Options.CamPanExtra.Value = UnityEngine.Mathf.Clamp(Options.CamPanExtra.Value, 0f, 20f);
            if (UnityEngine.Mathf.Abs(Options.CamPanExtra.Value - 4f) < 0.01f) Options.CamPanExtra.Value = 0.5f;
            if (UnityEngine.Mathf.Abs(Options.CamPanExtra.Value - 8f) < 0.01f) Options.CamPanExtra.Value = 0.5f;
            if (UnityEngine.Mathf.Abs(Options.CamPanExtra.Value - 5f) < 0.01f) Options.CamPanExtra.Value = 0.5f;
            Chars.Own("Combat", "CameraRoomExtra", 0f,
                "Насколько раздвинуть границы камеры боя во все стороны, когда включена панель чата, в единицах поля (0 — как в игре, до 20).", e => Options.CamRoomExtra = e);
            if (UnityEngine.Mathf.Abs(Options.CamRoomExtra.Value - 3f) < 0.01f) Options.CamRoomExtra.Value = 0f;
            if (UnityEngine.Mathf.Abs(Options.CamRoomExtra.Value - 2f) < 0.01f) Options.CamRoomExtra.Value = 0f;
            Options.CamRoomExtra.Value = UnityEngine.Mathf.Clamp(Options.CamRoomExtra.Value, 0f, 20f);
            Chars.Own("Quests", "DailyTaskPopups", false,
                "Показывать всплывающие карточки хода ежедневных заданий над чатом: «Торжество IV, 1/10» и подобные. ВЫКЛ — не показывать, весь список всё равно открывается кнопкой заданий дня. Окно уже выполненного задания с наградой этой галкой не трогается, оно открывается как обычно.", e => Options.DailyToast = e);
            Chars.Own("Quests", "Window", "",
                "Положение и размер окна «Задания» в виде «x;y;высота;ширина». Заполняется само, когда окно двигаешь или тянешь за нижний или правый край. Пусто — по центру, размер по умолчанию.", e => Options.QuestWindow = e);
            Chars.Own("Quests", "Tracked", "",
                "Задания, за которыми следишь, — номера через «;». Заполняется само кнопкой «Следить» в окне «Задания», крестик в списке справа от чата убирает задание. Пусто — список не показывается.", e => Options.QuestTracked = e);
            Chars.Own("Online", "Window", "",
                "Положение и размер окна «Кто в игре» в виде «x;y;высота;ширина». Заполняется само, когда окно двигаешь или тянешь за нижний или правый край. Пусто — по центру, размер по умолчанию.", e => Options.OnlineWindow = e);
            Options.LastCharacter = Config.Bind("Launch", "LastCharacter", 0,
                "id персонажа, которым ты в последний раз входил в игру через этот клиент. Заполняется само. На экране выбора персонажа мод сразу показывает его, а не того, кто заходил последним по данным сервера (например, запасного для окна «Кто в игре»). 0 — как в игре.");
            Chars.Own("Branches", "ShowBranches", true,
                "В подсказке бойца показывать его ветку классовых умений и ветку элитных. Мод ищет их в архиве битв на сайте игры по открытым логам боёв: одно классовое умение в логе однозначно называет ветку. Найденное запоминается, чтобы не спрашивать сайт заново.", e => Options.BranchesOn = e);
            Chars.Own("Branches", "UseServer", true,
                "Спрашивать ветки у сервера мода: он один ищет их в архиве битв для всех игроков и сразу отдаёт уже найденные. Если сервер не ответил, мод 10 минут ищет на сайте игры сам, как раньше. Выключено — мод всегда ищет на сайте сам.", e => Options.BranchServer = e);
            Chars.Own("Branches", "SearchDays", 7,
                "На сколько дней назад заглядывать в архив битв, от 1 до 14. Архив ищет окнами по два дня, так что 7 дней — это до четырёх запросов поиска на бойца, и то лишь пока ветка не найдена.", e => Options.BranchDays = e);
            Options.BranchDays.Value = UnityEngine.Mathf.Clamp(Options.BranchDays.Value, 1, 14);
            Chars.Own("Branches", "SearchesPerFight", 60,
                "Предохранитель: сколько поисков в архиве разрешено на один бой. Не для экономии, а чтобы мод не зациклился — мод ищет по ВСЕМ бойцам боя, пока не обойдёт всех.", e => Options.BranchSearches = e);
            Options.BranchSearches.Value = UnityEngine.Mathf.Clamp(Options.BranchSearches.Value, 1, 200);
            Chars.Own("Branches", "LogsPerFight", 30,
                "Предохранитель: сколько страниц с логами боёв разрешено скачать на один бой. Мод берёт те бои, где неизвестных бойцов больше всего, начиная со свежих.", e => Options.BranchPages = e);
            Options.BranchPages.Value = UnityEngine.Mathf.Clamp(Options.BranchPages.Value, 1, 200);
            Chars.Own("Branches", "SecondsBetweenRequests", 1.5f,
                "Пауза между обращениями к сайту, в секундах. Меньше 0.25 не ставится: сайт игры не должен получать от мода поток запросов.", e => Options.BranchGap = e);
            Options.BranchGap.Value = UnityEngine.Mathf.Clamp(Options.BranchGap.Value, 0.25f, 30f);
            Chars.Own("Branches", "KnownHours", 24,
                "Сколько часов доверять уже найденной ветке, прежде чем проверить её заново, от 1 до 720. Люди иногда меняют ветки, поэтому раз в сутки мод перепроверяет.", e => Options.BranchHours = e);
            Options.BranchHours.Value = UnityEngine.Mathf.Clamp(Options.BranchHours.Value, 1, 720);
            Chars.Own("Branches", "UnknownHours", 6,
                "Сколько часов ждать перед новой попыткой по бойцу, о котором ничего не нашлось или нашлась только половина, от 1 до 720.", e => Options.BranchMissHours = e);
            Options.BranchMissHours.Value = UnityEngine.Mathf.Clamp(Options.BranchMissHours.Value, 1, 720);
            Chars.Own("Branches", "SiteHoursFromUtc", 3,
                "На сколько часов время сайта игры опережает UTC. Нужно, чтобы у поиска были те же даты, что в архиве битв.", e => Options.BranchShift = e);
            Options.BranchShift.Value = UnityEngine.Mathf.Clamp(Options.BranchShift.Value, -12, 14);
            Chars.Own("Branches", "RememberFighters", 4000,
                "Сколько бойцов держать в памяти веток, от 200 до 20000. Лишние вытесняются, начиная с самых давних.", e => Options.BranchKeep = e);
            Options.BranchKeep.Value = UnityEngine.Mathf.Clamp(Options.BranchKeep.Value, 200, 20000);
            Chars.Own("Info", "ArmorByZones", true,
                "Показывать броню по точкам: в карточке игрока пятью строками (голова, туловище, руки, ноги) и в окне атаки под именем цели. Если выключено, в карточке одна строка — средняя броня по пяти точкам.", e => Options.ArmorZones = e);
            Chars.Own("Info", "ProfessionTotal", true,
                "На вкладке «Профессии» писать справа от названия изученной профессии её общее значение. Полоска под названием показывает только остаток до следующего уровня, по ней не видно, сколько набрано всего.", e => Options.TradeTotal = e);
            Options.BranchCache = Config.Bind("Branches", "Cache", "",
                "Служебное: найденные ветки в виде «id.класс.ветка.элита.час» через точку с запятой. Заполняется само.");

            Chars.Own("Log", "Verbose", true,
                "Писать подробности работы: что нажато, что найдено в сумке, какие окна перестроены. Подробности идут только в BepInEx/cache/NewAgeQoL/qol.log, он ограничен двумя файлами по 10 МБ; в LogOutput.log попадают только ошибки и важные события.", e => Options.Verbose = e);
            Chars.Once("Log", "VerboseQuiet",
                "Служебная отметка: подробный журнал после обновления мода уже выключен. Пока её нет, мод один раз выключит журнал, даже если в старых настройках он был включён. После этого включённый журнал — твоя настройка, мод его не трогает.", () => Options.Verbose.Value = false);
            Chars.Once("Log", "VerboseDebug",
                "Служебная отметка: на время отладки подробный журнал уже включён. Пока её нет, мод один раз включит журнал, даже если в старых настройках он был выключен. После этого выключенный журнал — твоя настройка, мод его не трогает.", () => Options.Verbose.Value = true);

            Chars.Legacy(Options.LastCharacter.Value);
            Chars.Tidy(Config);

            Patches.Apply(Guid, typeof(Plugin).Assembly);

            try { ErrorTap.Hook(); }
            catch (System.Exception e) { Journal.Log.LogError("ErrorTap: " + e.Message); }

            Health.Start();

            Journal.Log.LogInfo("New Age QoL " + Version + " loaded.");
        }

        private static void Upgrade(ConfigEntry<string> cfg, params string[] wasBefore)
        {
            if (cfg == null) return;
            foreach (var old in wasBefore)
                if (cfg.Value == old) { cfg.Value = (string)cfg.DefaultValue; return; }
        }

        private void OnScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            Wake();
        }

        internal static void Wake()
        {
            Health.Tell();
            Curtain.Raise();
            try
            {
                CombatBar.Wake();
                SideButtons.Wake();
                ChatDock.Wake();
                Enchantments.Wake();
                HelpColumn.Wake();
                SpeedBar.Wake();
                Chaotic.Wake();
                ShopCards.Wake();
                Counter.Wake();
                Contracts.Wake();
                CombatCam.Wake();
                ClassIcons.Wake();
            }
            catch (System.Exception e) { Journal.Caught("[scene] awake: " + e.Message); }
        }

        private static bool _off;

        private void LateUpdate()
        {
            if (_off) return;
            Loop.Run(Loop.Late());
        }

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
            Health.Silence();
            ErrorTap.Unhook();
            CultPotions.Shutdown();
            Ingots.Shutdown();
            DressDrag.Shutdown();
            CardAsk.Shutdown();
            Claims.Shutdown();
            Blink.Shutdown();
            DiskJournal.Detach(Logger);
        }

        private void Update()
        {
            LoadTimer.Tick();
            if (_off) return;
            Loop.Run(Loop.Parts());
        }
    }
}
