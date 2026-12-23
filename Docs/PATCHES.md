# Harmony patch inventory

ArmorExpert patches **5 EFT client targets** on SPT 5.0 BE `64eb88e` (EFT 48982). Reading boxed attribute IDs requires `TryUnbox<EItemAttributeId>`, available in Il2CppInterop 1.6.25. BE `c8ab681` ships 1.6.19 and lacks this method. On load, SPT’s `PatchManager.EnablePatches()` discovers all five `ModulePatch` classes. [Client registration](../Plugin.cs)

Before enabling patches, ArmorExpert registers the 11 [custom attribute IDs](../ArmorExpert.cs) on IL2CPP’s `EItemAttributeId` with the prefix `ArmorExpert_`. For example, `ArmorExpert_Deflection` maps to `-7609`. Inspection labels and icons still use the existing display names and sprite mappings.

## Armor inspection and insert tooltips

All 12 [Inspect Stats settings](../Settings.cs) default to on. The constructor patches add eligible attributes even when disabled. Each attribute reads its setting when EFT asks for its display type, returning `Compact` when enabled and `Special` otherwise.

Hover a locked built-in insert in the carrier’s inspection window to see its enabled armor stats. The tooltip checks **Coverage** independently of the four stats. When enabled, **Also covers stomach** appears beneath durability if the insert covers the stomach and another area. [Attribute definitions](../ArmorExpert.cs) · [Readout calculations](../ArmorStats.cs) · [Coverage tests](../Tests/ArmorCoverageTests.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `ArmorComponentPatch` | `ArmorComponent(Item, IArmorComponentTemplate, RepairableComponent, BuffComponent)` | Constructor postfix | Adds deflection, penetration thresholds, blunt throughput and effective durability to the owning item. Removable plates also receive a soft-armor blunt reduction attribute. [Source](../AttributePatches.cs) |
| `FittedArmorTooltipPatch` | `ArmorPlatesFormatter.FormatArmorPlateTooltip(ArmorPlate, ArmorSlot, string)` | Postfix | Adds the stomach coverage note when applicable and appends enabled stats for locked built-in inserts. [Source](../AttributePatches.cs) |
| `CompactCharacteristicPanelPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Maps a recognized custom attribute ID to an existing EFT sprite before the panel looks it up. Checking the boxed enum here avoids reboxing it in an icon-getter detour. [Source](../AttributePatches.cs) |

## Headgear and headsets

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `ArmoredEquipmentPatch` | `ArmoredEquipment(string, ArmoredEquipmentTemplate)` | Constructor postfix | Adds sound reduction to headwear and face covers with armor or an armor slot, and to any other armored equipment with nonzero sound reduction at construction. The readout shows the strongest reduction from the item or its attachments. [Patch](../AttributePatches.cs) · [Eligibility and readout](../ArmorStats.cs) |
| `HeadphonesPatch` | `Equipment(string, EquipmentTemplate)` | Constructor postfix | Both headset subclasses call this base constructor. A native `TryCast<Headphones>()` limits the self-noise, ambient noise, gunshot compression, distortion and tone readouts to headsets. [Patch](../AttributePatches.cs) · [Headset attributes](../ArmorExpert.cs) |

## Verification

Each attribute gets its own live readouts. Rows with the same setting, ID and label reuse the boxed ID and native display delegates. The visibility callback reads the current setting. With two pieces of armor already loaded, toggle a stat in F12 and reopen both inspection panels. Check that visibility changes on both and that the values still reflect each item's durability.

Armor and headgear each share one `Il2CppSystem.WeakReference` across their live readouts. The native item owns the attribute callbacks, so capturing the item or component directly would keep it alive through the managed delegate. A weak reference to the native object also lets the callbacks read current durability and attachments after the original managed wrapper has been collected. Headset readouts use the template alone. [Attribute callbacks](../ArmorExpert.cs)

The [offline capture test](../Tests/ClientCompatibilityTests.cs) checks the compiled callbacks for strong references to items and components. In a disposable client, retain the item, collect managed wrappers, then damage or repair the armor and change a helmet attachment. Verify the same attributes reflect the new values. Release the items, run both collectors, and check native weak references to the items clear. Repeat with the readouts disabled.

The offline tests check for duplicate IDs and conflicts with the installed enum. For a runtime check, load ArmorExpert and MunitionsExpert in both orders. Use `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())` to verify that all stock entries and both sets of custom names survive. The generated managed enum only contains the stock entries.

Run `./build.ps1 -Test` from the checkout root. The binding tests resolve all five targets against the installed interop DLL and check their native method-pointer fields, signatures and hook arguments, including `__instance` and the tooltip’s `ref string __result`. Separate tests check the armor calculations against the installed native game code. [Build script](../build.ps1) · [Binding tests](../Tests/ClientCompatibilityTests.cs) · [Native calculation tests](../Tests/GameCalculationTests.cs)
