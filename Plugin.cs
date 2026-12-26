using BepInEx;
using BepInEx.Unity.IL2CPP;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.ArmorExpert;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.sptushonka.custom", MyModInfo.CLIENT_SPT_VERSION)]
public class Plugin : BasePlugin
{
    public override void Load()
    {
        Settings.Init(Config);
        EnumInjector.InjectEnumValues<EItemAttributeId>(ArmorAttributeIds.GetEnumValues());
        new PatchManager(this, autoPatch: true).EnablePatches();
    }
}
