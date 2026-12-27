namespace NewAgeQoL
{
    internal static class CharSwitch
    {
        internal static void Wire()
        {
            Chars.OnSwitch("Settings", Settings.Close);
            Chars.OnSwitch("Hotkeys", Hotkeys.Forget);
            Chars.OnSwitch("Storage", Storage.Forget);
            Chars.OnSwitch("MoveMode", MoveMode.Forget);
            Chars.OnSwitch("Manikin", Manikin.Forget);
            Chars.OnSwitch("Flasks", Flasks.Reset);
            Chars.OnSwitch("Artifacts", Artifacts.ForgetWorn);
            Chars.OnSwitch("SlotSwap", SlotSwap.Forget);
            Chars.OnSwitch("Teleports", Teleports.Forget);
            Chars.OnSwitch("Enchantments", Enchantments.Forget);
            Chars.OnSwitch("Friends", Friends.Forget);
            Chars.OnSwitch("QuestBoard", QuestBoard.Forget);
            Chars.OnSwitch("Trades", Trades.Forget);
            Chars.OnSwitch("CraftCalc", CraftCalc.Forget);
            Chars.OnSwitch("Haul", Haul.Leave);
        }
    }
}
