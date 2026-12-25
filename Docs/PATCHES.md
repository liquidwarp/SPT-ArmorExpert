# Harmony patch inventory

ArmorExpert patches **5 EFT client targets** on SPT 5.0 (EFT 48982). Reading boxed attribute IDs requires `TryUnbox<EItemAttributeId>`, available in Il2CppInterop 1.6.25 and 1.6.26. BE `c8ab681` ships 1.6.19 and lacks this method. On load, SPT’s `PatchManager.EnablePatches()` discovers all five `ModulePatch` classes. [Client registration](../Plugin.cs)

Before enabling patches, ArmorExpert registers the 11 [custom attribute IDs](../ArmorExpert.cs) on IL2CPP’s `EItemAttributeId` with the prefix `ArmorExpert_`. For example, `ArmorExpert_Deflection` maps to `-7609`. Inspection labels and icons still use the existing display names and sprite mappings.

## Armor inspection and insert tooltips

All 12 [Inspect Stats settings](../Settings.cs) default to on. Inspection and comparison add eligible rows once, before EFT filters the list. Each attribute reads its setting when EFT asks for its display type, returning `Compact` when enabled and `Special` otherwise.

Hover a locked built-in insert in the carrier’s inspection window to see its enabled armor stats. The tooltip checks **Coverage** independently of the four stats. When enabled, **Also covers stomach** appears beneath durability if the insert covers the stomach and another area. [Attribute definitions](../ArmorExpert.cs) · [Readout calculations](../ArmorStats.cs) · [Coverage tests](../Tests/ArmorCoverageTests.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `InspectAttributesPatch` | `ItemSpecificationPanel.RecreateAttributeBars()` | Prefix | Prepares the inspected item’s armor, hearing or headset rows. Armor gains deflection, penetration thresholds, blunt throughput and effective durability. Removable plates also receive a soft-armor blunt reduction attribute. [Source](../AttributePatches.cs) |
| `CompareAttributesPatch` | `ItemSpecificationPanel.SyncCompareAttributes(Item)` | Prefix | Prepares the comparison item before EFT matches rows. [Source](../AttributePatches.cs) |
| `CharacteristicsPatch` | `CharacteristicsPanel.Show(Item, Item)` | Prefix | Prepares both items for the separate characteristics panel. [Source](../AttributePatches.cs) |
| `FittedArmorTooltipPatch` | `ArmorPlatesFormatter.FormatArmorPlateTooltip(ArmorPlate, ArmorSlot, string)` | Postfix | Adds the stomach coverage note when applicable and appends enabled stats for locked built-in inserts. [Source](../AttributePatches.cs) |
| `CompactCharacteristicPanelPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Maps a recognized custom attribute ID to an existing EFT sprite before the panel looks it up. Checking the boxed enum here avoids reboxing it in an icon-getter detour. [Source](../AttributePatches.cs) |

## Headgear and headsets

Headwear and face covers with armor or an armor slot receive a sound reduction row, as does other armored equipment with nonzero reduction. The readout uses the strongest reduction from the item or its attachments. Headsets show self-noise, ambient noise, gunshot compression, distortion and tone. [Eligibility and readout](../ArmorStats.cs) · [Headset attributes](../ArmorExpert.cs)

## Verification

Each item gets its own rows on first inspection or comparison. Subsequent panel rebuilds check the native attribute list for each group's first row to avoid duplicates. Rows with the same setting reuse the boxed ID and native display delegates. With two pieces of armor already loaded, toggle a stat in F12 and reopen both inspection panels. Check that each stat appears at most once, visibility changes on both and the values still reflect each item's durability.

Armor and headgear each share one `Il2CppSystem.WeakReference` across their live readouts. The native item owns the attribute callbacks, so capturing the item or component directly would keep it alive through the managed delegate. A weak reference to the native object also lets the callbacks read current durability and attachments after the original managed wrapper has been collected. Headset readouts use the template alone. [Attribute callbacks](../ArmorExpert.cs)

The [offline capture test](../Tests/ClientCompatibilityTests.cs) checks the compiled callbacks for strong references to items and components. In a disposable client, retain the item, collect managed wrappers, then damage or repair the armor and change a helmet attachment. Verify the same attributes reflect the new values. Release the items, run both collectors, and check native weak references to the items clear. Repeat with the readouts disabled.

The offline tests check for duplicate IDs and conflicts with the installed enum. For a runtime check, load ArmorExpert and MunitionsExpert in both orders. Use `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())` to verify that all stock entries and both sets of custom names survive. The generated managed enum only contains the stock entries.

Run `./build.ps1 -Test` from the checkout root. The binding tests resolve all five targets against the installed interop DLL and check their native method-pointer fields, signatures and hook arguments, including `__instance` and the tooltip’s `ref string __result`. Separate tests check the armor calculations against the installed native game code. [Build script](../build.ps1) · [Binding tests](../Tests/ClientCompatibilityTests.cs) · [Native calculation tests](../Tests/GameCalculationTests.cs)
