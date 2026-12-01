using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using NUnit.Framework;

namespace Liquidwarp.ArmorExpert.Tests;

// Forward calculations read from EFT 1.3.5.1.48982's installed x64 GameAssembly.dll.
// The interop DLL only dispatches into IL2CPP. Verify the reviewed instructions before
// interpreting them, then read their actual float operands from the PE constant pool.
[SetCulture("en-US")]
public sealed class GameCalculationTests
{
    private PEReader _game;

    [OneTimeSetUp]
    public void OpenGameAssembly() =>
        _game = new PEReader(File.OpenRead(Path.Combine((string)AppContext.GetData("SPTPath"), "GameAssembly.dll")));

    [OneTimeTearDown]
    public void CloseGameAssembly() => _game?.Dispose();

    private void VerifyBlock(string method, int start, int end, string sha256)
    {
        byte[] code = _game.GetSectionData(start).GetReader(0, end - start).ReadBytes(end - start);
        Assert.That(Convert.ToHexString(SHA256.HashData(code)), Is.EqualTo(sha256),
            $"Review {method} at RVA 0x{start:X} in the selected GameAssembly.dll before updating its forward calculation.");
    }

    // The reviewed scalar instructions end in a signed RIP-relative displacement.
    private float FloatOperand(int nextInstruction)
    {
        int displacement = _game.GetSectionData(nextInstruction - 4).GetReader().ReadInt32();
        return _game.GetSectionData(checked(nextInstruction + displacement)).GetReader().ReadSingle();
    }

    [Test]
    public void WholePowerThresholdsCrossTheGamesForwardPenetrationCurve()
    {
        VerifyBlock("ArmorComponent.SetPenetrationStatus", 0x105E80F, 0x105E893,
            "9F91F86D8956FF025AC1C415708C1FF947CE535D3352FDB17E0EAC025C0411E3");
        float window = FloatOperand(0x105E817), maximum = FloatOperand(0x105E823);
        float overmatch = FloatOperand(0x105E856), exponent = FloatOperand(0x105E87B), scale = FloatOperand(0x105E88E);

        float Chance(float resistance, int power)
        {
            if (resistance >= power + window) return 0f;
            if (resistance >= power) return MathF.Pow((resistance - power) - window, exponent) * scale;
            if (power - window >= resistance) return maximum;
            return maximum + power / (resistance * overmatch - power);
        }

        foreach (float resistance in new[] { 0f, 3.82f, 25.5f, 43.81966f, MathF.BitIncrement(8f), 60f, 79.9f })
        {
            var stat = new Penetration(resistance);
            var powers = Enumerable.Range(0, 150);
            Assert.That(stat.Half, Is.EqualTo(powers.First(p => Chance(resistance, p) >= 50f)), $"50% at R={resistance:R}");
            Assert.That(stat.Full, Is.EqualTo(powers.First(p => Chance(resistance, p) >= 100f)), $"100% at R={resistance:R}");
        }
    }

    [Test]
    public void BluntFactorAndPlateauEndpointsMatchBlockedHitDamageScaling()
    {
        VerifyBlock("ArmorComponent.ApplyDamage", 0x105F16C, 0x105F1BD,
            "133DD857931FD58BCD3B0DC49F516395B0BFC9E32125DC937724899823D5D978");
        // xmm9 holds the upper clamp and subtraction baseline throughout this block.
        var loadUpper = _game.GetSectionData(0x105ED5F).GetReader(0, 5);
        Assert.That(Convert.ToHexString(loadUpper.ReadBytes(5)), Is.EqualTo("F3440F100D"), "ApplyDamage upper clamp load");
        float upper = FloatOperand(0x105ED68), slope = FloatOperand(0x105F18D), lower = FloatOperand(0x105F19E);

        foreach (float resistance in new[] { 0f, 10f, MathF.BitIncrement(32f), 56.666668f, 80f })
        {
            var stat = new Penetration(resistance);
            float Factor(int power) => Math.Clamp(upper - (resistance - power) * slope, lower, upper);
            var powers = Enumerable.Range(0, 125);
            foreach (int power in powers)
                Assert.That(stat.BluntFactor(power), Is.EqualTo(Factor(power)), $"R={resistance:R}, power={power}");
            Assert.That(stat.BluntLow, Is.EqualTo(powers.LastOrDefault(p => Factor(p) == lower)));
            Assert.That(stat.BluntFull, Is.EqualTo(powers.First(p => Factor(p) == upper)));
        }
    }

    [Test]
    public void EffectiveDurabilityCancelsTheMaterialMultiplierOnDurabilityLoss()
    {
        // ApplyDamage multiplies the hit's durability loss by ArmorMaterialValues.Destructibility
        // (offset 0x10) after the other hit-specific factors have been applied.
        var multiply = _game.GetSectionData(0x105F18D).GetReader(0, 5);
        Assert.That(Convert.ToHexString(multiply.ReadBytes(5)), Is.EqualTo("F30F597010"),
            "Review the material multiplier in ArmorComponent.ApplyDamage.");
        const float current = 40f, lossBeforeMaterial = 8f;
        foreach (float destructibility in new[] { 0.25f, 0.5f, 0.8f })
        {
            float remaining = current - lossBeforeMaterial * destructibility;
            float effectiveLoss = Durability.Effective(current, destructibility) - Durability.Effective(remaining, destructibility);
            Assert.That(effectiveLoss, Is.EqualTo(lossBeforeMaterial).Within(0.00001f));
        }
    }

    // These templates have exact whole-degree crossings. Sample forward through the
    // game's angle gate and interpolation to check the inverse ranges shown in the tooltip.
    [TestCase(1f, 0f, 30)]
    [TestCase(0.25f, 0.75f, 30)]
    [TestCase(0.75f, 0f, 90)]
    [TestCase(1f, 0.5f, 100)]
    [TestCase(0f, 1f, 30)]
    [TestCase(1f, 0f, 91)]
    [TestCase(1f, 1f, 180)]
    public void DeflectionTooltipMatchesAnglesThatReachEachChance(float x, float y, int minAngle)
    {
        VerifyBlock("ArmorComponent.Deflects angle gate and interpolation", 0x105E4FE, 0x105E5C8,
            "61B3FCB4A8C7B7C671B166100FFDCBC3C450228BF6DA9B58CDB2C0E8FA45A97F");
        VerifyBlock("ArmorComponent.Deflects random roll comparison", 0x105E5F6, 0x105E611,
            "17772A9C2B87F7DFFD7098795153DD851281D629AF7B24E719E3B8C9CB1401A3");
        float grazing = FloatOperand(0x105E58B), upper = FloatOperand(0x105E596);
        float Chance(int angle)
        {
            if (x <= 0f || angle <= minAngle) return 0f;
            float t = minAngle == grazing ? 0f : Math.Clamp((angle - grazing) / (minAngle - grazing), 0f, upper);
            return (y - x) * t + x;
        }

        var angles = Enumerable.Range(0, 181);
        string Reach(float chance)
        {
            int[] reached = angles.Where(angle => Chance(angle) >= chance).ToArray();
            if (reached.Length == 0) return "never";
            if (reached[0] > minAngle + 1) return $"from {reached[0]}°";
            return reached[^1] == 180 ? $"above {minAngle}°" : $"above {minAngle}° through {reached[^1]}°";
        }

        var stat = new Deflection(x, y, minAngle);
        bool possible = angles.Any(angle => Chance(angle) > 0f);
        Assert.That(stat.Possible, Is.EqualTo(possible));
        Assert.That(stat.Details, Is.EqualTo(possible ? $"50% {Reach(0.5f)}, 75% {Reach(0.75f)}" : null));
    }
}
