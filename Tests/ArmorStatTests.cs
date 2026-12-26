using NUnit.Framework;

namespace Liquidwarp.ArmorExpert.Tests;

[SetCulture("en-US")]
public sealed class ArmorStatTests
{
    [TestCase(true, true, false)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public void RepeatedInspectionAndComparisonAddEachEligibleGroupOnce(bool armor, bool hearing, bool headphones)
    {
        var existing = new List<EArmorExtraAttributeId> { (EArmorExtraAttributeId)12345 };
        for (int visit = 0; visit < 3; visit++)
        {
            var pending = new ArmorAttributes.PendingRows(armor, hearing, headphones);
            foreach (var id in existing) pending.Observe(id);
            Assert.That(pending.Any, Is.EqualTo(visit == 0));
            if (pending.Armor) existing.Add(EArmorExtraAttributeId.Deflection);
            if (pending.Hearing) existing.Add(EArmorExtraAttributeId.SoundReduction);
            if (pending.Headphones) existing.Add(EArmorExtraAttributeId.SelfNoise);
        }
        Assert.That(existing, Is.Unique);
        Assert.That(existing.Contains(EArmorExtraAttributeId.Deflection), Is.EqualTo(armor));
        Assert.That(existing.Contains(EArmorExtraAttributeId.SoundReduction), Is.EqualTo(hearing));
        Assert.That(existing.Contains(EArmorExtraAttributeId.SelfNoise), Is.EqualTo(headphones));
    }

    [Test]
    public void AnExistingArmorGroupStillAllowsANewHearingRow()
    {
        var pending = new ArmorAttributes.PendingRows(armor: true, hearing: true, headphones: false);
        pending.Observe(EArmorExtraAttributeId.Deflection);
        Assert.That(pending.Armor, Is.False);
        Assert.That(pending.Hearing, Is.True);
    }

    // Scan whole powers independently of the plugin's closed-form threshold calculations.
    private static IEnumerable<float> Resistances()
    {
        yield return 0f;
        yield return 0.5f;
        foreach (float boundary in new[] { 4f, 10f, 30f, 60f })
        {
            foreach (float crossing in new[] { boundary, boundary + 15f - MathF.Sqrt(125f), boundary + 0.8f / 0.03f })
            {
                yield return MathF.BitDecrement(crossing);
                yield return crossing;
                yield return MathF.BitIncrement(crossing);
            }
        }
    }

    [TestCaseSource(nameof(Resistances))]
    public void PenetrationReadoutShowsFirstWholePowerAtEachChance(float resistance)
    {
        var powers = Enumerable.Range(0, 150);
        int half = powers.First(power =>
        {
            float delta = (resistance - power) - 15f;
            return delta <= 0f && delta * delta * 0.4f >= 50f;
        });
        int full = powers.First(power => power - 15 >= resistance);

        var penetration = new Penetration(resistance);
        Assert.That(penetration.Half, Is.EqualTo(half));
        Assert.That(penetration.Summary, Is.EqualTo($"{half} / {full}"));
    }

    [TestCaseSource(nameof(Resistances))]
    public void BluntReadoutSpansLastMinimumAndFirstMaximumPower(float resistance)
    {
        var powers = Enumerable.Range(0, 150);
        float Unclamped(int power) => 1f - 0.03f * (resistance - power);
        int low = powers.LastOrDefault(power => Unclamped(power) <= 0.2f);
        int full = powers.First(power => Unclamped(power) >= 1f);

        var penetration = new Penetration(resistance);
        Assert.That(penetration.BluntLow, Is.EqualTo(low));
        Assert.That(penetration.BluntFull, Is.EqualTo(full));
        foreach (int power in new[] { 0, low, low + 1, full - 1, full, full + 1 })
            Assert.That(penetration.BluntFactor(power), Is.EqualTo(Math.Clamp(Unclamped(power), 0.2f, 1f)));
    }

    [Test]
    public void BuiltInInsertStatsFollowTheOriginalTooltipAfterOneBlankLine()
    {
        const string original = "<sprite name=\"armor_classes_2\"> <b>CHEST:</b> Aramid insert - 40/40\n\nBuilt-in armor components cannot be changed";
        string newline = Environment.NewLine;
        var pen = new Penetration(20.118f);
        string blunt = pen.BluntSummary(0.35f, showEndpoints: true);
        Assert.That(Tooltips.AppendInsertStats(original, "213", "None", pen.Details, blunt),
            Is.EqualTo(original + newline + newline + "<b>Effective durability</b>  213"
                + newline + "<b>Deflection chance</b>  None"
                + newline + "<b>Chance to pierce</b>  50% at 17 pen → 100% at 36 pen"
                + newline + "<b>Blunt damage on block</b>  13.9% at 0 pen → 35% at 21 pen"));
        Assert.That(Tooltips.AppendInsertStats(original, null, null, null, blunt),
            Is.EqualTo(original + newline + newline + "<b>Blunt damage on block</b>  " + blunt));
        Assert.That(Tooltips.AppendInsertStats(original, null, null, null, null), Is.SameAs(original));
    }

    [Test]
    public void DestroyedLayerAndIntactZeroResistanceHaveDifferentReadouts()
    {
        Penetration destroyed = default;
        Assert.That(destroyed.Half, Is.Zero);
        Assert.That(destroyed.Full, Is.Zero);
        Assert.That(destroyed.Summary, Is.EqualTo("0 / 0"));
        Assert.That(destroyed.BluntSummary(0.25f), Is.EqualTo("None"));
        Assert.That(new Penetration(0f).Summary, Is.EqualTo("0 / 15"));
        Assert.That(new Penetration(40f).BluntSummary(0.25f), Is.EqualTo("5-25% at 13-40"));
        Assert.That(new Penetration(10f).BluntSummary(0.25f), Is.EqualTo("17.5-25% at 0-10"));
    }

    [TestCase(1f, 0f, 30f, "0% → 100% above 30°",
        "~0% at 30° → 100% at 90°+ (graze)")]
    [TestCase(0.25f, 0.75f, 30f, "75% → 25% above 30°",
        "~75% at 30° → 25% at 90°+ (graze)")]
    [TestCase(0.4f, 0.9f, 70f, "90% → 40% above 70°", "~90% at 70° → 40% at 90°+ (graze)")]
    [TestCase(0.5f, 0.5f, 30f, "50% → 50% above 30°", "50% above 30° from head-on")]
    [TestCase(0.75f, 0f, 90f, "75% → 75% above 90°", "75% above 90° from head-on")]
    [TestCase(1f, 0.5f, 100f, "50% → 50% above 100°", "50% above 100° from head-on")]
    [TestCase(0f, 1f, 30f, "None", null)]
    [TestCase(1f, 0f, 91f, "None", null)]
    [TestCase(1f, 1f, 180f, "None", null)]
    public void DeflectionSummaryAndTooltipAgree(float grazing, float threshold, float angle, string summary, string? tooltip)
    {
        var deflection = new Deflection(grazing, threshold, angle);
        Assert.That(deflection.Summary, Is.EqualTo(summary));
        Assert.That(deflection.Details, Is.EqualTo(tooltip));
    }

    [TestCase(18f, 40f, 0.5f, "36(80)")]
    [TestCase(39.9f, 40f, 0.5f, "80")]
    [TestCase(0f, 40f, 0.8f, "0(50)")]
    public void DurabilityUsesMaterialAndCollapsesMatchingRoundedValues(float current, float max, float destructibility, string text)
    {
        Assert.That(Durability.FormatEffective(current, max, destructibility), Is.EqualTo(text));
    }

    [TestCase(100, -1.99f, 500, 0f, 4500, 0.49f, "Flat")]
    [TestCase(499, 0f, 500, 0.5f, 4500, 0f, "Mid boost")]
    [TestCase(499, 1.5f, 2000, -2f, 4500, 4f, "Upper-mid cut")]
    [TestCase(100, -5f, 499, -5f, 500, -5f, "Low/mid cut")]
    [TestCase(100, 1f, 2000, 2.96f, 4500, 3f, "Upper-mid/treble boost")]
    [TestCase(100, 1f, 2000, 2.94f, 4500, 3f, "Treble boost")]
    public void HeadsetToneNamesStrongestBands(int f1, float db1, int f2, float db2, int f3, float db3, string expected)
    {
        Assert.That(Tone.DescribeBands([(f1, db1), (f2, db2), (f3, db3)]), Is.EqualTo(expected));
    }

    [Test]
    public void TiedRangesKeepMixerOrderAndSkipDuplicates()
    {
        Assert.That(Tone.DescribeBands([(3000, 2), (200, 2), (300, 2), (6000, 2), (800, 2)]),
            Is.EqualTo("Upper-mid/low/treble/mid boost"));
    }
}
