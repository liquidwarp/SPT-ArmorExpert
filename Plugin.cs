using BepInEx;
using BepInEx.Unity.IL2CPP;

namespace Liquidwarp.ArmorExpert;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.sptushonka.custom", MyModInfo.CLIENT_SPT_VERSION)]
public class Plugin : BasePlugin
{
    public override void Load()
    {
        Settings.Init(Config);
        new CompactCharacteristicPanelPatch().Enable();
        new BuiltInInsertTooltipPatch().Enable();
        new ArmorComponentPatch().Enable();
        new ArmoredEquipmentPatch().Enable();
        new HeadphonesPatch().Enable();
    }
}
