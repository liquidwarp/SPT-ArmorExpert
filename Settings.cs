using BepInEx.Configuration;

namespace Liquidwarp.ArmorExpert;

internal static class Settings
{
    private const string StatsSection = "Inspect Stats";

    private static int _order = 1000;

    public static ConfigEntry<bool> Coverage { get; private set; }
    public static ConfigEntry<bool> Deflection { get; private set; }
    public static ConfigEntry<bool> Penetration { get; private set; }
    public static ConfigEntry<bool> BluntThroughput { get; private set; }
    public static ConfigEntry<bool> SoftBluntReduction { get; private set; }
    public static ConfigEntry<bool> EffectiveDurability { get; private set; }
    public static ConfigEntry<bool> SoundReduction { get; private set; }
    public static ConfigEntry<bool> SelfNoise { get; private set; }
    public static ConfigEntry<bool> AmbientNoise { get; private set; }
    public static ConfigEntry<bool> GunshotCompression { get; private set; }
    public static ConfigEntry<bool> Distortion { get; private set; }
    public static ConfigEntry<bool> Tone { get; private set; }

    public static void Init(ConfigFile config)
    {
        Coverage = BindStat(config, "Coverage", "A note when a fitted insert also covers the stomach.");
        Deflection = BindStat(config, "Deflection chance", "Armor deflection chance by impact angle.");
        Penetration = BindStat(config, "Penetrated at 50/100%",
            "Penetration needed for a 50% and a 100% chance to penetrate the armor at its current durability.",
            Tooltips.Penetration);
        BluntThroughput = BindStat(config, "Blunt at pen", "Blunt damage share and the penetration range it applies to.",
            Tooltips.BluntThroughput);
        SoftBluntReduction = BindStat(config, "Soft blunt reduction", "Blunt damage reduction of removable plates over soft armor.",
            Tooltips.SoftBluntReduction);
        EffectiveDurability = BindStat(config, "Effective durability", "Armor durability adjusted for material destructibility.");
        SoundReduction = BindStat(config, "Sound reduction", "Sound reduction of helmets and face covers.",
            Tooltips.SoundReduction);
        SelfNoise = BindStat(config, "Self noise", "Headset volume of the player's own sounds.", Tooltips.SelfNoise);
        AmbientNoise = BindStat(config, "Ambient noise", "Headset ambient compressor send and rain volume.");
        GunshotCompression = BindStat(config, "Gunshot compression", "Headset gunshot compressor attack and release times.");
        Distortion = BindStat(config, "Distortion", "Headset distortion.");
        Tone = BindStat(config, "Tone", "Headset equalizer profile.");
    }

    private static ConfigEntry<bool> BindStat(ConfigFile config, string key, string description, string tooltip = null) =>
        Bind(config, StatsSection, key, true,
            $"Show {char.ToLowerInvariant(description[0])}{description.Substring(1)}" + (tooltip != null ? $" {Sentence(tooltip)}" : ""));

    private static string Sentence(string text) => text.EndsWith(".") ? text : text + ".";

    private static ConfigEntry<T> Bind<T>(ConfigFile config, string section, string key, T defaultValue, string description) =>
        config.Bind(section, key, defaultValue,
            new ConfigDescription(description, null, new ConfigurationManagerAttributes { Order = _order-- }));
}
