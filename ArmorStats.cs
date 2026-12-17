using Comfort.Common;
using EFT;
using EFT.ActiveHeadphones;
using EFT.InventoryLogic;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Liquidwarp.ArmorExpert;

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

    public static string Summary(ArmorComponent armor)
    {
        var repairable = armor.Repairable;
        return FormatEffective(repairable.Durability, repairable.MaxDurability, Material(armor).Destructibility);
    }

    internal static string FormatEffective(float current, float max, float destructibility)
    {
        string currentText = Effective(current, destructibility).ToString("0");
        string maxText = Effective(max, destructibility).ToString("0");
        return currentText == maxText ? currentText : $"{currentText}({maxText})";
    }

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
}
