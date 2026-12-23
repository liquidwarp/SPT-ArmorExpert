using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using Il2CppInterop.Common;
using NUnit.Framework;

namespace Liquidwarp.ArmorExpert.Tests;

public sealed class ClientCompatibilityTests
{
    private static readonly Assembly PluginAssembly = typeof(Format).Assembly;
    private readonly AssemblyLoadContext _context = AssemblyLoadContext.GetLoadContext(PluginAssembly)
        ?? throw new InvalidOperationException("The plugin assembly has no load context.");
    private readonly string _bepInEx = Path.Combine(AppContext.GetData("SPTPath") as string
        ?? throw new InvalidOperationException("Missing SPTPath in test configuration."), "BepInEx");

    [OneTimeSetUp]
    public void UseInstalledAssemblies() => _context.Resolving += Resolve;

    [OneTimeTearDown]
    public void ReleaseResolver() => _context.Resolving -= Resolve;

    private Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        foreach (string folder in new[] { "interop", "core", @"plugins\sptushonka" })
        {
            string path = Path.Combine(_bepInEx, folder, name.Name + ".dll");
            if (File.Exists(path))
                return context.LoadFromAssemblyPath(path);
        }
        return null;
    }

    private static Type RequiredType(Assembly assembly, string name) =>
        assembly.GetType(name) ?? throw new TypeLoadException($"Missing type {name} in {assembly.FullName}.");

    [Test]
    public void AttributeCallbacksDoNotRootTheirNativeOwners()
    {
        var game = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"));
        var item = RequiredType(game, "EFT.InventoryLogic.Item");
        var component = RequiredType(game, "EFT.InventoryLogic.ItemComponent");
        // Inspect compiled captures, including locals shared by several lambdas.
        var fields = typeof(ArmorAttributes).GetNestedTypes(BindingFlags.NonPublic)
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            .ToArray();
        Assert.That(fields.Where(f => item.IsAssignableFrom(f.FieldType) || component.IsAssignableFrom(f.FieldType)),
            Is.Empty, "An item-owned callback closes the retention cycle if it captures an item or component.");
        Assert.That(fields.Count(f => f.FieldType.FullName == "Il2CppSystem.WeakReference"), Is.EqualTo(2),
            "Armor and headgear each share a native weak reference across their callbacks.");
    }

    [Test]
    public void ArmorDisplayIsReusedAndFollowsTheSetting()
    {
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
            { SaveOnConfigSet = false };
        var setting = config.Bind("Inspect Stats", "Deflection chance", true, "");
        var display = AttributeDisplay.For(setting, EArmorExtraAttributeId.Deflection, "Deflection chance");
        var visibility = AttributeDisplay.VisibilityFor(setting);
        Assert.That(visibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));

        setting.Value = false;
        Assert.That(AttributeDisplay.For(setting, EArmorExtraAttributeId.Deflection, "Deflection chance"), Is.SameAs(display));
        Assert.That(visibility(), Is.EqualTo(EItemAttributeDisplayType.Special));
        setting.Value = true;
        Assert.That(visibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));
    }

    [Test]
    public void InjectedAttributesHaveDistinctIdsOutsideTheInstalledEnum()
    {
        var game = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"));
        var stock = RequiredType(game, "EFT.InventoryLogic.EItemAttributeId");
        var values = ArmorAttributes.GetEnumValues();
        Assert.That(values.Values, Is.Unique);
        foreach (var (name, value) in values)
        {
            Assert.That(stock.IsEnumDefined(name), Is.False, name);
            Assert.That(stock.IsEnumDefined(value), Is.False, name);
        }
        foreach (var id in Enum.GetValues<EArmorExtraAttributeId>())
            Assert.That(values[$"ArmorExpert_{id}"], Is.EqualTo((int)id));
    }

    [TestCase("CompactCharacteristicPanelPatch", typeof(void), "EFT.UI.CompactCharacteristicPanel", "Show",
        "EFT.InventoryLogic.ItemAttribute", "EFT.UI.SimpleTooltip", "System.Boolean", "System.Int32")]
    [TestCase("FittedArmorTooltipPatch", typeof(string), "EFT.InventoryLogic.ArmorPlatesFormatter", "FormatArmorPlateTooltip",
        "EFT.InventoryLogic.ArmorPlate", "ArmorSlot", "System.String")]
    [TestCase("ArmorComponentPatch", typeof(void), "EFT.InventoryLogic.ArmorComponent", ".ctor",
        "EFT.InventoryLogic.Item", "EFT.InventoryLogic.IArmorComponentTemplate", "EFT.InventoryLogic.RepairableComponent", "EFT.InventoryLogic.BuffComponent")]
    [TestCase("ArmoredEquipmentPatch", typeof(void), "EFT.InventoryLogic.ArmoredEquipment", ".ctor",
        "System.String", "EFT.InventoryLogic.ArmoredEquipmentTemplate")]
    [TestCase("HeadphonesPatch", typeof(void), "EFT.InventoryLogic.Equipment", ".ctor",
        "System.String", "EFT.InventoryLogic.EquipmentTemplate")]
    public void PatchResolvesInstalledSignature(string patchName, Type returnType, string declaringType, string methodName, params string[] parameters)
    {
        Type patch = RequiredType(PluginAssembly, $"Liquidwarp.ArmorExpert.{patchName}");
        // GetTargetMethod only inspects types. Skip the base constructor, which initializes Harmony.
        object instance = RuntimeHelpers.GetUninitializedObject(patch);
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(patch.FullName, "GetTargetMethod");
        var target = lookup.Invoke(instance, null) as MethodBase
            ?? throw new AssertionException($"{patchName} did not resolve a target.");
        Assert.That(Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(target), Is.Not.Null,
            $"{patchName} must target a generated IL2CPP method with a native pointer field");
        Assert.That(target.DeclaringType?.FullName, Is.EqualTo(declaringType));
        Assert.That(target.Name, Is.EqualTo(methodName));
        var targetParameters = target.GetParameters();
        Assert.That(targetParameters.Select(p => p.ParameterType.FullName), Is.EqualTo(parameters));
        if (target is MethodInfo method)
            Assert.That(method.ReturnType, Is.EqualTo(returnType));

        foreach (var hook in patch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (hook.Name is not ("PatchPrefix" or "PatchPostfix"))
                continue;
            foreach (var argument in hook.GetParameters())
            {
                Type? expected = argument.Name switch
                {
                    "__instance" when !target.IsStatic => target.DeclaringType,
                    "__result" when target is MethodInfo result && result.ReturnType != typeof(void) => result.ReturnType.MakeByRefType(),
                    _ => targetParameters.SingleOrDefault(p => p.Name == argument.Name)?.ParameterType
                };
                Assert.That(argument.ParameterType, Is.EqualTo(expected), $"{patchName}.{hook.Name}({argument.Name})");
            }
        }
    }
}
