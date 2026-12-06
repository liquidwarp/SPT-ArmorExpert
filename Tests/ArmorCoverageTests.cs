using NUnit.Framework;

namespace Liquidwarp.ArmorExpert.Tests;

public sealed class ArmorCoverageTests
{
    [TestCase(EBodyPartColliderType.RibcageUp, EBodyPartColliderType.RibcageLow, "\r\n\r\nLocked")]
    [TestCase(EBodyPartColliderType.RibcageLow, EBodyPartColliderType.RibcageUp, "\n\nLocked")]
    [TestCase(EBodyPartColliderType.Pelvis, EBodyPartColliderType.RibcageLow, "")]
    public void AdditionalStomachCoverageAppearsBelowDurability(EBodyPartColliderType first, EBodyPartColliderType second, string message)
    {
        const string header = "Aramid insert - 40/40";
        Assert.That(Tooltips.AddStomachNote(header + message, [first, second]),
            Is.EqualTo(header + Environment.NewLine + "Also covers stomach" + message));
    }

    [Test]
    public void OtherCoverageKeepsTheOriginalTooltip()
    {
        const string original = "Aramid insert - 36/36";
        EBodyPartColliderType[][] cases =
        [
            [], [EBodyPartColliderType.RibcageUp], [EBodyPartColliderType.RibcageLow],
            [EBodyPartColliderType.None, EBodyPartColliderType.RibcageLow, EBodyPartColliderType.RibcageLow],
            [EBodyPartColliderType.SpineTop, EBodyPartColliderType.SpineDown]
        ];
        foreach (var colliders in cases)
            Assert.That(Tooltips.AddStomachNote(original, colliders), Is.SameAs(original));
    }
}
