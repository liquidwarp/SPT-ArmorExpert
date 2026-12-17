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
            settings.EffectiveDurability.Value ? Format.WithMax(Durability.EffectiveCurrent(armor), Durability.EffectiveMax(armor)) : null,
            settings.Deflection.Value ? new Deflection(armor.Template.RicochetVals).Details ?? "None" : null,
            showPen ? pen.Details : null,
            showBlunt ? pen.BluntSummary(armor.BluntThroughput, showEndpoints: true) : null);
    }
}

internal class ArmorComponentPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ArmorComponent).GetConstructor(
            [typeof(Item), typeof(IArmorComponentTemplate), typeof(RepairableComponent), typeof(BuffComponent)]);

    [PatchPostfix]
    private static void PatchPostfix(ArmorComponent __instance) =>
        __instance.AddExtraAttributes();
}

internal class ArmoredEquipmentPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ArmoredEquipment).GetConstructor([typeof(string), typeof(ArmoredEquipmentTemplate)]);

    [PatchPostfix]
    private static void PatchPostfix(ArmoredEquipment __instance) =>
        __instance.AddExtraAttributes();
}

internal class HeadphonesPatch : ModulePatch
{
    // Both headset subclasses call Equipment directly. Their native constructor is shared with ArmBand.
    protected override MethodBase? GetTargetMethod() =>
        typeof(Equipment).GetConstructor([typeof(string), typeof(EquipmentTemplate)]);

    [PatchPostfix]
    private static void PatchPostfix(Equipment __instance) =>
        __instance.TryCast<Headphones>()?.AddExtraAttributes();
}
