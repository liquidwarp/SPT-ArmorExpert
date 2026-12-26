using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using Il2CppInterop.Common;
using Il2CppInterop.Common.Attributes;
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
    public void ArmorVisibilityFollowsTheSetting()
    {
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
            { SaveOnConfigSet = false };
        var setting = config.Bind("Inspect Stats", "Deflection chance", true, "");
        var visibility = AttributeDisplay.VisibilityFor(setting);
        Assert.That(visibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));

        setting.Value = false;
        Assert.That(visibility(), Is.EqualTo(EItemAttributeDisplayType.Special));
        setting.Value = true;
        Assert.That(visibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));
    }

    [Test]
    public void InjectedAttributesHaveDistinctIdsOutsideTheInstalledEnum()
    {
        var game = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"));
        var stock = RequiredType(game, "EFT.InventoryLogic.EItemAttributeId");
        var values = ArmorAttributeIds.GetEnumValues();
        Assert.That(values.Values, Is.EquivalentTo(Enumerable.Range(-7610, 11)));
        Assert.That(values["ArmorExpert_Distortion"], Is.EqualTo(-7601));
        Assert.That(values["ArmorExpert_AmbientNoise"], Is.EqualTo(-7602));
        foreach (var (name, value) in values)
        {
            Assert.That(stock.IsEnumDefined(name), Is.False, name);
            Assert.That(stock.IsEnumDefined(value), Is.False, name);
            var id = (EItemAttributeId)(int)value;
            Assert.That($"ArmorExpert_{ArmorAttributeIds.GetName(id)}", Is.EqualTo(name));
            Assert.That(ArmorAttributeIds.GetIconId(id), Is.Not.EqualTo(EItemAttributeId.Undefined));
        }
        foreach (var field in typeof(ArmorAttributeIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            Assert.That(values[$"ArmorExpert_{field.Name}"], Is.EqualTo(field.GetRawConstantValue()));
    }

    [Test]
    public void AutoPatchInventoryMatchesTheVerifiedUiTargets()
    {
        // Use the installed SPT discovery rules without enabling any patches.
        var reflection = _context.LoadFromAssemblyName(new AssemblyName("SPTushonka.Reflection"));
        var manager = RequiredType(reflection, "SPTushonka.Reflection.Patching.PatchManager");
        var discover = manager.GetMethod("GetPatches", BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(Assembly)]) ?? throw new MissingMethodException(manager.FullName, "GetPatches");
        var patches = (IEnumerable<Type>)discover.Invoke(RuntimeHelpers.GetUninitializedObject(manager), [PluginAssembly])!;
        var verified = typeof(ClientCompatibilityTests).GetMethod(nameof(PatchResolvesInstalledSignature))!
            .GetCustomAttributes<TestCaseAttribute>()
            .Select(test => RequiredType(PluginAssembly, $"Liquidwarp.ArmorExpert.{test.Arguments[0]}"));
        Assert.That(patches, Is.EquivalentTo(verified), "Unexpected auto-patch. Check for eager constructor hooks.");
    }

    [TestCase(true, true, false)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    [TestCase(false, false, false)]
    public void RepeatedInspectionAndComparisonAddEachEligibleGroupOnce(bool armor, bool hearing, bool headphones)
    {
        var existing = new List<EItemAttributeId> { EItemAttributeId.MoneySum };
        for (int visit = 0; visit < 3; visit++)
        {
            var pending = new ArmorAttributes.PendingGroups(armor, hearing, headphones);
            foreach (var id in existing) pending.Observe(id);
            Assert.That(pending.Any, Is.EqualTo(visit == 0 && (armor || hearing || headphones)));
            if (pending.Armor) existing.Add(ArmorAttributeIds.Deflection);
            if (pending.Hearing) existing.Add(ArmorAttributeIds.SoundReduction);
            if (pending.Headphones) existing.Add(ArmorAttributeIds.SelfNoise);
        }
        Assert.That(existing, Is.Unique);
        Assert.That(existing.Contains(ArmorAttributeIds.Deflection), Is.EqualTo(armor));
        Assert.That(existing.Contains(ArmorAttributeIds.SoundReduction), Is.EqualTo(hearing));
        Assert.That(existing.Contains(ArmorAttributeIds.SelfNoise), Is.EqualTo(headphones));
    }

    [Test]
    public void AnExistingArmorGroupStillAllowsANewHearingRow()
    {
        var pending = new ArmorAttributes.PendingGroups(armor: true, hearing: true, headphones: false);
        pending.Observe(ArmorAttributeIds.Deflection);
        Assert.That(pending.Armor, Is.False);
        Assert.That(pending.Hearing, Is.True);
    }

    [TestCase("ArmorIconPatch", "PatchPrefix", typeof(void), "EFT.UI.CompactCharacteristicPanel", "Show",
        "EFT.InventoryLogic.ItemAttribute", "EFT.UI.SimpleTooltip", "System.Boolean", "System.Int32")]
    [TestCase("FittedArmorTooltipPatch", "PatchPostfix", typeof(string), "EFT.InventoryLogic.ArmorPlatesFormatter", "FormatArmorPlateTooltip",
        "EFT.InventoryLogic.ArmorPlate", "ArmorSlot", "System.String")]
    [TestCase("ArmorInspectPatch", "PatchPrefix", typeof(void), "EFT.UI.ItemSpecificationPanel", "RecreateAttributeBars")]
    [TestCase("ArmorComparePatch", "PatchPrefix", typeof(void), "EFT.UI.ItemSpecificationPanel", "SyncCompareAttributes",
        "EFT.InventoryLogic.Item")]
    [TestCase("ArmorCharacteristicsPatch", "PatchPrefix", typeof(void), "EFT.UI.CharacteristicsPanel", "Show",
        "EFT.InventoryLogic.Item", "EFT.InventoryLogic.Item")]
    public void PatchResolvesInstalledSignature(string patchName, string hookName, Type returnType,
        string declaringType, string methodName, params string[] parameters)
    {
        var patch = PluginAssembly.GetType($"Liquidwarp.ArmorExpert.{patchName}", throwOnError: true)!;
        Assert.That(patch.BaseType?.FullName, Is.EqualTo("SPTushonka.Reflection.Patching.ModulePatch"));
        // Resolve the target without initializing Harmony or installing a detour.
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(patch.FullName, "GetTargetMethod");
        var target = lookup.Invoke(RuntimeHelpers.GetUninitializedObject(patch), null) as MethodInfo
            ?? throw new AssertionException($"{patchName} did not resolve {declaringType}.{methodName}");
        Assert.That(target.DeclaringType?.FullName, Is.EqualTo(declaringType));
        Assert.That(target.Name, Is.EqualTo(methodName));
        Assert.That(target.ReturnType, Is.EqualTo(returnType));
        Assert.That(Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(target), Is.Not.Null);
        Assert.That(target.GetCustomAttribute<InlinedIntoAttribute>()?.Count ?? 0, Is.Zero,
            $"Check native callers that bypass {patchName}.");
        var targetParameters = target.GetParameters();
        Assert.That(targetParameters.Select(p => p.ParameterType.FullName), Is.EqualTo(parameters));

        var hooks = patch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.Name is "PatchPrefix" or "PatchPostfix").ToArray();
        Assert.That(hooks.Select(h => h.Name), Is.EquivalentTo(new[] { hookName }));
        var hook = hooks.Single();
        Assert.That(hook.CustomAttributes.Select(a => a.AttributeType.FullName),
            Does.Contain($"SPTushonka.Reflection.Patching.{hookName}Attribute"));
        foreach (var argument in hook.GetParameters())
        {
            var supplied = argument.Name switch
            {
                "__instance" when !target.IsStatic => target.DeclaringType,
                "__result" when returnType != typeof(void) => returnType.MakeByRefType(),
                _ => targetParameters.SingleOrDefault(p => p.Name == argument.Name)?.ParameterType
            };
            bool compatible = argument.Name == "__instance"
                ? argument.ParameterType.IsAssignableFrom(supplied)
                : argument.ParameterType == supplied;
            Assert.That(compatible, Is.True,
                $"{patchName}.{hookName}({argument.Name}) expects {argument.ParameterType}, {target.Name} supplies {supplied}");
        }
    }
}
