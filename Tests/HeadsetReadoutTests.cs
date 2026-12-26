using NUnit.Framework;

namespace Liquidwarp.ArmorExpert;

// Exercise the production cache and callbacks without starting IL2CPP.
[TestFixture, SetCulture("en-US")]
internal static partial class HeadsetReadouts
{
    internal sealed class HeadphonesTemplate
    {
        internal float ClientPlayerCompressorSendLevel, AmbientCompressorSendLevel, PrecipitationVolume;
        internal float GunsCompressorAttack, GunsCompressorRelease, GunsCompressorThreshold, GunsCompressorGain;
        internal float Distortion;
    }

    private static class Tone
    {
        internal static string Summary(HeadphonesTemplate template) => "Flat";
        internal static string Details(HeadphonesTemplate template) => "Details";
    }

    [Test]
    public static void MatchingItemsReuseCallbacksAndReadLiveTemplateValues()
    {
        var template = new HeadphonesTemplate();
        var first = For(template);
        var second = For(template);
        var other = For(new HeadphonesTemplate());
        Assert.That(second, Is.SameAs(first));
        Assert.That(other, Is.Not.SameAs(first));

        template.ClientPlayerCompressorSendLevel = -2;
        template.AmbientCompressorSendLevel = -3;
        template.PrecipitationVolume = -4;
        template.GunsCompressorAttack = 5;
        template.GunsCompressorRelease = 6;
        template.GunsCompressorThreshold = -7;
        template.GunsCompressorGain = 8;
        template.Distortion = 0.125f;

        Assert.That(first.SelfNoise(), Is.EqualTo(-2));
        Assert.That(second.SelfNoiseText(), Is.EqualTo("-2 dB"));
        Assert.That(first.AmbientNoise(), Is.EqualTo(-3));
        Assert.That(second.AmbientNoiseText(), Is.EqualTo("-3 dB"));
        Assert.That(first.AmbientNoiseTooltip(), Does.Contain("-4 dB"));
        Assert.That(second.Compression(), Is.EqualTo("5 / 6 ms"));
        Assert.That(first.CompressionTooltip(), Does.EndWith("Threshold -7 dB · Gain 8 dB"));
        Assert.That(first.Distortion(), Is.EqualTo(0.125f));
        Assert.That(second.DistortionText(), Is.EqualTo("12.5%"));
        Assert.That(other.SelfNoise(), Is.Zero);
        Assert.That(other.Distortion(), Is.Zero);
    }

    [Test]
    public static void RepeatedLookupsAllocateNothingAfterWarmup()
    {
        var template = new HeadphonesTemplate { Distortion = 1 };
        _ = For(template).Distortion();
        float sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
            sum += For(template).Distortion();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(sum, Is.EqualTo(1000));
        Assert.That(bytes, Is.Zero);
    }
}
