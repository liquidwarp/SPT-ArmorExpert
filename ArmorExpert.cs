using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.ActiveHeadphones;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Liquidwarp.ArmorExpert;

internal enum EArmorExtraAttributeId
{
    // Arbitrary values. EFT values are all positive, this avoids future collisons.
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
}

internal static class ArmorAttributes
{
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
        Func<float> @base = null, Func<string> tooltip = null, bool lessIsGood = false)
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

        item.Attributes.Add(Create(Settings.Deflection, EArmorExtraAttributeId.Deflection, "Deflection chance",
            () => new Deflection(armor.Template.RicochetVals).Summary,
            @base: () => armor.Template.RicochetVals.x,
            tooltip: () => new Deflection(armor.Template.RicochetVals).Details));

        item.Attributes.Add(Create(Settings.Penetration, EArmorExtraAttributeId.Penetration, "Penetrated at 50/100%",
            () => Penetration.Summary(armor),
            @base: () => Penetration.IsDestroyed(armor) ? 0f : Penetration.Current(armor).Half,
            tooltip: () => Tooltips.Penetration));

        item.Attributes.Add(Create(Settings.BluntThroughput, EArmorExtraAttributeId.BluntThroughput, "Blunt at pen",
            () => Blunt.Summary(armor),
            @base: () => armor.BluntThroughput,
            tooltip: () => Tooltips.BluntThroughput,
            lessIsGood: true));

        if (Blunt.IsRemovablePlate(armor))
        {
            item.Attributes.Add(Create(Settings.SoftBluntReduction, EArmorExtraAttributeId.SoftBluntReduction, "Soft blunt reduction",
                () => Format.Percent(Blunt.SoftArmorReduction),
                @base: () => Blunt.SoftArmorReduction,
                tooltip: () => Tooltips.SoftBluntReduction));
        }

        item.Attributes.Add(Create(Settings.EffectiveDurability, EArmorExtraAttributeId.EffectiveDurability, "Effective durability",
            () => Format.WithMax(Durability.EffectiveCurrent(armor), Durability.EffectiveMax(armor)),
            @base: () => Durability.EffectiveMax(armor),
            tooltip: () => Durability.Details(armor)));
    }

    public static void AddExtraAttributes(this ArmoredEquipment equipment)
    {
        if (!Hearing.IsShown(equipment))
            return;

        equipment.Attributes.Add(Create(Settings.SoundReduction, EArmorExtraAttributeId.SoundReduction, "Sound reduction",
            () => Hearing.Strength(equipment).ToString(),
            @base: () => (float)Hearing.Strength(equipment),
            tooltip: () => Hearing.Details(equipment),
            lessIsGood: true));
    }

    public static void AddExtraAttributes(this Headphones headphones)
    {
        HeadphonesTemplate template = headphones.Template;

        headphones.Attributes.Add(Create(Settings.SelfNoise, EArmorExtraAttributeId.SelfNoise, "Self noise",
            () => Format.Decibels(template.ClientPlayerCompressorSendLevel),
            @base: () => template.ClientPlayerCompressorSendLevel,
            tooltip: () => Tooltips.SelfNoise,
            lessIsGood: true));

        headphones.Attributes.Add(Create(Settings.AmbientNoise, EArmorExtraAttributeId.AmbientNoise, "Ambient noise",
            () => Format.Decibels(template.AmbientCompressorSendLevel),
            @base: () => template.AmbientCompressorSendLevel,
            tooltip: () => $"Ambient compressor send. Rain has a separate value of {Format.Decibels(template.PrecipitationVolume)}.",
            lessIsGood: true));

        headphones.Attributes.Add(Create(Settings.GunshotCompression, EArmorExtraAttributeId.GunshotCompression, "Gunshot compression",
            () => $"{template.GunsCompressorAttack:0.#} / {template.GunsCompressorRelease:0.#} ms",
            tooltip: () => "Attack / release. Shorter attack turns loud shots down faster. Shorter release restores volume sooner."
                + $"\nThreshold {Format.Decibels(template.GunsCompressorThreshold)} · Gain {Format.Decibels(template.GunsCompressorGain)}"));

        headphones.Attributes.Add(Create(Settings.Distortion, EArmorExtraAttributeId.Distortion, "Distortion",
            () => Format.Percent(template.Distortion),
            @base: () => template.Distortion,
            lessIsGood: true));

        headphones.Attributes.Add(Create(Settings.Tone, EArmorExtraAttributeId.Tone, "Tone",
            () => Tone.Summary(template),
            tooltip: () => Tone.Details(template)));
    }
}

internal static class Tone
{
    private const float FlatThreshold = 0.5f; // dB
    private const float CutThreshold = -2f; // dB
    private const float MinGain = 1e-5f; // -100 dB

    private static EQBand[] Bands(HeadphonesTemplate template) =>
        [template.GetEQBand1(), template.GetEQBand2(), template.GetEQBand3()];

    // The mixer's EQ gains are linear multipliers.
    private static float Decibels(EQBand band) => 20f * Mathf.Log10(Mathf.Max(band.Gain, MinGain));

    private static string Range(float frequency) => frequency switch
    {
        < 500f => "low",
        < 2000f => "mid",
        < 4500f => "upper-mid",
        _ => "treble",
    };

    // Named after the strongest cut if any, else the strongest boost.
    public static string Summary(HeadphonesTemplate template)
    {
        EQBand[] bands = Bands(template);
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (EQBand band in bands)
        {
            float decibels = Decibels(band);
            lowest = Mathf.Min(lowest, decibels);
            highest = Mathf.Max(highest, decibels);
        }

        bool cut = lowest <= CutThreshold;
        float peak = cut ? lowest : highest;
        if (!cut && peak < FlatThreshold)
            return "Flat";

        var ranges = new List<string>();
        foreach (EQBand band in bands)
        {
            string range = Range(band.Frequency);
            if (Mathf.Abs(Decibels(band) - peak) < 0.05f && !ranges.Contains(range))
                ranges.Add(range);
        }

        string joined = string.Join("/", ranges);
        return char.ToUpper(joined[0]) + joined.Substring(1) + (cut ? " cut" : " boost");
    }

    public static string Details(HeadphonesTemplate template)
    {
        var lines = new List<string> { $"Bass cut below {Format.Frequency(template.HighpassFreq)}" };
        foreach (EQBand band in Bands(template))
            lines.Add($"{Format.Frequency(band.Frequency)}: {Decibels(band):+0.0;-0.0;0.0} dB");
        return string.Join("\n", lines);
    }
}

internal readonly struct Deflection(Vector3 ricochet)
{
    // InverseLerp(90, minAngle, angle) is zero for equal endpoints and one above a threshold greater than 90°.
    private readonly float _grazingChance = ricochet.z > 90f ? ricochet.y : ricochet.x;
    private readonly float _thresholdChance = ricochet.z == 90f ? ricochet.x : ricochet.y;
    private readonly float _minAngle = ricochet.z;

    public bool Possible { get; } = ricochet.x > 0f && ricochet.z < 180f && (ricochet.z <= 90f || ricochet.y > 0f);

    public string Summary => Possible
        ? $"{Format.Percent(_thresholdChance)} → {Format.Percent(_grazingChance)} above {Format.Angle(_minAngle)}"
        : "None";

    // No tooltip when the armor never deflects.
    public string Details => Possible ? $"50% {Reach(0.5f)}, 75% {Reach(0.75f)}" : null;

    // The minimum angle is excluded. Chance can rise or fall toward the grazing value.
    private string Reach(float chance)
    {
        if (chance <= Math.Min(_thresholdChance, _grazingChance))
            return $"above {Format.Angle(_minAngle)}";
        bool falling = _grazingChance < _thresholdChance;
        if (falling ? chance >= _thresholdChance : chance > _grazingChance)
            return "never";
        float fraction = (chance - _thresholdChance) / (_grazingChance - _thresholdChance);
        float angle = _minAngle + fraction * (90f - _minAngle);
        return falling ? $"above {Format.Angle(_minAngle)} through {Format.Angle(angle)}" : $"from {Format.Angle(angle)}";
    }
}

internal readonly struct Penetration(float resistance)
{
    private const int Window = 15;
    private const float MinBlunt = 0.2f;
    private const float BluntSlope = 0.03f;

    private readonly float _resistance = resistance;

    public static Penetration Current(ArmorComponent armor) =>
        new(ShotSharedMethods.RealResistance(
            armor.Repairable.Durability, armor.Repairable.TemplateDurability, armor.ArmorClass, 0f).RealResistance);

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
    public int Full => (int)MathF.Ceiling(_resistance) + Window;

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

    public static bool IsDestroyed(ArmorComponent armor) => armor.Repairable.Durability <= 0f;

    // At current durability.
    public static string Summary(ArmorComponent armor)
    {
        if (IsDestroyed(armor))
            return "0 / 0";
        Penetration current = Current(armor);
        return $"{current.Half} / {current.Full}";
    }
}

internal static class Blunt
{
    public static float SoftArmorReduction => 1f - Singleton<GlobalConfiguration>.Instance.BluntDamageReduceFromSoftArmorMod;

    public static bool IsRemovablePlate(ArmorComponent armor) =>
        armor.Item.TryCast<ArmorPlate>() is { } plate && plate.TryCast<BuiltInInserts>() == null;

    public static string Summary(ArmorComponent armor)
    {
        if (Penetration.IsDestroyed(armor))
            return "None";
        float share = armor.BluntThroughput;
        Penetration current = Penetration.Current(armor);
        int low = current.BluntLow;
        return $"{Format.Percent(share * current.BluntFactor(low), sign: false)}-{Format.Percent(share)} at "
            + $"{low}-{current.BluntFull}";
    }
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
        armor.Repairable.Durability / Material(armor).Destructibility;

    public static float EffectiveMax(ArmorComponent armor) =>
        armor.Repairable.MaxDurability / Material(armor).Destructibility;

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
