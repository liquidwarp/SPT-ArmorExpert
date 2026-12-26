using System;
using System.Runtime.CompilerServices;
using EFT.InventoryLogic;

namespace Liquidwarp.ArmorExpert;

internal static partial class HeadsetReadouts
{
    // Store only managed callbacks. Live rows own their converted IL2CPP delegates.
    // A template with no remaining users can go away with its cached callbacks.
    private static readonly ConditionalWeakTable<HeadphonesTemplate, Values> Cache = new();

    internal static Values For(HeadphonesTemplate template) => Cache.GetValue(template, static t => new(t));

    internal sealed class Values(HeadphonesTemplate template)
    {
        internal readonly Func<float> SelfNoise = () => template.ClientPlayerCompressorSendLevel;
        internal readonly Func<string> SelfNoiseText = () => Format.Decibels(template.ClientPlayerCompressorSendLevel);
        internal readonly Func<float> AmbientNoise = () => template.AmbientCompressorSendLevel;
        internal readonly Func<string> AmbientNoiseText = () => Format.Decibels(template.AmbientCompressorSendLevel);
        internal readonly Func<string> AmbientNoiseTooltip = () =>
            $"Ambient compressor send. Rain has a separate value of {Format.Decibels(template.PrecipitationVolume)}.";
        internal readonly Func<string> Compression = () =>
            $"{template.GunsCompressorAttack:0.#} / {template.GunsCompressorRelease:0.#} ms";
        internal readonly Func<string> CompressionTooltip = () =>
            "Attack / release. Shorter attack turns loud shots down faster. Shorter release restores volume sooner."
            + $"\nThreshold {Format.Decibels(template.GunsCompressorThreshold)} · Gain {Format.Decibels(template.GunsCompressorGain)}";
        internal readonly Func<float> Distortion = () => template.Distortion;
        internal readonly Func<string> DistortionText = () => Format.Percent(template.Distortion);
        internal readonly Func<string> ToneText = () => Tone.Summary(template);
        internal readonly Func<string> ToneTooltip = () => Tone.Details(template);
    }
}
