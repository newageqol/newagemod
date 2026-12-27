using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAge2D;

[HarmonyPatch]
internal static class TopBars
{

    private static BaseIndicators _watched;
    private static TopPanelView[] _panels;
    private static float _panelsAt;

    internal static void Tick()
    {
        var me = Plugin.FlashFight ? Fighters.Combat()?.MyCharacter : null;
        BaseIndicators indicators = me != null && me.Initialized ? me.Indicators : null;
        if (ReferenceEquals(indicators, _watched)) return;
        if (_watched != null) _watched.IndicatorsChangedEvent -= Poke;
        _watched = indicators;
        if (_watched != null) _watched.IndicatorsChangedEvent += Poke;
        Poke();
    }

    private static void Poke()
    {
        try
        {
            if (_panels == null || Time.unscaledTime - _panelsAt > 5f)
            {
                _panels = UnityEngine.Object.FindObjectsOfType<TopPanelView>();
                _panelsAt = Time.unscaledTime;
            }
            foreach (var panel in _panels)
                if (panel != null) panel.OnIndicatorsChanged();
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[panel] " + ex.Message);
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(TopPanelView), nameof(TopPanelView.OnIndicatorsChanged))]
    private static bool FromCombat(TopPanelView __instance)
    {
        if (!Plugin.FlashFight || __instance == null) return true;
        var me = Fighters.Combat()?.MyCharacter;
        if (me == null || !me.Initialized || me.Indicators == null) return true;
        try
        {
            var indicators = me.Indicators;
            __instance.Life?.SetProgress(indicators.MaxLife, indicators.CurrentLife);
            __instance.Mana?.SetProgress(indicators.MaxMana, indicators.CurrentMana);
            __instance.Stamina?.SetProgress(indicators.MaxStamina, indicators.CurrentStamina);
            if (__instance.LifeText is Text life) life.text = indicators.CurrentLife + " / " + indicators.MaxLife;
            if (__instance.ManaText is Text mana) mana.text = indicators.CurrentMana + " / " + indicators.MaxMana;
            if (__instance.StaminaText is Text stamina) stamina.text = indicators.CurrentStamina + " / " + indicators.MaxStamina;
            if (TopPanelView.ChargesIndicatorPositions is float[] positions && positions.Length > 0)
            {
                int bounded = Mathf.Clamp(indicators.CurrentExpower, 0, positions.Length - 1);
                if (__instance.ExpowerImage is Image fill) fill.fillAmount = positions[bounded];
                var back = __instance.ChargesTextBackground;
                if (back != null) back.SetActive(bounded > 0);
                if (bounded > 0 && __instance.ChargesText is Text charges) charges.text = indicators.CurrentExpower.ToString();
            }
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[panel] combat values: " + ex.Message);
            return true;
        }
    }
}
