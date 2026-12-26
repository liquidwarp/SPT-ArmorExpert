using BepInEx.Configuration;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
using System;
using System.Collections.Generic;
using System.Text;
using Ids = Liquidwarp.ArmorExpert.ArmorAttributeIds;

namespace Liquidwarp.ArmorExpert;

internal static class ArmorAttributeIds
{
    // Keep these IDs stable. They are registered on the native EItemAttributeId enum.
    public const EItemAttributeId Tone = (EItemAttributeId)(-7600);
    public const EItemAttributeId Distortion = (EItemAttributeId)(-7601);
    public const EItemAttributeId AmbientNoise = (EItemAttributeId)(-7602);
    public const EItemAttributeId SelfNoise = (EItemAttributeId)(-7603);
    public const EItemAttributeId SoundReduction = (EItemAttributeId)(-7604);
    public const EItemAttributeId EffectiveDurability = (EItemAttributeId)(-7605);
    public const EItemAttributeId SoftBluntReduction = (EItemAttributeId)(-7606);
    public const EItemAttributeId BluntThroughput = (EItemAttributeId)(-7607);
    public const EItemAttributeId Penetration = (EItemAttributeId)(-7608);
    public const EItemAttributeId Deflection = (EItemAttributeId)(-7609);
    public const EItemAttributeId GunshotCompression = (EItemAttributeId)(-7610);

    // The IL2CPP enum is extended at runtime. Managed Enum.GetName cannot see these entries.
    private static readonly Dictionary<EItemAttributeId, string> Names = new()
    {
        [Tone] = nameof(Tone),
        [Distortion] = nameof(Distortion),
        [AmbientNoise] = nameof(AmbientNoise),
        [SelfNoise] = nameof(SelfNoise),
        [SoundReduction] = nameof(SoundReduction),
        [EffectiveDurability] = nameof(EffectiveDurability),
        [SoftBluntReduction] = nameof(SoftBluntReduction),
        [BluntThroughput] = nameof(BluntThroughput),
        [Penetration] = nameof(Penetration),
        [Deflection] = nameof(Deflection),
        [GunshotCompression] = nameof(GunshotCompression)
    };

    internal static Dictionary<string, object> GetEnumValues()
    {
        var values = new Dictionary<string, object>(Names.Count);
        foreach (var (id, name) in Names)
            values.Add($"ArmorExpert_{name}", (int)id);
        return values;
    }

    internal static string GetName(EItemAttributeId id) => Names[id];

    internal static EItemAttributeId GetIconId(EItemAttributeId id) => id switch
    {
        Deflection => EItemAttributeId.Ricochet,
        Penetration => EItemAttributeId.AmmoPenetrationPower,
        BluntThroughput or SoftBluntReduction => EItemAttributeId.MaxAmmoDamage,
        EffectiveDurability => EItemAttributeId.ArmorMaterial,
        SoundReduction or SelfNoise or AmbientNoise
            or GunshotCompression or Distortion or Tone
            => EItemAttributeId.Loudness,
        _ => EItemAttributeId.Undefined,
    };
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
    // Only inspection and comparison on the Unity thread create these displays.
    private static readonly Dictionary<ConfigEntry<bool>, AttributeDisplay> Displays = new();

    internal static AttributeDisplay For(ConfigEntry<bool> setting, EItemAttributeId id, string label)
    {
        if (!Displays.TryGetValue(setting, out var display))
        {
            display = new AttributeDisplay(setting, id, label);
            Displays.Add(setting, display);
        }
        return display;
    }

    internal Il2CppSystem.Enum Id { get; }
    internal Il2CppSystem.Func<string> Label { get; }
    internal Il2CppSystem.Func<EItemAttributeDisplayType> DisplayType { get; }

    private AttributeDisplay(ConfigEntry<bool> setting, EItemAttributeId id, string label)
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
    internal struct PendingGroups(bool armor, bool hearing, bool headphones)
    {
        internal bool Armor = armor;
        internal bool Hearing = hearing;
        internal bool Headphones = headphones;
        internal readonly bool Any => Armor || Hearing || Headphones;

        internal void Observe(EItemAttributeId id)
        {
            switch (id)
            {
                case Ids.Deflection: Armor = false; break;
                case Ids.SoundReduction: Hearing = false; break;
                case Ids.SelfNoise: Headphones = false; break;
            }
        }
    }

    private static ItemAttribute Create(ConfigEntry<bool> setting, EItemAttributeId id, string displayName, Func<string> value,
        Func<float>? @base = null, Func<string?>? tooltip = null, bool lessIsGood = false)
    {
        var display = AttributeDisplay.For(setting, id, displayName);
        var attribute = new ItemAttribute(display.Id)
        {
            Name = Ids.GetName(id),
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
        var pending = new PendingGroups(armor != null, equipment != null, headphones != null);
        if (!pending.Any) return;

        // The native rows survive replacement of the managed wrapper.
        var attributes = item.Attributes;
        int count = attributes.Count;
        for (int i = 0; i < count; i++)
        {
            if (attributes[i]?.Id is not { } boxed || !boxed.TryUnbox<EItemAttributeId>(out var id)) continue;
            pending.Observe(id);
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

        item.Attributes.Add(Create(settings.Deflection, Ids.Deflection, "Deflection chance",
            () => Current() is { } a ? new Deflection(a.Template.RicochetVals).Summary : string.Empty,
            @base: () => Current() is { } a ? a.Template.RicochetVals.x : 0f,
            tooltip: () => Current() is { } a ? new Deflection(a.Template.RicochetVals).Details : null));

        item.Attributes.Add(Create(settings.Penetration, Ids.Penetration, "Penetrated at 50/100%",
            () => Current() is { } a ? Penetration.Current(a).Summary : string.Empty,
            @base: () => Current() is { } a ? Penetration.Current(a).Half : 0f,
            tooltip: () => Tooltips.Penetration));

        item.Attributes.Add(Create(settings.BluntThroughput, Ids.BluntThroughput, "Blunt at pen",
            () => Current() is { } a ? Penetration.Current(a).BluntSummary(a.BluntThroughput) : string.Empty,
            @base: () => Current() is { } a ? a.BluntThroughput : 0f,
            tooltip: () => Tooltips.BluntThroughput,
            lessIsGood: true));

        if (Blunt.IsRemovablePlate(armor))
        {
            item.Attributes.Add(Create(settings.SoftBluntReduction, Ids.SoftBluntReduction, "Soft blunt reduction",
                () => Format.Percent(Blunt.SoftArmorReduction),
                @base: () => Blunt.SoftArmorReduction,
                tooltip: () => Tooltips.SoftBluntReduction));
        }

        item.Attributes.Add(Create(settings.EffectiveDurability, Ids.EffectiveDurability, "Effective durability",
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
        equipment.Attributes.Add(Create(settings.SoundReduction, Ids.SoundReduction, "Sound reduction",
            () => Current() is { } gear ? Hearing.Strength(gear).ToString() : string.Empty,
            @base: () => Current() is { } gear ? (float)Hearing.Strength(gear) : 0f,
            tooltip: () => Current() is { } gear ? Hearing.Details(gear) : null,
            lessIsGood: true));
    }

    private static void AddExtraAttributes(Headphones headphones)
    {
        var settings = Settings.Current;
        var values = HeadsetReadouts.For(headphones.Template);
        var attributes = headphones.Attributes;

        attributes.Add(Create(settings.SelfNoise, Ids.SelfNoise, "Self noise",
            values.SelfNoiseText, values.SelfNoise,
            tooltip: () => Tooltips.SelfNoise,
            lessIsGood: true));

        attributes.Add(Create(settings.AmbientNoise, Ids.AmbientNoise, "Ambient noise",
            values.AmbientNoiseText, values.AmbientNoise, values.AmbientNoiseTooltip, lessIsGood: true));

        attributes.Add(Create(settings.GunshotCompression, Ids.GunshotCompression, "Gunshot compression",
            values.Compression, tooltip: values.CompressionTooltip));

        attributes.Add(Create(settings.Distortion, Ids.Distortion, "Distortion",
            values.DistortionText, values.Distortion, lessIsGood: true));

        attributes.Add(Create(settings.Tone, Ids.Tone, "Tone",
            values.ToneText, tooltip: values.ToneTooltip));
    }
}
