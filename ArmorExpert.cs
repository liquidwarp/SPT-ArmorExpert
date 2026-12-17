using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.ActiveHeadphones;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Liquidwarp.ArmorExpert;

internal enum EArmorExtraAttributeId
{
    // Keep these IDs stable. They are also registered on EFT's EItemAttributeId.
    GunshotCompression = -7610,
    Deflection = -7609,
    Penetration = -7608,
    BluntThroughput = -7607,
    SoftBluntReduction = -7606,
    EffectiveDurability = -7605,
    SoundReduction = -7604,
    SelfNoise = -7603,
    AmbientNoise = 7602,
    Distortion = 7601,
    Tone = -7600
}

internal static class Tooltips
{
    public const string Penetration = "Penetration needed at impact for a 50% or 100% chance to pierce this layer if the shot doesn't deflect. Bullets lose penetration over distance.";
    public const string BluntThroughput = "Share of a blocked shot's damage that gets through as blunt damage, before any reduction from soft armor.";
    public const string SoftBluntReduction = "Reduces blunt damage when this plate is in a slot with soft armor backing.";
    public const string SoundReduction = "Only applies when no headset is worn. Can depend on attachments.";
    public const string SelfNoise = "Player sounds: steps, rustle, etc";

    internal static string AddStomachNote(string tooltip, IEnumerable<EBodyPartColliderType> colliders)
    {
        bool stomach = false, otherZone = false;
        foreach (var collider in colliders)
        {
            if (collider == EBodyPartColliderType.RibcageLow)
                stomach = true;
            else if (collider != EBodyPartColliderType.None)
                otherZone = true;

            if (stomach && otherZone)
            {
                // EFT can add a lock or error message after the durability line.
                int end = tooltip.AsSpan().IndexOfAny('\r', '\n');
                return tooltip.Insert(end < 0 ? tooltip.Length : end, Environment.NewLine + "Also covers stomach");
            }
        }
        return tooltip;
    }

    internal static string AppendInsertStats(string tooltip, string? durability, string? deflection, string? penetration, string? blunt)
    {
        if (durability == null && deflection == null && penetration == null && blunt == null)
            return tooltip;

        var text = new StringBuilder(tooltip).AppendLine();
        Append("Effective durability", durability);
        Append("Deflection chance", deflection);
        Append("Chance to pierce", penetration);
        Append("Blunt damage on block", blunt);
        return text.ToString();

        void Append(string label, string? value)
        {
            if (value != null)
                text.AppendLine().Append("<b>").Append(label).Append("</b>  ").Append(value);
        }
    }
}

internal static class ArmorAttributes
{
    internal static Dictionary<string, object> GetEnumValues()
    {
        var values = new Dictionary<string, object>();
        foreach (var id in Enum.GetValues<EArmorExtraAttributeId>())
            values.Add($"ArmorExpert_{id}", (int)id);
        return values;
    }

    public static EItemAttributeId GetIconId(EArmorExtraAttributeId id) => id switch
    {
        EArmorExtraAttributeId.Deflection => EItemAttributeId.Ricochet,
        EArmorExtraAttributeId.Penetration => EItemAttributeId.AmmoPenetrationPower,
        EArmorExtraAttributeId.BluntThroughput or EArmorExtraAttributeId.SoftBluntReduction => EItemAttributeId.MaxAmmoDamage,
        EArmorExtraAttributeId.EffectiveDurability => EItemAttributeId.ArmorMaterial,
        EArmorExtraAttributeId.SoundReduction or EArmorExtraAttributeId.SelfNoise or EArmorExtraAttributeId.AmbientNoise
            or EArmorExtraAttributeId.GunshotCompression or EArmorExtraAttributeId.Distortion or EArmorExtraAttributeId.Tone
            => EItemAttributeId.Loudness,
        _ => EItemAttributeId.Undefined,
    };

    private static ItemAttribute Create(ConfigEntry<bool> setting, EArmorExtraAttributeId id, string displayName, Func<string> value,
        Func<float>? @base = null, Func<string?>? tooltip = null, bool lessIsGood = false)
    {
        var boxedId = Il2CppSystem.Enum.ToObject(Il2CppType.Of<EItemAttributeId>(), (int)id).Cast<Il2CppSystem.Enum>();
        var attribute = new ItemAttribute(boxedId)
        {
            Name = Enum.GetName(id),
            DisplayNameFunc = (Func<string>)(() => displayName),
            StringValue = value,
            DisplayType = (Func<EItemAttributeDisplayType>)(() =>
                setting.Value ? EItemAttributeDisplayType.Compact : EItemAttributeDisplayType.Special),
            LessIsGood = lessIsGood,
        };
        if (@base != null)
            attribute.Base = @base;
        if (tooltip != null)
            attribute.Tooltip = tooltip;
        return attribute;
    }

    public static void AddExtraAttributes(this ArmorComponent armor)
    {
        Item item = armor.Item;
        var settings = Settings.Current;
        // The item owns these delegates. A strong wrapper captured here would keep it alive
        // across both collectors. Resolve the native target afresh for each inspection.
        var owner = new Il2CppSystem.WeakReference(armor);
        ArmorComponent? Current() => owner.Target?.TryCast<ArmorComponent>();

        item.Attributes.Add(Create(settings.Deflection, EArmorExtraAttributeId.Deflection, "Deflection chance",
            () => Current() is { } a ? new Deflection(a.Template.RicochetVals).Summary : string.Empty,
            @base: () => Current() is { } a ? a.Template.RicochetVals.x : 0f,
            tooltip: () => Current() is { } a ? new Deflection(a.Template.RicochetVals).Details : null));

        item.Attributes.Add(Create(settings.Penetration, EArmorExtraAttributeId.Penetration, "Penetrated at 50/100%",
            () => Current() is { } a ? Penetration.Current(a).Summary : string.Empty,
            @base: () => Current() is { } a ? Penetration.Current(a).Half : 0f,
            tooltip: () => Tooltips.Penetration));

        item.Attributes.Add(Create(settings.BluntThroughput, EArmorExtraAttributeId.BluntThroughput, "Blunt at pen",
            () => Current() is { } a ? Penetration.Current(a).BluntSummary(a.BluntThroughput) : string.Empty,
            @base: () => Current() is { } a ? a.BluntThroughput : 0f,
            tooltip: () => Tooltips.BluntThroughput,
            lessIsGood: true));

        if (Blunt.IsRemovablePlate(armor))
        {
            item.Attributes.Add(Create(settings.SoftBluntReduction, EArmorExtraAttributeId.SoftBluntReduction, "Soft blunt reduction",
                () => Format.Percent(Blunt.SoftArmorReduction),
                @base: () => Blunt.SoftArmorReduction,
                tooltip: () => Tooltips.SoftBluntReduction));
        }

        item.Attributes.Add(Create(settings.EffectiveDurability, EArmorExtraAttributeId.EffectiveDurability, "Effective durability",
            () => Current() is { } a ? Format.WithMax(Durability.EffectiveCurrent(a), Durability.EffectiveMax(a)) : string.Empty,
            @base: () => Current() is { } a ? Durability.EffectiveMax(a) : 0f,
            tooltip: () => Current() is { } a ? Durability.Details(a) : null));
    }

    public static void AddExtraAttributes(this ArmoredEquipment equipment)
    {
        if (!Hearing.IsShown(equipment))
            return;

        var settings = Settings.Current;
        var owner = new Il2CppSystem.WeakReference(equipment);
        ArmoredEquipment? Current() => owner.Target?.TryCast<ArmoredEquipment>();
        equipment.Attributes.Add(Create(settings.SoundReduction, EArmorExtraAttributeId.SoundReduction, "Sound reduction",
            () => Current() is { } gear ? Hearing.Strength(gear).ToString() : string.Empty,
            @base: () => Current() is { } gear ? (float)Hearing.Strength(gear) : 0f,
            tooltip: () => Current() is { } gear ? Hearing.Details(gear) : null,
            lessIsGood: true));
    }

    public static void AddExtraAttributes(this Headphones headphones)
    {
        var settings = Settings.Current;
        HeadphonesTemplate template = headphones.Template;

        headphones.Attributes.Add(Create(settings.SelfNoise, EArmorExtraAttributeId.SelfNoise, "Self noise",
            () => Format.Decibels(template.ClientPlayerCompressorSendLevel),
            @base: () => template.ClientPlayerCompressorSendLevel,
            tooltip: () => Tooltips.SelfNoise,
            lessIsGood: true));

        headphones.Attributes.Add(Create(settings.AmbientNoise, EArmorExtraAttributeId.AmbientNoise, "Ambient noise",
            () => Format.Decibels(template.AmbientCompressorSendLevel),
            @base: () => template.AmbientCompressorSendLevel,
            tooltip: () => $"Ambient compressor send. Rain has a separate value of {Format.Decibels(template.PrecipitationVolume)}.",
            lessIsGood: true));

        headphones.Attributes.Add(Create(settings.GunshotCompression, EArmorExtraAttributeId.GunshotCompression, "Gunshot compression",
            () => $"{template.GunsCompressorAttack:0.#} / {template.GunsCompressorRelease:0.#} ms",
            tooltip: () => "Attack / release. Shorter attack turns loud shots down faster. Shorter release restores volume sooner."
                + $"\nThreshold {Format.Decibels(template.GunsCompressorThreshold)} · Gain {Format.Decibels(template.GunsCompressorGain)}"));

        headphones.Attributes.Add(Create(settings.Distortion, EArmorExtraAttributeId.Distortion, "Distortion",
            () => Format.Percent(template.Distortion),
            @base: () => template.Distortion,
            lessIsGood: true));

        headphones.Attributes.Add(Create(settings.Tone, EArmorExtraAttributeId.Tone, "Tone",
            () => Tone.Summary(template),
            tooltip: () => Tone.Details(template)));
    }
}

internal static class Tone
{
    private const float FlatThreshold = 0.5f; // dB
    private const float CutThreshold = -2f; // dB
    private const float MinGain = 1e-5f; // -100 dB

    private static (float Frequency, float Decibels)[] Bands(HeadphonesTemplate template)
    {
        // The mixer's EQ gains are linear multipliers.
        static (float, float) Read(EQBand band) => (band.Frequency, 20f * Mathf.Log10(Mathf.Max(band.Gain, MinGain)));
        return [Read(template.GetEQBand1()), Read(template.GetEQBand2()), Read(template.GetEQBand3())];
    }

    private static string Range(float frequency) => frequency switch
    {
        < 500f => "low",
        < 2000f => "mid",
        < 4500f => "upper-mid",
        _ => "treble",
    };

    // Named after the strongest cut if any, else the strongest boost.
    public static string Summary(HeadphonesTemplate template) => DescribeBands(Bands(template));

    internal static string DescribeBands(ReadOnlySpan<(float Frequency, float Decibels)> bands)
    {
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (var band in bands)
        {
            lowest = Math.Min(lowest, band.Decibels);
            highest = Math.Max(highest, band.Decibels);
        }

        bool cut = lowest <= CutThreshold;
        float peak = cut ? lowest : highest;
        if (!cut && peak < FlatThreshold)
            return "Flat";

        var ranges = new List<string>();
        foreach (var band in bands)
        {
            string range = Range(band.Frequency);
            if (Math.Abs(band.Decibels - peak) < 0.05f && !ranges.Contains(range))
                ranges.Add(range);
        }

        string joined = string.Join("/", ranges);
        return char.ToUpper(joined[0]) + joined.Substring(1) + (cut ? " cut" : " boost");
    }

    public static string Details(HeadphonesTemplate template)
    {
        var lines = new List<string> { $"Bass cut below {Format.Frequency(template.HighpassFreq)}" };
        foreach (var band in Bands(template))
            lines.Add($"{Format.Frequency(band.Frequency)}: {band.Decibels:+0.0;-0.0;0.0} dB");
        return string.Join("\n", lines);
    }
}

internal readonly struct Deflection(float grazing, float threshold, float minAngle)
{
    public Deflection(Vector3 ricochet) : this(ricochet.x, ricochet.y, ricochet.z) { }

    // InverseLerp(90, minAngle, angle) is zero for equal endpoints and one above a threshold greater than 90°.
    private readonly float _grazingChance = minAngle > 90f ? threshold : grazing;
    private readonly float _thresholdChance = minAngle == 90f ? grazing : threshold;
    private readonly float _minAngle = minAngle;

    public bool Possible { get; } = grazing > 0f && minAngle < 180f && (minAngle <= 90f || threshold > 0f);

    public string Summary => Possible
        ? $"{Format.Percent(_thresholdChance)} → {Format.Percent(_grazingChance)} above {Format.Angle(_minAngle)}"
        : "None";

    public string? Details
    {
        get
        {
            if (!Possible)
                return null;
            string angle = Format.Angle(_minAngle);
            if (_thresholdChance == _grazingChance)
                return $"{Format.Percent(_grazingChance)} above {angle} from head-on";

            return $"~{Format.Percent(_thresholdChance)} at {angle} → {Format.Percent(_grazingChance)} at 90°+ (graze)";
        }
    }
}

internal readonly struct Penetration(float resistance)
{
    private const int Window = 15;
    private const float MinBlunt = 0.2f;
    private const float BluntSlope = 0.03f;

    private readonly float _resistance = resistance;
    // A default value represents destroyed armor. An intact layer can also have zero resistance.
    private readonly bool _intact = true;

    public static Penetration Current(ArmorComponent armor)
    {
        var repairable = armor.Repairable;
        float durability = repairable.Durability;
        return durability <= 0f ? default : new(ShotSharedMethods.RealResistance(
            durability, repairable.TemplateDurability, armor.ArmorClass, 0f).RealResistance);
    }

    public int Half
    {
        get
        {
            // The 50% crossing is at R - 3.81966…, so the first whole power is floor(R) - 3 or its successor.
            // Test the candidate in the game's order of operations to preserve its float rounding at the boundary.
            int power = Math.Max(0, (int)MathF.Floor(_resistance) - 3);
            float delta = (_resistance - power) - Window;
            return delta * delta * 0.4f >= 50f ? power : power + 1;
        }
    }

    // The game compares power - 15 against R. Adding 15 in float can round R down across a whole power.
    public int Full => _intact ? (int)MathF.Ceiling(_resistance) + Window : 0;

    // Blunt damage share is scaled by clamp(1 - 0.03 * (R - pen), 0.2, 1).
    public int BluntFull
    {
        get
        {
            int power = (int)MathF.Floor(_resistance);
            return BluntFactor(power) >= 1f ? power : power + 1;
        }
    }

    // Last whole power on the minimum plateau, or zero if even a zero-power hit exceeds it.
    public int BluntLow
    {
        get
        {
            int power = Math.Max(0, (int)MathF.Round(_resistance - (1f - MinBlunt) / BluntSlope));
            return power == 0 || BluntFactor(power) <= MinBlunt ? power : power - 1;
        }
    }

    public float BluntFactor(int power) => Math.Clamp(1f - BluntSlope * (_resistance - power), MinBlunt, 1f);

    public string Summary => _intact ? $"{Half} / {Full}" : "0 / 0";

    public string Details => $"50% at {Half} pen → 100% at {Full} pen";

    public string BluntSummary(float share, bool showEndpoints = false)
    {
        if (!_intact)
            return "None";
        int low = BluntLow;
        string lowShare = Format.Percent(share * BluntFactor(low), sign: showEndpoints);
        return showEndpoints
            ? $"{lowShare} at {low} pen → {Format.Percent(share)} at {BluntFull} pen"
            : $"{lowShare}-{Format.Percent(share)} at {low}-{BluntFull}";
    }
}

internal static class Blunt
{
    public static float SoftArmorReduction => 1f - Singleton<GlobalConfiguration>.Instance.BluntDamageReduceFromSoftArmorMod;

    public static bool IsRemovablePlate(ArmorComponent armor) =>
        armor.Item.TryCast<ArmorPlate>() is { } plate && plate.TryCast<BuiltInInserts>() == null;
}

internal static class Hearing
{
    public static bool IsShown(ArmoredEquipment equipment) =>
        IsArmoredHeadGear(equipment) || Strength(equipment) != EDeafStrength.None;

    private static bool IsArmoredHeadGear(ArmoredEquipment equipment) =>
        (equipment.TryCast<Headwear>() != null || equipment.TryCast<FaceCover>() != null)
        && (equipment.Armor != null || HasArmorSlot(equipment));

    private static bool HasArmorSlot(ArmoredEquipment equipment)
    {
        foreach (Slot slot in equipment.Slots)
        {
            if (slot.TryCast<ArmorSlot>() != null)
                return true;
        }
        return false;
    }

    public static EDeafStrength Strength(ArmoredEquipment equipment)
    {
        EDeafStrength strength = equipment._template.DeafStrength;
        foreach (CompositeArmorComponent component in equipment.GetItemComponentsInChildren<CompositeArmorComponent>())
        {
            if (component.Deaf > strength)
                strength = component.Deaf;
        }
        return strength;
    }

    public static string Details(ArmoredEquipment equipment)
    {
        var lines = new List<string> { Tooltips.SoundReduction };
        if (equipment.TryCast<FaceCover>() != null)
            lines.Add("Only applies if the helmet doesn't reduce sound.");

        List<string> sources = Sources(equipment);
        if (sources.Count > 0)
            lines.Add("From: " + string.Join(", ", sources));

        return string.Join("\n", lines);
    }

    // Attachments responsible for the strength, when the item itself isn't.
    private static List<string> Sources(ArmoredEquipment equipment)
    {
        var sources = new List<string>();
        EDeafStrength strength = Strength(equipment);
        if (strength == equipment._template.DeafStrength)
            return sources;

        foreach (CompositeArmorComponent component in equipment.GetItemComponentsInChildren<CompositeArmorComponent>())
        {
            if (component.Deaf != strength || component.Item == equipment)
                continue;
            string name = component.Item.ShortName.Localized();
            if (!sources.Contains(name))
                sources.Add(name);
        }
        return sources;
    }
}

internal static class Durability
{
    private static GlobalConfiguration.ArmorMaterialValues Material(ArmorComponent armor) =>
        Singleton<GlobalConfiguration>.Instance.ArmorMaterials[armor.Template.ArmorMaterial];

    public static float EffectiveCurrent(ArmorComponent armor) =>
        Effective(armor.Repairable.Durability, Material(armor).Destructibility);

    public static float EffectiveMax(ArmorComponent armor) =>
        Effective(armor.Repairable.MaxDurability, Material(armor).Destructibility);

    internal static float Effective(float durability, float destructibility) => durability / destructibility;

    public static string Details(ArmorComponent armor) =>
        $"Repair degradation: {Range(armor.Repairable.RepairDegradation)}"
        + $"\nWith repair kit: {Range(armor.Repairable.RepairKitDegradation)}";

    private static string Range(Vector2 minMax) => $"{Format.Percent(minMax.x)}-{Format.Percent(minMax.y)}";
}

internal static class Format
{
    public static string Percent(float fraction, bool sign = true) =>
        (fraction * 100f).ToString("0.#") + (sign ? "%" : "");

    public static string Angle(float degrees) => degrees.ToString("0.#") + "°";

    public static string Decibels(float decibels) => decibels.ToString("0.#") + " dB";

    public static string Frequency(float hertz) =>
        hertz < 1000f ? hertz.ToString("0") + " Hz" : (hertz / 1000f).ToString("0.#") + " kHz";

    public static string WithMax(float current, float max)
    {
        string currentText = current.ToString("0"), maxText = max.ToString("0");
        return currentText == maxText ? currentText : $"{currentText}({maxText})";
    }
}
