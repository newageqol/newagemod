using BepInEx.Configuration;

namespace NewAgeQoL
{
    internal static class Options
    {
        internal static ConfigEntry<string> SeenVersion;
        internal static ConfigEntry<string> Hotkeys;
        internal static ConfigEntry<string> HotkeysAll;
        internal static ConfigEntry<bool> HotkeysDone;
        internal static ConfigEntry<string> HotkeySeededOwn;
        internal static ConfigEntry<string> HotkeySkills;
        internal static ConfigEntry<string> HotkeySeeded;
        internal static ConfigEntry<string> HotkeyOld;
        internal static ConfigEntry<bool> HotkeyOldTaken;
        internal static ConfigEntry<string> Stash;
        internal static ConfigEntry<int> ContractsTabId;
        internal static ConfigEntry<int> ContractsIcon;
        internal static ConfigEntry<string> ContractsIconImage;
        internal static ConfigEntry<string> ContractCache;
        internal static ConfigEntry<string> RecipeIconTabs;
        internal static ConfigEntry<bool> FlaskAfterFight;
        internal static readonly ConfigEntry<bool>[] VitalAfterFight = new ConfigEntry<bool>[3];
        internal static ConfigEntry<bool> ChargesAfterFight;
        internal static ConfigEntry<string> PortalForwards;
        internal static ConfigEntry<int> FlaskHpId;
        internal static ConfigEntry<int> FlaskManaId;
        internal static ConfigEntry<int> FlaskEnergyId;
        internal static ConfigEntry<int> FlaskMushroomId;
        internal static ConfigEntry<string> FlaskHpName;
        internal static ConfigEntry<string> FlaskManaName;
        internal static ConfigEntry<string> FlaskEnergyName;
        internal static ConfigEntry<string> FlaskMushroomName;
        internal static ConfigEntry<bool> CounterAuto;
        internal static ConfigEntry<bool> BlockButton;
        internal static ConfigEntry<string> HaulWindow;
        internal static ConfigEntry<int> CounterId;
        internal static ConfigEntry<bool> Verbose;
        internal static ConfigEntry<string> Manikin;
        internal static ConfigEntry<int> ManikinKit;
        internal static ConfigEntry<string> StorageCache;
        internal static ConfigEntry<bool> ManikinOn;
        internal static ConfigEntry<string> ManikinTaken;
        internal static ConfigEntry<string> ManikinSpare;
        internal static ConfigEntry<float> CamPanExtra;
        internal static ConfigEntry<float> CamRoomExtra;
        internal static ConfigEntry<string> OnlineClanCache;
        internal static ConfigEntry<string> OnlineClanNames;
        internal static ConfigEntry<bool> OnlineByClan;
        internal static ConfigEntry<int> LastCharacter;
        internal static ConfigEntry<bool> SharePrefs;
        internal static ConfigEntry<string> OnlineWindow;
        internal static ConfigEntry<string> QuestWindow;
        internal static ConfigEntry<string> QuestTracked;
        internal static ConfigEntry<bool> DailyToast;
        internal static ConfigEntry<bool> WalkHex;
        internal static ConfigEntry<bool> WalkKeys;
        internal static ConfigEntry<bool> WalkGlow;
        internal static ConfigEntry<float> SoundVolume;
        internal static ConfigEntry<float> PmVolume;
        internal static ConfigEntry<bool> TaskbarBlink;
        internal static ConfigEntry<bool> DesktopToasts;
        internal static ConfigEntry<string> SpellOrder;
        internal static ConfigEntry<bool> SpellsFolded;
        internal static ConfigEntry<float> MusicVolume;
        internal static ConfigEntry<float> SmallScreen;
        internal static ConfigEntry<float> PotionScale;
        internal static ConfigEntry<float> ChatTextScale;
        internal static ConfigEntry<bool> NewPlaces;
        internal static ConfigEntry<bool> NewArenas;
        internal static ConfigEntry<bool> RosterFolded;
        internal static ConfigEntry<bool> FightsFolded;
        internal static bool PlacesOn => NewPlaces != null && NewPlaces.Value;

        internal static bool ArenasOn => NewArenas != null && NewArenas.Value;


        internal static ConfigEntry<string> EffectsWindow;
        internal static ConfigEntry<bool> HelpFolded;
        internal static ConfigEntry<string> TravelSpots;
        internal static ConfigEntry<string> TravelGates;
        internal static ConfigEntry<int> TravelTown;
        internal static ConfigEntry<int> TravelOuter;
        internal static ConfigEntry<bool> BranchesOn;
        internal static ConfigEntry<bool> BranchServer;
        internal static ConfigEntry<int> BranchDays;
        internal static ConfigEntry<int> BranchSearches;
        internal static ConfigEntry<int> BranchPages;
        internal static ConfigEntry<float> BranchGap;
        internal static ConfigEntry<int> BranchHours;
        internal static ConfigEntry<int> BranchMissHours;
        internal static ConfigEntry<int> BranchShift;
        internal static ConfigEntry<int> BranchKeep;
        internal static ConfigEntry<string> BranchCache;
        internal static ConfigEntry<bool> ArmorZones;
        internal static ConfigEntry<bool> TradeTotal;
    }
}
