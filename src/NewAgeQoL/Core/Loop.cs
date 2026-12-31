using System;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class Loop
    {
        internal sealed class Part
        {
            internal readonly string Name;
            internal readonly Action Do;
            internal readonly float Every;
            internal float Next;
            internal float Said;
            internal int Hushed;
            internal string Last;

            internal Part(string name, Action act, float every = 0f)
            {
                Name = name;
                Do = act;
                Every = every;
            }
        }

        private const float HushSeconds = 300f;
        private const float RestSeconds = 5f;

        private static Part[] _parts;
        private static Part[] _late;

        internal static Part[] Parts()
        {
            if (_parts != null) return _parts;
            _parts = new[]
            {
                new Part("Chars.Tick", Chars.Tick),
                new Part("Lang.Tick", Lang.Tick),
                new Part("SideButtons.Tick", SideButtons.Tick),
                new Part("Backdrop.Tick", Backdrop.Tick),
                new Part("Flasks.Tick", Flasks.Tick),
                new Part("Settings.Tick", Settings.Tick),
                new Part("Changelog.Tick", Changelog.Tick),
                new Part("Hotkeys.Tick", Hotkeys.Tick),
                new Part("Updater", Updater.Renew),
                new Part("SlotSwap.Tick", SlotSwap.Tick),
                new Part("ContractNumbers.Tick", ContractNumbers.Tick),
                new Part("Counter.Tick", Counter.Tick),
                new Part("AnimAck.Tick", AnimAck.Tick),
                new Part("AnimHold.Tick", AnimHold.Tick),
                new Part("StartNudge.Tick", StartNudge.Tick),
                new Part("Market.Tick", Market.Tick),
                new Part("Storage.Tick", Storage.Tick),
                new Part("SkillList.Tick", SkillList.Tick),
                new Part("SkillList.Aim", SkillList.Aim),
                new Part("Focus.Tick", Focus.Tick),
                new Part("Chest.Tick", Chest.Tick),
                new Part("Roster.Tick", Roster.Tick),
                new Part("FightBoard.Tick", FightBoard.Tick),
                new Part("Mail.Tick", Mail.Tick),
                new Part("Prefs.Tick", Prefs.Tick),
                new Part("UiScale.Tick", UiScale.Tick, 0.5f),
                new Part("Dialogs.Tick", Dialogs.Tick),
                new Part("Claims.Tick", Claims.Tick),
                new Part("Dozen.Tick", Dozen.Tick),
                new Part("Outcome.Tick", Outcome.Tick),
                new Part("ClanMark.Tick", ClanMark.Tick, 1f),
                new Part("TabPanelFitPatch.Tick", TabPanelFitPatch.Tick),
                new Part("TabColumn.Tick", TabColumn.Tick),
                new Part("GridWheel.Tick", GridWheel.Tick),
                new Part("Workshop.Net", Workshop.Net, 1f),
                new Part("Strike.Tick", Strike.Tick),
                new Part("WalkKeys.Tick", WalkKeys.Tick),
                new Part("WalkGlow.Tick", WalkGlow.Tick),
                new Part("Cards.Tick", Cards.Tick),
                new Part("WalkHex.Tick", WalkHex.Tick),
                new Part("Notice.Tick", Notice.Tick),
                new Part("Loot.Tick", Loot.Tick),
                new Part("AssetSync.Tick", AssetSync.Tick),
                new Part("ShopLift.Tick", ShopLift.Tick, 0.3f),
                new Part("ItemTip.Tick", ItemTip.Tick),
                new Part("Relog.Tick", Relog.Tick),
                new Part("BankHall.Tick", BankHall.Tick),
                new Part("Locations.Tick", Locations.Tick),
                new Part("DistanceTag.Tick", DistanceTag.Tick, 0.15f),
                new Part("HexRange.Tick", HexRange.Tick),
                new Part("Pointer.Tick", Pointer.Tick),
                new Part("CombatCam.Tick", CombatCam.Tick),
                new Part("FlaskPicker.Tick", FlaskPicker.Tick),
                new Part("OnlineList.Tick", OnlineList.Tick),
                new Part("CardAsk.Tick", CardAsk.Tick),
                new Part("OnlineWindow.Tick", OnlineWindow.Tick),
                new Part("QuestBoard.Tick", QuestBoard.Tick),
                new Part("QuestWindow.Tick", QuestWindow.Tick),
                new Part("Haul.Tick", Haul.Tick),
                new Part("HaulWindow.Tick", HaulWindow.Tick),
                new Part("QuestTrack.Tick", QuestTrack.Tick),
                new Part("CultPotions.Tick", CultPotions.Tick),
                new Part("Ingots.Tick", Ingots.Tick),
                new Part("StoragePick.Tick", StoragePick.Tick),
                new Part("Portals.Tick", Portals.Tick),
                new Part("Teleports.Tick", Teleports.Tick),
                new Part("TravelEnter.Tick", TravelEnter.Tick),
                new Part("ScoutEnter.Tick", ScoutEnter.Tick),
                new Part("PointFight.Tick", PointFight.Tick),
                new Part("MovePace.Tick", MovePace.Tick),
                new Part("Spectate.Tick", Spectate.Tick),
                new Part("Manikin.Tick", Manikin.Tick),
                new Part("WardrobeCheck.Tick", WardrobeCheck.Tick, 1f),
                new Part("FighterHint.Tick", FighterHint.Tick),
                new Part("BodyClick.Tick", BodyClick.Tick),
                new Part("Branches.Tick", Branches.Tick),
                new Part("Armor.Tick", Armor.Tick),
                new Part("AttackHead.Tick", AttackHead.Tick),
                new Part("ActionLook.Tick", ActionLook.Tick),
                new Part("EffectsWindow.Tick", EffectsWindow.Tick),
                new Part("ChatDock.Tick", ChatDock.Tick),
                new Part("Smiles.Tick", Smiles.Tick),
                new Part("CombatBar.Tick", CombatBar.Tick),
                new Part("Glass.Tick", Glass.Tick),
                new Part("LeftColumn.Tick", LeftColumn.Tick),
                new Part("RealTime.Tick", RealTime.Tick),
                new Part("Enchantments.Tick", Enchantments.Tick),
                new Part("Quickslots.Tick", Quickslots.Tick, 0.25f),
                new Part("HelpColumn.Tick", HelpColumn.Tick),
                new Part("SpeedBar.Tick", SpeedBar.Tick),
                new Part("Chaotic.Tick", Chaotic.Tick),
                new Part("ClaimRoster.Tick", ClaimRoster.Tick),
                new Part("Sounds.Tick", Sounds.Tick),
                new Part("Blink.Tick", Blink.Tick),
                new Part("MapCenter.Tick", MapCenter.Tick, 0.25f),
                new Part("RangeSync.Tick", RangeSync.Tick),
                new Part("CombatMusic.Tick", CombatMusic.Tick),
                new Part("AssetSync.ArenaTick", AssetSync.ArenaTick),
                new Part("Curtain.Tick", Curtain.Tick),
                new Part("Health.Tick", Health.Tick),
            };
            return _parts;
        }

        internal static Part[] Late()
        {
            if (_late != null) return _late;
            _late = new[]
            {
                new Part("LeftColumn.Keep", LeftColumn.Keep),
                new Part("CombatBar.Keep", CombatBar.Keep),
                new Part("Chaotic.Keep", Chaotic.Keep),
                new Part("ChatPick.Tick", ChatPick.Tick),
                new Part("ActionAsk.Keep", ActionAsk.Keep),
            };
            return _late;
        }

        internal static bool Due(Part part, float now)
        {
            if (now < part.Next) return false;
            if (part.Every > 0f) part.Next = now + part.Every;
            return true;
        }

        internal static void Run(Part[] parts)
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (!Due(part, now)) continue;
                try { part.Do(); }
                catch (Exception e) { Stumble(part, e); }
            }
        }

        internal static void Stumble(Part part, Exception e)
        {
            float now = Time.unscaledTime;
            if (e is MissingMemberException || e is TypeLoadException || e is TypeInitializationException) part.Next = now + RestSeconds;
            string what = e.GetType().Name + ": " + e.Message;
            if (part.Said > 0f && what == part.Last && now - part.Said < HushSeconds) { part.Hushed++; return; }
            int hushed = part.Hushed;
            part.Hushed = 0;
            part.Last = what;
            part.Said = now;
            Journal.Log?.LogWarning("[frame] " + part.Name + " failed, the mod finished the rest" + (hushed > 0 ? " (same failure " + hushed + " more times since last report)" : "") + ": " + e);
        }
    }
}
