using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.ArmorExpert;

internal class CompactCharacteristicPanelPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(CompactCharacteristicPanel).GetMethod(nameof(CompactCharacteristicPanel.Show), BindingFlags.Public | BindingFlags.Instance);

    [PatchPrefix]
    private static void PatchPrefix(ItemAttribute itemAttribute)
    {
        // Patching GetAttributeIcon directly would rebox its native Enum parameter.
        var boxed = itemAttribute?.Id;
        if (boxed == null || IL2CPP.il2cpp_object_get_class(boxed.Pointer) != Il2CppClassPointerStore<EItemAttributeId>.NativeClassPtr)
            return;

        var id = boxed.Unbox<EItemAttributeId>();
        var iconId = ArmorAttributes.GetIconId((EArmorExtraAttributeId)id);
        if (iconId == EItemAttributeId.Undefined)
            return;

        var sprites = EFTHardSettings.Instance.StaticIcons.ItemAttributeSprites;
        if (!sprites.ContainsKey(id) && sprites.TryGetValue(iconId, out var sprite))
            sprites.Add(id, sprite);
    }
}

internal class ArmorComponentPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(ArmorComponent).GetConstructor(
            [typeof(Item), typeof(IArmorComponentTemplate), typeof(RepairableComponent), typeof(BuffComponent)]);

    [PatchPostfix]
    private static void PatchPostfix(ArmorComponent __instance) =>
        __instance.AddExtraAttributes();
}

internal class ArmoredEquipmentPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(ArmoredEquipment).GetConstructor([typeof(string), typeof(ArmoredEquipmentTemplate)]);

    [PatchPostfix]
    private static void PatchPostfix(ArmoredEquipment __instance) =>
        __instance.AddExtraAttributes();
}

internal class HeadphonesPatch : ModulePatch
{
    // Both headset subclasses call Equipment directly. Their native constructor is shared with ArmBand.
    protected override MethodBase GetTargetMethod() =>
        typeof(Equipment).GetConstructor([typeof(string), typeof(EquipmentTemplate)]);

    [PatchPostfix]
    private static void PatchPostfix(Equipment __instance) =>
        __instance.TryCast<Headphones>()?.AddExtraAttributes();
}
