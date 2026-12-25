using BepInEx.Configuration;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;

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

internal sealed class AttributeDisplay
{
    // Each setting describes one row. GetOrAdd can race, so only initialize the winning
    // entry's native delegates and boxed ID.
    private static readonly ConcurrentDictionary<ConfigEntry<bool>, Lazy<AttributeDisplay>> Displays = new();

    internal static Lazy<AttributeDisplay> For(ConfigEntry<bool> setting, EArmorExtraAttributeId id, string label) =>
        Displays.GetOrAdd(setting, static (entry, row) =>
            new Lazy<AttributeDisplay>(() => new AttributeDisplay(entry, row.Id, row.Label)), (Id: id, Label: label));

    internal Il2CppSystem.Enum Id { get; }
    internal Il2CppSystem.Func<string> Label { get; }
    internal Il2CppSystem.Func<EItemAttributeDisplayType> DisplayType { get; }

    private AttributeDisplay(ConfigEntry<bool> setting, EArmorExtraAttributeId id, string label)
    {
        Id = Il2CppSystem.Enum.ToObject(Il2CppType.Of<EItemAttributeId>(), (int)id).Cast<Il2CppSystem.Enum>();
        Label = (Func<string>)(() => label);
        DisplayType = VisibilityFor(setting);
    }

    internal static Func<EItemAttributeDisplayType> VisibilityFor(ConfigEntry<bool> setting) => () =>
        setting.Value ? EItemAttributeDisplayType.Compact : EItemAttributeDisplayType.Special;
}

internal static class ArmorAttributes
{
    // The first row of each group is always present, even when hidden in settings.
    internal struct PendingRows(bool armor, bool hearing, bool headphones)
    {
        internal bool Armor = armor;
        internal bool Hearing = hearing;
        internal bool Headphones = headphones;
        internal readonly bool Any => Armor || Hearing || Headphones;

        internal void Observe(EArmorExtraAttributeId id)
        {
            switch (id)
            {
                case EArmorExtraAttributeId.Deflection: Armor = false; break;
                case EArmorExtraAttributeId.SoundReduction: Hearing = false; break;
                case EArmorExtraAttributeId.SelfNoise: Headphones = false; break;
            }
        }
    }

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
        var display = AttributeDisplay.For(setting, id, displayName).Value;
        var attribute = new ItemAttribute(display.Id)
        {
            Name = Enum.GetName(id),
            DisplayNameFunc = display.Label,
            StringValue = value,
            DisplayType = display.DisplayType,
            LessIsGood = lessIsGood,
        };
        if (@base != null)
            attribute.Base = @base;
        if (tooltip != null)
            attribute.Tooltip = tooltip;
        return attribute;
    }

    internal static void EnsureAdded(Item? item)
    {
        if (item == null) return;

        var headphones = item.TryCast<Headphones>();
        var equipment = item.TryCast<ArmoredEquipment>();
        // Vests can have armor without deriving from ArmoredEquipment.
        var armor = equipment?.Armor ?? item.GetItemComponent<ArmorComponent>();
        var pending = new PendingRows(armor != null, equipment != null, headphones != null);
        if (!pending.Any) return;

        // The native rows survive replacement of the managed wrapper.
        foreach (var attribute in item.Attributes)
        {
            if (attribute?.Id is not { } boxed || !boxed.TryUnbox<EItemAttributeId>(out var id)) continue;
            pending.Observe((EArmorExtraAttributeId)id);
            if (!pending.Any) return;
        }

        if (pending.Armor) AddExtraAttributes(armor!);
        if (pending.Hearing) AddExtraAttributes(equipment!);
        if (pending.Headphones) AddExtraAttributes(headphones!);
    }

    private static void AddExtraAttributes(ArmorComponent armor)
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
            () => Current() is { } a ? Durability.Summary(a) : string.Empty,
            @base: () => Current() is { } a ? Durability.EffectiveMax(a) : 0f,
            tooltip: () => Current() is { } a ? Durability.Details(a) : null));
    }

    private static void AddExtraAttributes(ArmoredEquipment equipment)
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

    private static void AddExtraAttributes(Headphones headphones)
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
