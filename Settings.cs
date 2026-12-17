using BepInEx.Configuration;

namespace Liquidwarp.ArmorExpert;

internal sealed class Settings
{
    private const string StatsSection = "Inspect Stats";

    // Plugin.Load initializes all entries before enabling any patches.
    public static Settings Current { get; private set; } = null!;
    public static void Init(ConfigFile config) => Current = new(config);

    public ConfigEntry<bool> Coverage { get; }
    public ConfigEntry<bool> Deflection { get; }
    public ConfigEntry<bool> Penetration { get; }
    public ConfigEntry<bool> BluntThroughput { get; }
    public ConfigEntry<bool> SoftBluntReduction { get; }
    public ConfigEntry<bool> EffectiveDurability { get; }
    public ConfigEntry<bool> SoundReduction { get; }
    public ConfigEntry<bool> SelfNoise { get; }
    public ConfigEntry<bool> AmbientNoise { get; }
    public ConfigEntry<bool> GunshotCompression { get; }
    public ConfigEntry<bool> Distortion { get; }
    public ConfigEntry<bool> Tone { get; }

    private Settings(ConfigFile config)
    {
        int order = 1000;
        ConfigEntry<bool> BindStat(string key, string description) =>
            config.Bind(StatsSection, key, true,
                new ConfigDescription(description, null, new ConfigurationManagerAttributes { Order = order-- }));

        Coverage = BindStat("Coverage", "Show a note when a fitted insert also covers the stomach.");
        Deflection = BindStat("Deflection chance", "Show armor deflection chance by impact angle.");
        Penetration = BindStat("Penetrated at 50/100%",
            $"Show penetration needed for a 50% and a 100% chance to penetrate the armor at its current durability. {Tooltips.Penetration}");
        BluntThroughput = BindStat("Blunt at pen",
            $"Show blunt damage share and the penetration range it applies to. {Tooltips.BluntThroughput}");
        SoftBluntReduction = BindStat("Soft blunt reduction",
            $"Show blunt damage reduction of removable plates over soft armor. {Tooltips.SoftBluntReduction}");
        EffectiveDurability = BindStat("Effective durability", "Show armor durability adjusted for material destructibility.");
        SoundReduction = BindStat("Sound reduction",
            $"Show sound reduction of helmets and face covers. {Tooltips.SoundReduction}");
        SelfNoise = BindStat("Self noise", $"Show headset volume of the player's own sounds. {Tooltips.SelfNoise}.");
        AmbientNoise = BindStat("Ambient noise", "Show headset ambient compressor send and rain volume.");
        GunshotCompression = BindStat("Gunshot compression", "Show headset gunshot compressor attack and release times.");
        Distortion = BindStat("Distortion", "Show headset distortion.");
        Tone = BindStat("Tone", "Show headset equalizer profile.");
    }
}
