# Harmony patch inventory

[ArmorExpert](../Plugin.cs) registers 11 [custom attribute IDs](../ArmorExpert.cs) on IL2CPP’s `EItemAttributeId`, then enables **5 client patches** on EFT 48982. The IDs run from `ArmorExpert_Tone` (`-7600`) through `ArmorExpert_GunshotCompression` (`-7610`).

Integrations that use numeric IDs should use `-7601` for `ArmorExpert_Distortion` and `-7602` for `ArmorExpert_AmbientNoise` after restarting with this build. Earlier versions used positive values for these two stats. Their registered names and configuration keys are unchanged.

## Armor inspection and insert tooltips

All 12 [Inspect Stats settings](../Settings.cs) default to on. Inspection and comparison add eligible rows once, before EFT filters the list. Each attribute reads its setting when EFT asks for its display type, returning `Compact` when enabled and `Special` otherwise.

Hover a locked built-in insert in the carrier’s inspection window to see its enabled armor stats. The tooltip checks **Coverage** independently of the four stats. When enabled, **Also covers stomach** appears beneath durability if the insert covers the stomach and another area. [Attribute definitions](../ArmorExpert.cs) · [Readout calculations](../ArmorStats.cs) · [Coverage tests](../Tests/ArmorCoverageTests.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `ArmorInspectPatch` | `ItemSpecificationPanel.RecreateAttributeBars()` | Prefix | Prepares the inspected item’s armor, hearing or headset rows. Armor gains deflection, penetration thresholds, blunt throughput and effective durability. Removable plates also receive a soft-armor blunt reduction attribute. [Source](../AttributePatches.cs) |
| `ArmorComparePatch` | `ItemSpecificationPanel.SyncCompareAttributes(Item)` | Prefix | Prepares the comparison item before EFT matches rows. [Source](../AttributePatches.cs) |
| `ArmorCharacteristicsPatch` | `CharacteristicsPanel.Show(Item, Item)` | Prefix | Prepares both items for the separate characteristics panel. [Source](../AttributePatches.cs) |
| `FittedArmorTooltipPatch` | `ArmorPlatesFormatter.FormatArmorPlateTooltip(ArmorPlate, ArmorSlot, string)` | Postfix | Adds the stomach coverage note when applicable and appends enabled stats for locked built-in inserts. [Source](../AttributePatches.cs) |
| `ArmorIconPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Reads the boxed ID with `TryUnbox<EItemAttributeId>` and maps [custom attribute IDs](../ArmorExpert.cs) to existing EFT sprites. [Source](../AttributePatches.cs) |

## Headgear and headsets

Headwear and face covers with armor or an armor slot receive a sound reduction row, as does other armored equipment with nonzero reduction. The readout uses the strongest reduction from the item or its attachments. Headsets show self-noise, ambient noise, gunshot compression, distortion and tone. [Eligibility and readout](../ArmorStats.cs) · [Headset attributes](../ArmorExpert.cs)

## Row lifetime

- Armor rows added together share one `Il2CppSystem.WeakReference` to the armor component. Sound reduction uses a weak reference to the equipment. Native items own the callbacks. Capturing the owner directly would keep it alive. The callbacks can read current durability and attachments even after the original managed wrapper is collected. [Attribute callbacks](../ArmorExpert.cs)
- Each headset gets five rows. Headsets sharing a template wrapper reuse its [managed callbacks](../HeadsetReadouts.cs) through a weak table. The rows own the converted delegates and read current template values.
- Inspection and comparison check one marker per group in the native list. Deflection marks armor, SoundReduction marks hearing and SelfNoise marks headset stats. A hidden marker still counts. Each group is added independently so an existing armor group still allows a hearing row. The Unity UI thread creates one display per setting on first use. Rows reuse its boxed ID and display delegates.

## Verification

Run `./build.ps1 -Test` for [patch discovery, binding, ID conflicts and repeated inspections](../Tests/ClientCompatibilityTests.cs), [native calculations](../Tests/GameCalculationTests.cs) and [headset values and allocations](../Tests/HeadsetReadoutTests.cs). The tests compare SPT’s discovered patches with the five expected UI targets and verify hook attributes, signatures, native pointers and inlining metadata.

1. Toggle a stat in F12 and reopen two loaded armor items. Check that each enabled row appears once and reflects damage, repairs and helmet attachments. Repeat with readouts disabled.
2. Compare two copies of one headset, then a different model. Changing one comparison should leave the other item’s values intact.
3. Load ArmorExpert and MunitionsExpert in both orders. Check stock and custom names with `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())`. The managed enum contains only stock entries.
