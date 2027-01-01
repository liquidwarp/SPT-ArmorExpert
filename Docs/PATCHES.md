# ArmorExpert patches

[Plugin.Load](../Plugin.cs) registers 11 [attribute IDs](../ArmorExpert.cs) on IL2CPP’s `EItemAttributeId` before enabling [five client patches](../AttributePatches.cs). The IDs run from `ArmorExpert_Tone` (`-7600`) through `ArmorExpert_GunshotCompression` (`-7610`).

| Target | Hook | Purpose |
| --- | --- | --- |
| `ItemSpecificationPanel.RecreateAttributeBars()` | Prefix | Add inspection rows before EFT filters them. |
| `ItemSpecificationPanel.SyncCompareAttributes(Item)` | Prefix | Prepare the comparison item before EFT matches rows. |
| `CharacteristicsPanel.Show(Item, Item)` | Prefix | Prepare both items in the separate characteristics panel. |
| `ArmorPlatesFormatter.FormatArmorPlateTooltip(ArmorPlate, ArmorSlot, string)` | Postfix | Append enabled stats and coverage to locked built-in insert tooltips. |
| `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Supply missing icons from EFT sprites without reboxing the attribute ID. |

## Inspection and comparison

All 12 [Inspect Stats settings](../Settings.cs) default to on. [ArmorAttributes](../ArmorExpert.cs) checks the native list for each group independently. Hidden rows still count, so changing visibility or reopening an item keeps each group unique.

- **Armor** shows deflection, penetration thresholds, blunt throughput and effective durability. Removable plates also show blunt damage reduction from soft armor backing. On locked inserts, **Coverage** independently adds “Also covers stomach” when the insert covers the stomach and another area.
- **Sound reduction** uses the [strongest effect](../ArmorStats.cs) from the item or its attachments. Headwear and face covers with armor or an armor slot always get the row. Other armored equipment needs a nonzero effect.
- **Headsets** show self noise, ambient noise, gunshot compression, distortion and tone.

Armor and sound reduction callbacks use native weak references to read current durability and attachments without keeping the item alive. [Headset callbacks](../HeadsetReadouts.cs) read the shared template and use a weak cache per template wrapper.

## Verification

Run [`./build.ps1 -Test`](../build.ps1) for [patch binding and ID conflicts](../Tests/ClientCompatibilityTests.cs), [armor calculations](../Tests/GameCalculationTests.cs), [insert coverage](../Tests/ArmorCoverageTests.cs) and [headset readouts](../Tests/HeadsetReadoutTests.cs).

- Toggle stats in F12 and reopen damaged and repaired armor. Check for duplicate rows, updated helmet attachment values and independent coverage notes.
- Compare identical headsets, then swap one for another model. The unchanged headset should keep its values.
- Load ArmorExpert and MunitionsExpert in both orders. Check stock and custom names through IL2CPP reflection, since the managed enum exposes only stock entries.
