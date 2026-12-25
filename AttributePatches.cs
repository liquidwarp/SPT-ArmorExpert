using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.ArmorExpert;

internal class CompactCharacteristicPanelPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(CompactCharacteristicPanel).GetMethod(nameof(CompactCharacteristicPanel.Show), BindingFlags.Public | BindingFlags.Instance,
            [typeof(ItemAttribute), typeof(SimpleTooltip), typeof(bool), typeof(int)]);

    [PatchPrefix]
    private static void PatchPrefix(ItemAttribute? itemAttribute)
    {
        // Patching GetAttributeIcon directly would rebox its native Enum parameter.
        if (itemAttribute?.Id is not { } boxed || !boxed.TryUnbox<EItemAttributeId>(out var id))
            return;

        var iconId = ArmorAttributes.GetIconId((EArmorExtraAttributeId)id);
        if (iconId == EItemAttributeId.Undefined)
            return;

        var sprites = EFTHardSettings.Instance.StaticIcons.ItemAttributeSprites;
        if (!sprites.ContainsKey(id) && sprites.TryGetValue(iconId, out var sprite))
            sprites.Add(id, sprite);
    }
}

internal class FittedArmorTooltipPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ArmorPlatesFormatter).GetMethod(nameof(ArmorPlatesFormatter.FormatArmorPlateTooltip),
            [typeof(ArmorPlate), typeof(ArmorSlot), typeof(string)]);

    [PatchPostfix]
    private static void PatchPostfix(ArmorPlate armorPlate, ArmorSlot armorSlot, ref string __result)
    {
        if (!armorSlot.Locked || armorPlate.TryCast<BuiltInInserts>() == null)
            return;

        var armor = armorPlate.Armor;
        var settings = Settings.Current;
        if (settings.Coverage.Value)
            __result = Tooltips.AddStomachNote(__result, armor.ArmorColliders);

        bool showPen = settings.Penetration.Value;
        bool showBlunt = settings.BluntThroughput.Value;
        var pen = showPen || showBlunt ? Penetration.Current(armor) : default;
        __result = Tooltips.AppendInsertStats(__result,
            settings.EffectiveDurability.Value ? Durability.Summary(armor) : null,
            settings.Deflection.Value ? new Deflection(armor.Template.RicochetVals).Details ?? "None" : null,
            showPen ? pen.Details : null,
            showBlunt ? pen.BluntSummary(armor.BluntThroughput, showEndpoints: true) : null);
    }
}

// The compact panel receives individual rows after EFT has already filtered the list.
internal class InspectAttributesPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ItemSpecificationPanel).GetMethod(nameof(ItemSpecificationPanel.RecreateAttributeBars), []);

    [PatchPrefix]
    private static void PatchPrefix(ItemSpecificationPanel __instance) =>
        ArmorAttributes.EnsureAdded(__instance._item);
}

internal class CompareAttributesPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ItemSpecificationPanel).GetMethod(nameof(ItemSpecificationPanel.SyncCompareAttributes), [typeof(Item)]);

    [PatchPrefix]
    private static void PatchPrefix(Item? compareItem) =>
        ArmorAttributes.EnsureAdded(compareItem);
}

internal class CharacteristicsPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(CharacteristicsPanel).GetMethod(nameof(CharacteristicsPanel.Show), [typeof(Item), typeof(Item)]);

    [PatchPrefix]
    private static void PatchPrefix(Item? item, Item? compareItem)
    {
        ArmorAttributes.EnsureAdded(item);
        ArmorAttributes.EnsureAdded(compareItem);
    }
}
