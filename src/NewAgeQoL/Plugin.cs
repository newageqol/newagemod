using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace NewAgeQoL
{
    [BepInPlugin(Guid, "New Age QoL", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "newage.qol";
        public const string Version = "0.78.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;
        internal static ConfigEntry<int> CfgTownArenaId;
        internal static ConfigEntry<string> CfgTownArenaWords;
        internal static ConfigEntry<string> CfgSeenVersion;
        internal static ConfigEntry<string> CfgHotkeys;
        internal static ConfigEntry<string> CfgHotkeysAll;
        internal static ConfigEntry<bool> CfgHotkeysDone;
        internal static ConfigEntry<string> CfgHotkeySeededOwn;
        internal static ConfigEntry<string> CfgHotkeySkills;
        internal static ConfigEntry<string> CfgHotkeySeeded;
        internal static ConfigEntry<string> CfgHotkeyOld;
        internal static ConfigEntry<bool> CfgHotkeyOldTaken;
        internal static ConfigEntry<string> CfgStash;
        internal static ConfigEntry<int> CfgContractsTabId;
        internal static ConfigEntry<int> CfgContractsIcon;
        internal static ConfigEntry<string> CfgContractsIconImage;
        internal static ConfigEntry<string> CfgContractCache;
        internal static ConfigEntry<string> CfgRecipeIconTabs;
        internal static ConfigEntry<bool> CfgFlaskAfterFight;
        internal static readonly ConfigEntry<bool>[] CfgVitalAfterFight = new ConfigEntry<bool>[3];
        internal static ConfigEntry<bool> CfgChargesAfterFight;
        internal static ConfigEntry<string> CfgPortalForwards;
        internal static ConfigEntry<int> CfgFlaskHpId;
        internal static ConfigEntry<int> CfgFlaskManaId;
        internal static ConfigEntry<int> CfgFlaskEnergyId;
        internal static ConfigEntry<int> CfgFlaskMushroomId;
        internal static ConfigEntry<string> CfgFlaskHpName;
        internal static ConfigEntry<string> CfgFlaskManaName;
        internal static ConfigEntry<string> CfgFlaskEnergyName;
        internal static ConfigEntry<string> CfgFlaskMushroomName;
        internal static ConfigEntry<bool> CfgCounterAuto;
        internal static ConfigEntry<bool> CfgBlockButton;
        internal static ConfigEntry<string> CfgHaulWindow;
        internal static ConfigEntry<int> CfgCounterId;
        internal static ConfigEntry<bool> CfgVerbose;
        internal static ConfigEntry<string> CfgManikin;
        internal static ConfigEntry<int> CfgManikinKit;
        internal static ConfigEntry<string> CfgStorageCache;
        internal static ConfigEntry<bool> CfgManikinOn;
        internal static ConfigEntry<string> CfgManikinTaken;
        internal static ConfigEntry<string> CfgManikinSpare;
        internal static ConfigEntry<float> CfgCamPanExtra;
        internal static ConfigEntry<float> CfgCamRoomExtra;
        internal static ConfigEntry<string> CfgOnlineClanCache;
        internal static ConfigEntry<string> CfgOnlineClanNames;
        internal static ConfigEntry<bool> CfgOnlineByClan;
        internal static ConfigEntry<int> CfgLastCharacter;
        internal static ConfigEntry<bool> CfgSharePrefs;
        internal static ConfigEntry<string> CfgOnlineWindow;
        internal static ConfigEntry<string> CfgQuestWindow;
        internal static ConfigEntry<string> CfgQuestTracked;
        internal static ConfigEntry<bool> CfgDailyToast;
        internal static ConfigEntry<bool> CfgWalkHex;
        internal static ConfigEntry<bool> CfgWalkKeys;
        internal static ConfigEntry<bool> CfgWalkGlow;
        internal static ConfigEntry<float> CfgSoundVolume;
        internal static ConfigEntry<float> CfgPmVolume;
        internal static ConfigEntry<bool> CfgTaskbarBlink;
        internal static ConfigEntry<bool> CfgDesktopToasts;
        internal static ConfigEntry<string> CfgSpellOrder;
        internal static ConfigEntry<float> CfgMusicVolume;
        internal static ConfigEntry<float> CfgSmallScreen;
        internal static ConfigEntry<float> CfgPotionScale;
        internal static ConfigEntry<float> CfgChatTextScale;
        internal static ConfigEntry<bool> CfgNewPlaces;
        internal static ConfigEntry<bool> CfgNewArenas;
        internal static ConfigEntry<bool> CfgRosterFolded;
        internal static ConfigEntry<bool> CfgFightsFolded;
        internal static bool NewPlaces => CfgNewPlaces != null && CfgNewPlaces.Value;

        public static bool NewArenas => CfgNewArenas != null && CfgNewArenas.Value;


        internal static ConfigEntry<string> CfgEffectsWindow;
        internal static ConfigEntry<bool> CfgHelpFolded;
        internal static ConfigEntry<string> CfgTravelSpots;
        internal static ConfigEntry<string> CfgTravelGates;
        internal static ConfigEntry<int> CfgTravelTown;
        internal static ConfigEntry<int> CfgTravelOuter;
        internal static ConfigEntry<bool> CfgBranchesOn;
        internal static ConfigEntry<bool> CfgBranchServer;
        internal static ConfigEntry<int> CfgBranchDays;
        internal static ConfigEntry<int> CfgBranchSearches;
        internal static ConfigEntry<int> CfgBranchPages;
        internal static ConfigEntry<float> CfgBranchGap;
        internal static ConfigEntry<int> CfgBranchHours;
        internal static ConfigEntry<int> CfgBranchMissHours;
        internal static ConfigEntry<int> CfgBranchShift;
        internal static ConfigEntry<int> CfgBranchKeep;
        internal static ConfigEntry<string> CfgBranchCache;
        internal static ConfigEntry<bool> CfgArmorZones;
        internal static ConfigEntry<bool> CfgTradeTotal;

        private void Awake()
        {
            Log = Logger;
            DiskJournal.Attach(Logger);
            Instance = this;
            ModSwitch.Bind(Config);
            if (!ModSwitch.On)
            {
                _off = true;
                try { new Harmony(Guid).CreateClassProcessor(typeof(ModSwitchButtonPatch)).Patch(); }
                catch (System.Exception e) { Log.LogError("Harmony: ModSwitchButtonPatch — " + e.Message); }
                Log.LogInfo("Mod is disabled: the client runs as usual, it can be enabled with the \"Enable mod\" button in the game settings.");
                return;
            }
            Health.Listen();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
            Chars.Home(Config);
            Lang.Bind(Config);
            AssetSync.Boot();


            Rushes.Bind();
            Chars.Own("Town", "ArenaDoorId", 0,
                "id двери арены в городе. 0 — искать дверь по ArenaDoorWords.", e => CfgTownArenaId = e);
            Chars.Own("Town", "ArenaDoorWords", "aren",
                "Части служебных имён двери арены среди дверей города: имени объекта, ключа подписи или имени картинки (через запятую, регистр не важен). Подпись на языке игры сюда не попадает. Если дверь не нашлась, полный список дверей с их id пишется в лог.", e => CfgTownArenaWords = e);

            Chars.Own("Inventory", "ContractsTabNumber", 40,
                "Номер вкладки «Контракты». Должен быть свободным: сервер шлёт номера 1…23.", e => CfgContractsTabId = e);
            Chars.Own("Inventory", "ContractsTabIcon", 16,
                "Запасная картинка вкладки «Контракты» — номер чужой вкладки, у которой её одолжить, пока мод не увидел ни одного контракта.", e => CfgContractsIcon = e);
            CfgContractsIconImage = Config.Bind("Inventory", "ContractsTabIconImage", "",
                "Картинка предмета-контракта для вкладки. Заполняется сама при первом увиденном контракте.");
            CfgContractCache = Config.Bind("Inventory", "ContractNumberCache", "",
                "Узнанные номера контрактов в виде «id:номер» через запятую. Заполняется сама и нужна, чтобы вкладка «Контракты» сразу открывалась по порядку, не дожидаясь названий с сервера.");

            Focus.Cfg = Config.Bind("Combat", "FocusCombo", true,
                "ВКЛ: в начале боя связка «Сосредоточенность + приём» включена. Shift+клик по «Сосредоточенности» включает и снимает её, и выбор запоминается на следующие бои для всех персонажей.");

            Chars.Own("Flasks", "RefillAfterFight", false,
                "Старая общая настройка «Пить после боя» для жизни, маны и энергии сразу. Больше не используется: при обновлении мод перенёс её в RefillLifeAfterFight, RefillManaAfterFight и RefillEnergyAfterFight.", e => CfgFlaskAfterFight = e);
            Chars.Own("Flasks", "RefillLifeAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам пьёт выбранную банку жизни до полного. Если банка не выбрана или кончилась — пишет об этом на экране.", e => CfgVitalAfterFight[0] = e);
            Chars.Own("Flasks", "RefillManaAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам пьёт выбранную банку маны до полного. Если банка не выбрана или кончилась — пишет об этом на экране.", e => CfgVitalAfterFight[1] = e);
            Chars.Own("Flasks", "RefillEnergyAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам пьёт выбранную банку энергии до полного. Если банка не выбрана или кончилась — пишет об этом на экране.", e => CfgVitalAfterFight[2] = e);
            Chars.Once("Flasks", "RefillSplit",
                "Служебная отметка: общая настройка «Пить после боя» уже разнесена на жизнь, ману и энергию по отдельности.", () =>
                {
                    if (CfgFlaskAfterFight == null || !CfgFlaskAfterFight.Value) return;
                    foreach (var one in CfgVitalAfterFight) if (one != null) one.Value = true;
                    CfgFlaskAfterFight.Value = false;
                });
            Chars.Own("Flasks", "RefillChargesAfterFight", false,
                "ВКЛ: после выхода из любого боя мод сам восполняет заряды выбранными грибами до полного. Если грибы не выбраны или кончились — пишет об этом на экране.", e => CfgChargesAfterFight = e);
            CfgPortalForwards = Config.Bind("Portals", "RuneOptions", "",
                "Узнанные пункты портала для рун в виде «id руны:номер пункта» через запятую. Заполняется сама, когда мод однозначно видит, какой пункт портала относится к руне.");
            Chars.Fresh("Flasks", "HpThingId", 0,
                "thingId внебоевой банки ЖИЗНИ, выбирается в настройках мода. 0 — кнопки нет.", e => CfgFlaskHpId = e);
            Chars.Fresh("Flasks", "ManaThingId", 0,
                "thingId внебоевой банки МАНЫ, выбирается в настройках мода. 0 — кнопки нет.", e => CfgFlaskManaId = e);
            Chars.Fresh("Flasks", "EnergyThingId", 0,
                "thingId внебоевой банки ЭНЕРГИИ, выбирается в настройках мода. 0 — кнопки нет.", e => CfgFlaskEnergyId = e);
            Chars.Fresh("Flasks", "MushroomThingId", 0,
                "thingId грибов (пополнение зарядов), выбирается в настройках мода. 0 — кнопки нет.", e => CfgFlaskMushroomId = e);
            Chars.Fresh("Flasks", "HpThingName", "",
                "Старая настройка: названия больше не сравниваются. Если здесь что-то записано, а HpThingId = 0, мод один раз возьмёт из сумки банку жизни по списку известных id, запишет её id и очистит это поле.", e => CfgFlaskHpName = e);
            Chars.Fresh("Flasks", "ManaThingName", "",
                "Старая настройка, как HpThingName: переводится в ManaThingId по списку id банок маны.", e => CfgFlaskManaName = e);
            Chars.Fresh("Flasks", "EnergyThingName", "",
                "Старая настройка, как HpThingName: переводится в EnergyThingId по списку id банок энергии.", e => CfgFlaskEnergyName = e);
            Chars.Fresh("Flasks", "MushroomThingName", "",
                "Старая настройка, как HpThingName: переводится в MushroomThingId по списку id грибов.", e => CfgFlaskMushroomName = e);


            Chars.Own("Combat", "CounterOnPlayers", true,
                "Один раз за бой, в первой же фазе, ставить контрприём на себя, если среди врагов есть живой ИГРОК (хаотические бои, арена, нападение в мире): мобов это не касается, приёмами бьют только игроки. Дальше мод контрприём не обновляет — следующие ставишь сам. Заряды проверяются ОДИН раз, в начале боя: не хватало их на старте — в этом бою мод больше не лезет, даже если заряды потом пополнить.", e => CfgCounterAuto = e);
            Chars.Own("Combat", "CounterDodgeId", 4,
                "id приёма «Контрприем» среди приёмов. Менять не нужно: 4 — его номер в игре.", e => CfgCounterId = e);
            CfgBlockButton = Config.Bind("Combat", "BlockButton", true,
                "Кнопка блока на панели боя рядом с ударом: блок на голову и, если хватает очков действия, на одну случайную точку.");
            CfgHaulWindow = Config.Bind("Haul", "Window", "",
                "Положение и высота окна «Добыча» в виде «x;y;высота;ширина». Заполняется само.");
            CfgSharePrefs = Config.Bind("Report", "SharePrefs", true,
                "Раз за запуск игры отправлять разработчику настройки мода: только то, что игрок выбирает сам (строки окна «Настройки мода» и переключатели в окнах мода) с их названиями, номер персонажа и версию мода. Служебные значения не отправляются. Пароли, ники, тексты и переписка не отправляются. Выключено — мод ничего не отправляет.");

            Chars.Own("Travel", "Spots",
                "Скорпионы@1002:19, Баньши@1002:52, Сокрушители@1002:38, Тигры@1002:21, Зомби@1002:51, Ифриты@1002:34, "
                + "Рыцари смерти@1003:47, Наги@1003:63, Сатиры@1003:31, "
                + "Дриады@1005:19, Миносы@1005:57, Личи@1005:41",
                "Пункты списка: «название@участок:вершина» через запятую, в том порядке, в каком они нужны. Номер вершины — тот же, что мод подписывает на карте, а участок нужен потому, что номера у участков свои. Дорогу на другой участок мод прокладывает сам по разделу Gates. Участок можно и не писать («Руины:60») — тогда мод ищет вершину на той карте, где стоишь.", e => CfgTravelSpots = e);
            Chars.Own("Travel", "Gates",
                "1002>1003:64, 1002>1006:69, 1002>1014:75, 1002>1011:79, 1003>1002:15, 1003>1015:69, 1004>1014:69, 1005>1011:0, 1006>1002:0, 1006>1014:21, 1007>1008:14, 1007>1009:34, 1007>1024:29, 1008>1007:0, 1009>1010:22, 1009>1007:0, 1011>1002:0, 1011>1014:9, 1011>1012:28, 1011>1005:35, 1011>1021:18, 1012>1011:0, 1014>1002:0, 1014>1004:14, 1014>1011:17, 1014>1006:24, 1015>1003:0, 1015>1023:24, 1016>1017:23, 1017>1016:0, 1018>1019:17, 1018>1020:35, 1019>1018:0, 1019>1020:18, 1020>1018:0, 1020>1019:17, 1021>1011:0, 1021>1022:22, 1024>1007:0, 1025>1026:75, 1025>1027:71, 1026>1025:0, 1027>1025:0, 1000>2:0, 1002>2:0, 1004>63:0, 1006>85:16, 1007>85:0, 1012>172:23, 1013>172:0, 1015>367:17, 1016>63:0, 1018>367:0, 1021>439:15, 1025>440:0, 172>1012:0, 2>1000:0, 2>1002:0, 367>1015:0, 367>1018:0, 439>1021:0, 440>1025:0, 440>439:0, 63>1004:0, 63>1016:0, 85>1006:0, 85>1007:0",
                "Переходы между участками и проходы через локации: «откуда>куда:вершина». Участки — id от 1000, локации — меньше 1000. С участка идут через точку-вершину, из локации — её выходом или дверью, там вершина 0. По ним мод сам прокладывает дорогу к нужному участку, хоть через несколько переходов и локаций, и подтверждает каждый за игрока.", e => CfgTravelGates = e);

            Upgrade(CfgTravelSpots,
                "Скорпионы:19, Баньши:52, Сокрушители:38, Тигры:21, Зомби:51, Ифриты:34",
                "Скорпионы@1002:19, Баньши@1002:52, Сокрушители@1002:38, Тигры@1002:21, Зомби@1002:51, Ифриты@1002:34, "
                + "Рыцари смерти@1003:47, Наги@1003:63, Сатиры@1003:31");
            Upgrade(CfgTravelGates, "1002>1003:64, 1003>1002:15", "1002>1003:64, 1003>1002:15, 1002>1011:79, 1011>1002:0, 1011>1005:35, 1005>1011:0", "1002>1003:64, 1002>1006:69, 1002>1014:75, 1002>1011:79, 1003>1002:15, 1003>1015:69, 1004>1014:69, 1006>1002:0, 1006>1014:21, 1008>1007:0, 1009>1007:0, 1009>1010:22, 1011>1002:0, 1011>1014:9, 1011>1012:28, 1011>1005:35, 1011>1021:18, 1014>1002:0, 1014>1004:14, 1014>1011:17, 1014>1006:24, 1015>1003:0, 1015>1023:24, 1018>1019:17, 1018>1020:35, 1019>1018:0, 1019>1020:18, 1005>1011:0");
            Chars.Own("Travel", "TownLocation", 2,
                "id города, из которого начинается поход. 2 — Иллениум.", e => CfgTravelTown = e);
            Chars.Own("Travel", "OuterWorldLocation", 1002,
                "id участка карты, куда выводит выход из этого города. 1002 — внешний мир вокруг Иллениума.", e => CfgTravelOuter = e);





            CfgHotkeysAll = Config.Bind("Hotkeys", "Shared", "",
                "Горячие клавиши мода, общие для всех персонажей аккаунта: «действие=клавиши» через |. Окна, мир, бой, банки и приёмы: приёмы у всех персонажей одни и те же. Умения и заклинания у каждого персонажа свои и лежат в его файле. Заполняется из окна горячих клавиш.");
            CfgHotkeyOld = Config.Bind("Hotkeys", "SharedSkillKeys", "",
                "Клавиши заклинаний, которые раньше были общими на аккаунт: «действие=клавиши» через |. Теперь заклинания у каждого персонажа свои, и мод один раз раздаёт отсюда каждому персонажу те, которые тот знает. Заполняется сам.");
            CfgHotkeysDone = Config.Bind("Hotkeys", "SharedReady", false,
                "Служебная отметка: общий список клавиш аккаунта уже заведён. Пока её нет, мод один раз возьмёт общие клавиши у персонажа, которым зайдёшь первым. После этого пустой общий список — твоя настройка, старые клавиши из файлов персонажей мод больше не подтягивает.");
            CfgHotkeySeeded = Config.Bind("Hotkeys", "Seeded", "",
                "Действия, которым мод уже один раз выставил клавишу по умолчанию, через |. Нужно, чтобы новые клавиши доехали до старых настроек, но не возвращались, если ты их снял.");
            Chars.Fresh("Hotkeys", "Seeded", "",
                "Старые отметки клавиш по умолчанию этого персонажа. Мод один раз переносит их в общий файл аккаунта и дальше не использует.", e => CfgHotkeySeededOwn = e);
            Chars.Fresh("Hotkeys", "Bindings", "",
                "Клавиши умений и заклинаний этого персонажа: «действие=клавиши» через |. Они только его: на другом персонаже та же клавиша свободна. Приёмы и остальные клавиши общие для аккаунта и лежат в newage.qol.cfg.", e => CfgHotkeys = e);
            Chars.Fresh("Hotkeys", "SkillKeysTaken", false,
                "Служебная отметка: этот персонаж уже забрал себе старые общие клавиши заклинаний из newage.qol.cfg. Дальше его клавиши заклинаний только его.", e => CfgHotkeyOldTaken = e);
            Chars.Fresh("Hotkeys", "KnownSkills", "",
                "Список умений, приёмов и заклинаний персонажа, чтобы их можно было назначить вне боя. Заполняется сам.", e => CfgHotkeySkills = e);
            Chars.Own("Mod", "SeenVersion", "",
                "Версия мода, список изменений которой уже показали. Заполняется сама.", e => CfgSeenVersion = e);
            Chars.Fresh("Town", "StashedArtifacts", "",
                "Что нужно вернуть после сдачи, в виде «вещь;слот» через запятую. Слот 0 значит, что вещь была в сумке. Заполняется и очищается кнопкой хранилища.", e => CfgStash = e);


            Chars.Own("Inventory", "RecipeIconTabs", "5,15,17,22",
                "Номера вкладок, где рецепт показывается иконкой создаваемой вещи.", e => CfgRecipeIconTabs = e);


            Chars.Fresh("Artifacts", "Manikin", "",
                "Запасные наборы: во что переодеться, когда вещи сданы в хранилище. Наборы разделены «|», внутри набора пары «слот:номер вещи» через запятую. Заполняется само из окна «Запасной набор».", e => CfgManikin = e);
            Chars.Fresh("Artifacts", "SpareSetActive", 0,
                "Какой запасной набор выбран, номер с нуля. Ставится сам из окна набора и при выборе набора кнопкой хранилища.", e => CfgManikinKit = e);
            Chars.Fresh("Artifacts", "ManikinWorn", false,
                "Сейчас надет запасной набор, а прежние вещи ждут возврата. Ставится и снимается сам кнопками сдачи и возврата.", e => CfgManikinOn = e);
            Chars.Fresh("Artifacts", "SpareSetTaken", "",
                "Что запасной набор взял из хранилища, пары «номер вещи:количество». При возврате эти вещи уезжают обратно в хранилище, остальные остаются в сумке. Заполняется само.", e => CfgManikinTaken = e);
            Chars.Fresh("Artifacts", "SpareSetBag", "",
                "Сколько вещей из основного набора лежало в сумке до запасного набора, пары «номер вещи:количество». При возврате они не считаются частью основного набора, поэтому весь набор забирается из хранилища. Заполняется само.", e => CfgManikinSpare = e);
            Chars.Fresh("Artifacts", "StorageCache", "",
                "Что мод в последний раз видел в хранилище, пары «номер вещи:количество». Нужно, чтобы окно запасного набора показывало вещи из хранилища, когда ты не в нём. Заполняется само.", e => CfgStorageCache = e);
            CfgOnlineClanCache = Config.Bind("Online", "ClanIconCache", "",
                "Узнанные коды значков кланов для окна «Кто в игре» в виде «значок:код» через запятую. Заполняется само, чтобы значки появлялись сразу.");
            CfgOnlineClanNames = Config.Bind("Online", "ClanNameCache", "",
                "Узнанные названия кланов в виде «значок=название» через запятую. Заполняется само, чтобы в режиме «по кланам» заголовки групп были с названиями, а не с именами значков.");
            Chars.Own("Online", "GroupByClan", true,
                "В окне «Кто в игре» группировать игроков по кланам: сначала заголовок клана, под ним его игроки. ВЫКЛ — общим списком по уровню. По умолчанию ВКЛ. Переключается кнопкой в самом окне.", e => CfgOnlineByClan = e);
            Chars.Once("Online", "GroupByClanOn",
                "Служебная отметка: группировка по кланам после обновления мода уже включена. Пока её нет, мод один раз включит её, даже если в старых настройках она была выключена. После этого выключенная группировка — твоя настройка, мод её не трогает.", () => CfgOnlineByClan.Value = true);
            ChatColors.Bind();
            Chars.Own("Combat", "WalkHexHighlight", true,
                "В фазе ходьбы подсвечивать клетку под мышью, чтобы было видно, куда именно попадёт клик.", e => CfgWalkHex = e);
            Chars.Own("Combat", "WalkKeys", true,
                "В фазе ходьбы выбирать клетку стрелками на клавиатуре, а Enter'ом идти на выбранную. Выбранная клетка обведена жёлтым; сдвинул мышь — обвод снова идёт за ней. Клавиши меняются в окне горячих клавиш.", e => CfgWalkKeys = e);
            Chars.Own("Combat", "WalkGlowFix", true,
                "Убирать залипшую подсветку клеток: в фазе боя снимаются остатки зоны ходьбы, в фазе ходьбы подсвечены только клетки, куда можно дойти с текущими очками хода. Круг вокруг монолитов, мемориалов и призванных существ мод переставляет следом за хозяином, если того перенесло по полю (например, «Изгибом реальности»), и снимает круг, когда хозяина не стало. Любая другая заливка клеток снимается как забытая: остаются только своё выделение, круги живых хозяев, прицел мода и метка открытого окна выбора действия. Заодно мод возвращает свой цвет клеткам, на которых краска осталась от выделения, которое игра забыла снять.", e => CfgWalkGlow = e);
            Chars.Own("Combat", "EffectsWindow", "",
                "Положение окна «Эффекты» в виде «x;y». Заполняется само при перетаскивании.", e => CfgEffectsWindow = e);
            Chars.Fresh("Combat", "SpellOrder", "",
                "Порядок заклинаний на панели в бою, номера через запятую. Заполняется само, когда переставляешь заклинания мышью после галочки слева от панели. Заклинания, которых тут нет, идут в конце в обычном порядке. Пусто — обычный порядок.", e => CfgSpellOrder = e);
            Chars.Own("Help", "Folded", false,
                "Столбец «Помощь» справа свёрнут. Меняется кнопкой со стрелкой над столбцом, состояние сохраняется между боями и входами в игру.", e => CfgHelpFolded = e);
            Chars.Own("Sounds", "FlashVolume", 0.4f,
                "Громкость звуков боя из старого клиента (начало боя, конец раунда, рог приглашения), от 0 (тишина) до 1. Звук личных сообщений настраивается отдельно. Не зависит от громкости в настройках игры: та остаётся для звуков самой игры. Заменённые звуки игры молчат, пока этот звук мода включён.", e => CfgSoundVolume = e);
            Chars.Own("Sounds", "PrivateVolume", 0.4f,
                "Громкость звука личных сообщений и сообщений команды, от 0 (тишина) до 1. Не зависит от громкости звуков боя: можно выключить звуки боя и слышать приват. Свой звук привата игры молчит всегда, поэтому 0 — полная тишина.", e => CfgPmVolume = e);
            Chars.Own("Sounds", "TaskbarBlink", true,
                "Мигать значком игры на панели задач, когда игра свёрнута или не в фокусе, а начался твой бой, пришло личное сообщение, к тебе обратились в общем, клановом, альянсовом или командном чате, пришло объявление администрации или приглашение на ивент (кроме турниров). Вход друзей, созданные хаотические бои, контракты и журнал боя не в счёт. Мигание кончается, когда переключишься на игру.", e => CfgTaskbarBlink = e);
            Chars.Own("Sounds", "DesktopToasts", true,
                "Показывать уведомление Windows внизу справа, когда игра свёрнута или не в фокусе: текст личного сообщения, кто и где к тебе обратился, начало твоего боя, объявление или приглашение на ивент по твоему уровню. Длинный текст Windows обрезает на 255 знаках.", e => CfgDesktopToasts = e);
            Chars.Own("Sounds", "CombatMusicVolume", 0.5f,
                "Громкость музыки боя, от 0 (выключена) до 1. Музыка играет только в своём бою против живых игроков: каждый бой свой трек, когда трек кончается, плавно начинается следующий. Фоновая музыка игры при включённом моде всегда молчит.", e => CfgMusicVolume = e);
            CfgNewPlaces = Config.Bind("Interface", "NewLocations", false,
                "Новые локации мода (ночной Иллениум, банк, рынок и другие) и экран загрузки мода. Выключено — игра показывает свои локации и свои картинки загрузки локаций и боёв. Меняется со следующего захода в локацию.");
            CfgNewArenas = Config.Bind("Interface", "NewArenas", false,
                "Объёмные 3D-арены мода вместо плоских картинок поля в боях на арене. Выключено — бой идёт на обычной картинке арены, как раньше. Выключайте, если 3D-арена тормозит. Меняется со следующего боя.");
            CfgRosterFolded = Config.Bind("Interface", "CharactersFolded", false,
                "Список персонажей аккаунта справа свёрнут вправо. Меняется кнопкой «Персонажи» сбоку от списка, запоминается между заходами.");
            CfgFightsFolded = Config.Bind("Interface", "FightsFolded", false,
                "Список заявок и боёв Иллениума справа свёрнут вправо. Меняется кнопкой «Бои» сбоку от списка, запоминается между заходами.");
            CfgSmallScreen = Config.Bind("Interface", "SmallScreenScale", 1.2f,
                "Во сколько раз крупнее делать интерфейс мода (чат, приёмы, подсказки, кнопки) на экранах ниже 1080 точек по высоте: 1 — как в игре, 1.2 — на пятую часть крупнее, до 1.5. Крупнее пиксель в пиксель не растёт, на 1080p и больше ничего не меняется.");
            CfgPotionScale = Config.Bind("Interface", "PotionPanelScale", 1f,
                "Размер панели банок справа от чата в бою: 1 — как раньше, по месту рядом с чатом; больше — ячейки крупнее, панель при нехватке места растёт вверх над чатом; меньше — мельче. От 0.7 до 1.6.");
            CfgPotionScale.Value = UnityEngine.Mathf.Clamp(CfgPotionScale.Value, 0.7f, 1.6f);
            CfgChatTextScale = Config.Bind("Interface", "ChatTextScale", 1f,
                "Размер текста сообщений чата и журнала боя: 1 — как раньше, больше — крупнее. От 0.8 до 2.");
            CfgChatTextScale.Value = UnityEngine.Mathf.Clamp(CfgChatTextScale.Value, ChatDock.LeastScale, ChatDock.MostScale);
            CfgChatTextScale.SettingChanged += (_, __) => ChatDock.Rescale();
            CfgSoundVolume.Value = UnityEngine.Mathf.Clamp01(CfgSoundVolume.Value);
            CfgPmVolume.Value = UnityEngine.Mathf.Clamp01(CfgPmVolume.Value);
            CfgMusicVolume.Value = UnityEngine.Mathf.Clamp01(CfgMusicVolume.Value);
            Chars.Own("Combat", "CameraPanExtra", 0.5f,
                "Небольшой запас в единицах поля сверх того, что нужно, чтобы показать клетки под панелью чата: мод сам считает высоту панели в единицах поля и раздвигает границу камеры ровно на неё, а это число добавляется сверху (0 — ровно, до 20).", e => CfgCamPanExtra = e);
            CfgCamPanExtra.Value = UnityEngine.Mathf.Clamp(CfgCamPanExtra.Value, 0f, 20f);
            if (UnityEngine.Mathf.Abs(CfgCamPanExtra.Value - 4f) < 0.01f) CfgCamPanExtra.Value = 0.5f;
            if (UnityEngine.Mathf.Abs(CfgCamPanExtra.Value - 8f) < 0.01f) CfgCamPanExtra.Value = 0.5f;
            if (UnityEngine.Mathf.Abs(CfgCamPanExtra.Value - 5f) < 0.01f) CfgCamPanExtra.Value = 0.5f;
            Chars.Own("Combat", "CameraRoomExtra", 0f,
                "Насколько раздвинуть границы камеры боя во все стороны, когда включена панель чата, в единицах поля (0 — как в игре, до 20).", e => CfgCamRoomExtra = e);
            if (UnityEngine.Mathf.Abs(CfgCamRoomExtra.Value - 3f) < 0.01f) CfgCamRoomExtra.Value = 0f;
            if (UnityEngine.Mathf.Abs(CfgCamRoomExtra.Value - 2f) < 0.01f) CfgCamRoomExtra.Value = 0f;
            CfgCamRoomExtra.Value = UnityEngine.Mathf.Clamp(CfgCamRoomExtra.Value, 0f, 20f);
            Chars.Own("Quests", "DailyTaskPopups", false,
                "Показывать всплывающие карточки хода ежедневных заданий над чатом: «Торжество IV, 1/10» и подобные. ВЫКЛ — не показывать, весь список всё равно открывается кнопкой заданий дня. Окно уже выполненного задания с наградой этой галкой не трогается, оно открывается как обычно.", e => CfgDailyToast = e);
            Chars.Own("Quests", "Window", "",
                "Положение и размер окна «Задания» в виде «x;y;высота;ширина». Заполняется само, когда окно двигаешь или тянешь за нижний или правый край. Пусто — по центру, размер по умолчанию.", e => CfgQuestWindow = e);
            Chars.Own("Quests", "Tracked", "",
                "Задания, за которыми следишь, — номера через «;». Заполняется само кнопкой «Следить» в окне «Задания», крестик в списке справа от чата убирает задание. Пусто — список не показывается.", e => CfgQuestTracked = e);
            Chars.Own("Online", "Window", "",
                "Положение и размер окна «Кто в игре» в виде «x;y;высота;ширина». Заполняется само, когда окно двигаешь или тянешь за нижний или правый край. Пусто — по центру, размер по умолчанию.", e => CfgOnlineWindow = e);
            CfgLastCharacter = Config.Bind("Launch", "LastCharacter", 0,
                "id персонажа, которым ты в последний раз входил в игру через этот клиент. Заполняется само. На экране выбора персонажа мод сразу показывает его, а не того, кто заходил последним по данным сервера (например, запасного для окна «Кто в игре»). 0 — как в игре.");
            Chars.Own("Branches", "ShowBranches", true,
                "В подсказке бойца показывать его ветку классовых умений и ветку элитных. Мод ищет их в архиве битв на сайте игры по открытым логам боёв: одно классовое умение в логе однозначно называет ветку. Найденное запоминается, чтобы не спрашивать сайт заново.", e => CfgBranchesOn = e);
            Chars.Own("Branches", "UseServer", true,
                "Спрашивать ветки у сервера мода: он один ищет их в архиве битв для всех игроков и сразу отдаёт уже найденные. Если сервер не ответил, мод 10 минут ищет на сайте игры сам, как раньше. Выключено — мод всегда ищет на сайте сам.", e => CfgBranchServer = e);
            Chars.Own("Branches", "SearchDays", 7,
                "На сколько дней назад заглядывать в архив битв, от 1 до 14. Архив ищет окнами по два дня, так что 7 дней — это до четырёх запросов поиска на бойца, и то лишь пока ветка не найдена.", e => CfgBranchDays = e);
            CfgBranchDays.Value = UnityEngine.Mathf.Clamp(CfgBranchDays.Value, 1, 14);
            Chars.Own("Branches", "SearchesPerFight", 60,
                "Предохранитель: сколько поисков в архиве разрешено на один бой. Не для экономии, а чтобы мод не зациклился — мод ищет по ВСЕМ бойцам боя, пока не обойдёт всех.", e => CfgBranchSearches = e);
            CfgBranchSearches.Value = UnityEngine.Mathf.Clamp(CfgBranchSearches.Value, 1, 200);
            Chars.Own("Branches", "LogsPerFight", 30,
                "Предохранитель: сколько страниц с логами боёв разрешено скачать на один бой. Мод берёт те бои, где неизвестных бойцов больше всего, начиная со свежих.", e => CfgBranchPages = e);
            CfgBranchPages.Value = UnityEngine.Mathf.Clamp(CfgBranchPages.Value, 1, 200);
            Chars.Own("Branches", "SecondsBetweenRequests", 1.5f,
                "Пауза между обращениями к сайту, в секундах. Меньше 0.25 не ставится: сайт игры не должен получать от мода поток запросов.", e => CfgBranchGap = e);
            CfgBranchGap.Value = UnityEngine.Mathf.Clamp(CfgBranchGap.Value, 0.25f, 30f);
            Chars.Own("Branches", "KnownHours", 24,
                "Сколько часов доверять уже найденной ветке, прежде чем проверить её заново, от 1 до 720. Люди иногда меняют ветки, поэтому раз в сутки мод перепроверяет.", e => CfgBranchHours = e);
            CfgBranchHours.Value = UnityEngine.Mathf.Clamp(CfgBranchHours.Value, 1, 720);
            Chars.Own("Branches", "UnknownHours", 6,
                "Сколько часов ждать перед новой попыткой по бойцу, о котором ничего не нашлось или нашлась только половина, от 1 до 720.", e => CfgBranchMissHours = e);
            CfgBranchMissHours.Value = UnityEngine.Mathf.Clamp(CfgBranchMissHours.Value, 1, 720);
            Chars.Own("Branches", "SiteHoursFromUtc", 3,
                "На сколько часов время сайта игры опережает UTC. Нужно, чтобы у поиска были те же даты, что в архиве битв.", e => CfgBranchShift = e);
            CfgBranchShift.Value = UnityEngine.Mathf.Clamp(CfgBranchShift.Value, -12, 14);
            Chars.Own("Branches", "RememberFighters", 4000,
                "Сколько бойцов держать в памяти веток, от 200 до 20000. Лишние вытесняются, начиная с самых давних.", e => CfgBranchKeep = e);
            CfgBranchKeep.Value = UnityEngine.Mathf.Clamp(CfgBranchKeep.Value, 200, 20000);
            Chars.Own("Info", "ArmorByZones", true,
                "Показывать броню по точкам: в карточке игрока пятью строками (голова, туловище, руки, ноги) и в окне атаки под именем цели. Если выключено, в карточке одна строка — средняя броня по пяти точкам.", e => CfgArmorZones = e);
            Chars.Own("Info", "ProfessionTotal", true,
                "На вкладке «Профессии» писать справа от названия изученной профессии её общее значение. Полоска под названием показывает только остаток до следующего уровня, по ней не видно, сколько набрано всего.", e => CfgTradeTotal = e);
            CfgBranchCache = Config.Bind("Branches", "Cache", "",
                "Служебное: найденные ветки в виде «id.класс.ветка.элита.час» через точку с запятой. Заполняется само.");

            Chars.Own("Log", "Verbose", true,
                "Писать подробности работы: что нажато, что найдено в сумке, какие окна перестроены. Подробности идут только в BepInEx/cache/NewAgeQoL/qol.log, он ограничен двумя файлами по 10 МБ; в LogOutput.log попадают только ошибки и важные события.", e => CfgVerbose = e);
            Chars.Once("Log", "VerboseQuiet",
                "Служебная отметка: подробный журнал после обновления мода уже выключен. Пока её нет, мод один раз выключит журнал, даже если в старых настройках он был включён. После этого включённый журнал — твоя настройка, мод его не трогает.", () => CfgVerbose.Value = false);
            Chars.Once("Log", "VerboseDebug",
                "Служебная отметка: на время отладки подробный журнал уже включён. Пока её нет, мод один раз включит журнал, даже если в старых настройках он был выключен. После этого выключенный журнал — твоя настройка, мод его не трогает.", () => CfgVerbose.Value = true);

            Chars.Legacy(CfgLastCharacter.Value);
            Chars.Tidy(Config);

            try
            {
                var harmony = new Harmony(Guid);
                foreach (var t in typeof(Plugin).Assembly.GetTypes())
                {
                    if (t.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                    try { harmony.CreateClassProcessor(t).Patch(); Health.Patched(); }
                    catch (System.Exception e) { Health.Unpatched(t, e); Log.LogError("Harmony: " + t.Name + " — " + e.Message); }
                }
            }
            catch (System.Exception e) { Health.Unpatched(null, e); Log.LogError("Harmony: " + e); }

            try { ErrorTap.Hook(); }
            catch (System.Exception e) { Log.LogError("ErrorTap: " + e.Message); }

            Health.Start();

            Log.LogInfo("New Age QoL " + Version + " loaded.");
        }

        private static void Upgrade(ConfigEntry<string> cfg, params string[] wasBefore)
        {
            if (cfg == null) return;
            foreach (var old in wasBefore)
                if (cfg.Value == old) { cfg.Value = (string)cfg.DefaultValue; return; }
        }

        private sealed class Site
        {
            internal System.DateTime At;
            internal int Hushed;
            internal int Told;
            internal string Last;
        }

        private const int TellPerGap = 10;

        private static readonly System.Collections.Generic.Dictionary<string, Site> Sites =
            new System.Collections.Generic.Dictionary<string, Site>();

        private static string Tag(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] != '[') return "";
            int end = text.IndexOf(']');
            return end > 0 ? text.Substring(0, end + 1) : "";
        }

        private static bool Allow(string text, string who, int line, double gap, out int hushed, int tell = TellPerGap)
        {
            hushed = 0;
            string key = Tag(text) + who + ":" + line;
            var now = System.DateTime.UtcNow;
            lock (Sites)
            {
                Site site;
                if (!Sites.TryGetValue(key, out site)) { Sites[key] = new Site { At = now, Told = 1, Last = text }; return true; }
                if ((now - site.At).TotalSeconds < gap)
                {
                    if (site.Told >= tell || text == site.Last) { site.Hushed++; return false; }
                    site.Told++;
                    site.Last = text;
                    return true;
                }
                hushed = site.Hushed;
                site.Hushed = 0;
                site.At = now;
                site.Told = 1;
                site.Last = text;
                return true;
            }
        }

        private static string Again(int hushed)
        {
            return hushed > 0 ? " (and " + hushed + " more like it)" : "";
        }

        internal static void Trace(string text,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (CfgVerbose == null || !CfgVerbose.Value || Log == null) return;
            int hushed;
            if (!Allow(text, who, line, 2d, out hushed)) return;
            Log.LogDebug(text + Again(hushed));
        }

        internal static void Seldom(string text,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (CfgVerbose == null || !CfgVerbose.Value || Log == null) return;
            int hushed;
            if (!Allow(text, who, line, 600d, out hushed, 1)) return;
            Log.LogDebug(text + Again(hushed));
        }

        private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>> Heard =
            new System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>>();
        private static System.DateTime _heardAt = System.DateTime.UtcNow;

        internal static void Fresh(string text,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (CfgVerbose == null || !CfgVerbose.Value || Log == null) return;
            lock (Heard)
            {
                var now = System.DateTime.UtcNow;
                if ((now - _heardAt).TotalMinutes >= 30d) { Heard.Clear(); _heardAt = now; }
                string key = who + ":" + line;
                System.Collections.Generic.HashSet<string> seen;
                if (!Heard.TryGetValue(key, out seen)) Heard[key] = seen = new System.Collections.Generic.HashSet<string>();
                if (seen.Count >= 300 || !seen.Add(text)) return;
            }
            Log.LogDebug(text);
        }

        internal static void Slip(string where, System.Exception e,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (Log == null || e == null) return;
            string text = where + " skipped after " + e.GetType().Name + ": " + e.Message;
            int hushed;
            if (!Allow(text, who, line, 600d, out hushed, 3)) return;
            Log.LogDebug(text + " @" + who + ":" + line + Again(hushed));
        }

        internal static void Warn(string text,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (Log == null) return;
            Health.Count(text, Tag(text) + who, line);
            int hushed;
            if (!Allow(text, who, line, 60d, out hushed)) return;
            Log.LogWarning(text + " @" + who + ":" + line + Again(hushed));
        }

        internal static void Caught(string text,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (Log == null) return;
            Health.Count(text, Tag(text) + who, line);
            int hushed;
            if (!Allow(text, who, line, 60d, out hushed)) return;
            Log.LogWarning(text + " @" + who + ":" + line + Again(hushed));
        }

        internal static void Fault(string text,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null,
            [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (Log == null) return;
            Health.Count(text, Tag(text) + who, line);
            int hushed;
            if (!Allow(text, who, line, 60d, out hushed)) return;
            Log.LogError(text + Again(hushed));
        }

        private static float _updateAt = 20f;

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
            catch (System.Exception e) { Caught("[scene] awake: " + e.Message); }
        }

        private sealed class Part
        {
            internal string Name;
            internal System.Action Do;
            internal float Said;
            internal int Hushed;
            internal string Last;
        }

        private static Part[] _parts;
        private static Part[] _late;

        private static void Renew()
        {
            if (_updateAt > 0f && UnityEngine.Time.unscaledTime > _updateAt) { _updateAt = UnityEngine.Time.unscaledTime + 3600f; Updater.CheckSilent(); }
            Updater.Remind();
        }

        private static Part[] Parts()
        {
            if (_parts != null) return _parts;
            _parts = new[]
            {
                new Part { Name = "Chars.Tick", Do = Chars.Tick },
                new Part { Name = "Lang.Tick", Do = Lang.Tick },
                new Part { Name = "SideButtons.Tick", Do = SideButtons.Tick },
                new Part { Name = "Backdrop.Tick", Do = Backdrop.Tick },
                new Part { Name = "Flasks.Tick", Do = Flasks.Tick },
                new Part { Name = "Settings.Tick", Do = Settings.Tick },
                new Part { Name = "Changelog.Tick", Do = Changelog.Tick },
                new Part { Name = "Hotkeys.Tick", Do = Hotkeys.Tick },
                new Part { Name = "Updater", Do = Renew },
                new Part { Name = "SlotSwap.Tick", Do = SlotSwap.Tick },
                new Part { Name = "ContractNumbers.Tick", Do = ContractNumbers.Tick },
                new Part { Name = "Counter.Tick", Do = Counter.Tick },
                new Part { Name = "AnimAck.Tick", Do = AnimAck.Tick },
                new Part { Name = "StartNudge.Tick", Do = StartNudge.Tick },
                new Part { Name = "Market.Tick", Do = Market.Tick },
                new Part { Name = "Storage.Tick", Do = Storage.Tick },
                new Part { Name = "SkillList.Tick", Do = SkillList.Tick },
                new Part { Name = "SkillList.Aim", Do = SkillList.Aim },
                new Part { Name = "Focus.Tick", Do = Focus.Tick },
                new Part { Name = "Chest.Tick", Do = Chest.Tick },
                new Part { Name = "Roster.Tick", Do = Roster.Tick },
                new Part { Name = "FightBoard.Tick", Do = FightBoard.Tick },
                new Part { Name = "Mail.Tick", Do = Mail.Tick },
                new Part { Name = "Prefs.Tick", Do = Prefs.Tick },
                new Part { Name = "UiScale.Tick", Do = UiScale.Tick },
                new Part { Name = "Dialogs.Tick", Do = Dialogs.Tick },
                new Part { Name = "Claims.Tick", Do = Claims.Tick },
                new Part { Name = "Dozen.Tick", Do = Dozen.Tick },
                new Part { Name = "Rushes.Tick", Do = Rushes.Tick },
                new Part { Name = "Outcome.Tick", Do = Outcome.Tick },
                new Part { Name = "ClanMark.Tick", Do = ClanMark.Tick },
                new Part { Name = "TabPanelFitPatch.Tick", Do = TabPanelFitPatch.Tick },
                new Part { Name = "TabColumn.Tick", Do = TabColumn.Tick },
                new Part { Name = "GridWheel.Tick", Do = GridWheel.Tick },
                new Part { Name = "Workshop.Net", Do = Workshop.Net },
                new Part { Name = "Strike.Tick", Do = Strike.Tick },
                new Part { Name = "WalkKeys.Tick", Do = WalkKeys.Tick },
                new Part { Name = "WalkGlow.Tick", Do = WalkGlow.Tick },
                new Part { Name = "Cards.Tick", Do = Cards.Tick },
                new Part { Name = "WalkHex.Tick", Do = WalkHex.Tick },
                new Part { Name = "Notice.Tick", Do = Notice.Tick },
                new Part { Name = "Loot.Tick", Do = Loot.Tick },
                new Part { Name = "AssetSync.Tick", Do = AssetSync.Tick },
                new Part { Name = "ShopLift.Tick", Do = ShopLift.Tick },
                new Part { Name = "ItemTip.Tick", Do = ItemTip.Tick },
                new Part { Name = "Relog.Tick", Do = Relog.Tick },
                new Part { Name = "BankHall.Tick", Do = BankHall.Tick },
                new Part { Name = "Locations.Tick", Do = Locations.Tick },
                new Part { Name = "DistanceTag.Tick", Do = DistanceTag.Tick },
                new Part { Name = "HexRange.Tick", Do = HexRange.Tick },
                new Part { Name = "Pointer.Tick", Do = Pointer.Tick },
                new Part { Name = "CombatCam.Tick", Do = CombatCam.Tick },
                new Part { Name = "FlaskPicker.Tick", Do = FlaskPicker.Tick },
                new Part { Name = "OnlineList.Tick", Do = OnlineList.Tick },
                new Part { Name = "CardAsk.Tick", Do = CardAsk.Tick },
                new Part { Name = "OnlineWindow.Tick", Do = OnlineWindow.Tick },
                new Part { Name = "QuestBoard.Tick", Do = QuestBoard.Tick },
                new Part { Name = "QuestWindow.Tick", Do = QuestWindow.Tick },
                new Part { Name = "Haul.Tick", Do = Haul.Tick },
                new Part { Name = "HaulWindow.Tick", Do = HaulWindow.Tick },
                new Part { Name = "QuestTrack.Tick", Do = QuestTrack.Tick },
                new Part { Name = "CultPotions.Tick", Do = CultPotions.Tick },
                new Part { Name = "Ingots.Tick", Do = Ingots.Tick },
                new Part { Name = "StoragePick.Tick", Do = StoragePick.Tick },
                new Part { Name = "Portals.Tick", Do = Portals.Tick },
                new Part { Name = "Teleports.Tick", Do = Teleports.Tick },
                new Part { Name = "TravelEnter.Tick", Do = TravelEnter.Tick },
                new Part { Name = "ScoutEnter.Tick", Do = ScoutEnter.Tick },
                new Part { Name = "MovePace.Tick", Do = MovePace.Tick },
                new Part { Name = "Spectate.Tick", Do = Spectate.Tick },
                new Part { Name = "Manikin.Tick", Do = Manikin.Tick },
                new Part { Name = "FighterHint.Tick", Do = FighterHint.Tick },
                new Part { Name = "BodyClick.Tick", Do = BodyClick.Tick },
                new Part { Name = "Branches.Tick", Do = Branches.Tick },
                new Part { Name = "Armor.Tick", Do = Armor.Tick },
                new Part { Name = "AttackHead.Tick", Do = AttackHead.Tick },
                new Part { Name = "ActionLook.Tick", Do = ActionLook.Tick },
                new Part { Name = "EffectsWindow.Tick", Do = EffectsWindow.Tick },
                new Part { Name = "ChatDock.Tick", Do = ChatDock.Tick },
                new Part { Name = "Smiles.Tick", Do = Smiles.Tick },
                new Part { Name = "CombatBar.Tick", Do = CombatBar.Tick },
                new Part { Name = "LeftColumn.Tick", Do = LeftColumn.Tick },
                new Part { Name = "RealTime.Tick", Do = RealTime.Tick },
                new Part { Name = "Enchantments.Tick", Do = Enchantments.Tick },
                new Part { Name = "Quickslots.Tick", Do = Quickslots.Tick },
                new Part { Name = "HelpColumn.Tick", Do = HelpColumn.Tick },
                new Part { Name = "SpeedBar.Tick", Do = SpeedBar.Tick },
                new Part { Name = "Chaotic.Tick", Do = Chaotic.Tick },
                new Part { Name = "ClaimRoster.Tick", Do = ClaimRoster.Tick },
                new Part { Name = "Sounds.Tick", Do = Sounds.Tick },
                new Part { Name = "Blink.Tick", Do = Blink.Tick },
                new Part { Name = "MapCenter.Tick", Do = MapCenter.Tick },
                new Part { Name = "RangeSync.Tick", Do = RangeSync.Tick },
                new Part { Name = "CombatMusic.Tick", Do = CombatMusic.Tick },
                new Part { Name = "AssetSync.ArenaTick", Do = AssetSync.ArenaTick },
                new Part { Name = "Curtain.Tick", Do = Curtain.Tick },
                new Part { Name = "Health.Tick", Do = Health.Tick },
            };
            return _parts;
        }

        private static Part[] Late()
        {
            if (_late != null) return _late;
            _late = new[]
            {
                new Part { Name = "LeftColumn.Keep", Do = LeftColumn.Keep },
                new Part { Name = "CombatBar.Keep", Do = CombatBar.Keep },
                new Part { Name = "Chaotic.Keep", Do = Chaotic.Keep },
                new Part { Name = "ChatPick.Tick", Do = ChatPick.Tick },
                new Part { Name = "ActionAsk.Keep", Do = ActionAsk.Keep },
            };
            return _late;
        }

        private static void Run(Part[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                try { part.Do(); }
                catch (System.Exception e) { Stumble(part, e); }
            }
        }

        private static void Stumble(Part part, System.Exception e)
        {
            string what = e.GetType().Name + ": " + e.Message;
            if (part.Said > 0f && what == part.Last && UnityEngine.Time.unscaledTime - part.Said < 300f) { part.Hushed++; return; }
            int hushed = part.Hushed;
            part.Hushed = 0;
            part.Last = what;
            part.Said = UnityEngine.Time.unscaledTime;
            Log?.LogWarning("[frame] " + part.Name + " failed, the mod finished the rest" + (hushed > 0 ? " (same failure " + hushed + " more times since last report)" : "") + ": " + e);
        }

        private static bool _off;

        private void LateUpdate()
        {
            if (_off) return;
            Run(Late());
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
            Rushes.Shutdown();
            Blink.Shutdown();
            DiskJournal.Detach(Logger);
        }

        private void Update()
        {
            LoadTimer.Tick();
            if (_off) return;
            Run(Parts());
        }
    }
}
