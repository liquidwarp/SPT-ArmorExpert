using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using NUnit.Framework;

namespace Liquidwarp.ArmorExpert.Tests;

public sealed class ClientCompatibilityTests
{
    private static readonly Assembly PluginAssembly = typeof(Format).Assembly;
    private readonly AssemblyLoadContext _context = AssemblyLoadContext.GetLoadContext(PluginAssembly);
    private readonly string _bepInEx = Path.Combine((string)AppContext.GetData("SPTPath"), "BepInEx");

    [OneTimeSetUp]
    public void UseInstalledAssemblies() => _context.Resolving += Resolve;

    [OneTimeTearDown]
    public void ReleaseResolver() => _context.Resolving -= Resolve;

    private Assembly Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        foreach (string folder in new[] { "interop", "core", @"plugins\sptushonka" })
        {
            string path = Path.Combine(_bepInEx, folder, name.Name + ".dll");
            if (File.Exists(path))
                return context.LoadFromAssemblyPath(path);
        }
        return null;
    }

    [TestCase("CompactCharacteristicPanelPatch", typeof(void), "EFT.UI.CompactCharacteristicPanel", "Show",
        "EFT.InventoryLogic.ItemAttribute", "EFT.UI.SimpleTooltip", "System.Boolean", "System.Int32")]
    [TestCase("BuiltInInsertTooltipPatch", typeof(string), "EFT.InventoryLogic.ArmorPlatesFormatter", "FormatArmorPlateTooltip",
        "EFT.InventoryLogic.ArmorPlate", "ArmorSlot", "System.String")]
    [TestCase("ArmorComponentPatch", typeof(void), "EFT.InventoryLogic.ArmorComponent", ".ctor",
        "EFT.InventoryLogic.Item", "EFT.InventoryLogic.IArmorComponentTemplate", "EFT.InventoryLogic.RepairableComponent", "EFT.InventoryLogic.BuffComponent")]
    [TestCase("ArmoredEquipmentPatch", typeof(void), "EFT.InventoryLogic.ArmoredEquipment", ".ctor",
        "System.String", "EFT.InventoryLogic.ArmoredEquipmentTemplate")]
    [TestCase("HeadphonesPatch", typeof(void), "EFT.InventoryLogic.Equipment", ".ctor",
        "System.String", "EFT.InventoryLogic.EquipmentTemplate")]
    public void PatchResolvesInstalledSignature(string patchName, Type returnType, string declaringType, string methodName, params string[] parameters)
    {
        Type patch = PluginAssembly.GetType($"Liquidwarp.ArmorExpert.{patchName}", throwOnError: true);
        // GetTargetMethod only inspects types. Skip the base constructor, which initializes Harmony.
        object instance = RuntimeHelpers.GetUninitializedObject(patch);
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance);
        var target = (MethodBase)lookup.Invoke(instance, null);
        Assert.That(target, Is.Not.Null);
        Assert.That(target.DeclaringType.FullName, Is.EqualTo(declaringType));
        Assert.That(target.Name, Is.EqualTo(methodName));
        Assert.That(target.GetParameters().Select(p => p.ParameterType.FullName), Is.EqualTo(parameters));
        if (target is MethodInfo method)
            Assert.That(method.ReturnType, Is.EqualTo(returnType));

        // Harmony binds ordinary prefix/postfix arguments by name.
        foreach (var hook in patch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (hook.Name is not ("PatchPrefix" or "PatchPostfix"))
                continue;
            foreach (var argument in hook.GetParameters().Where(p => !p.Name.StartsWith("__", StringComparison.Ordinal)))
                Assert.That(target.GetParameters().Any(p => p.Name == argument.Name && p.ParameterType == argument.ParameterType),
                    Is.True, $"{patchName} requires {argument.Name} on {target.Name}");
        }
    }
}
