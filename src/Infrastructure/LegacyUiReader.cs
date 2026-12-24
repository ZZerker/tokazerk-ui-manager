using System.Buffers.Binary;
using System.IO.Abstractions;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class LegacyUiReader(IFileSystem fileSystem) : ILegacyUiReader
{
    private const string SAMPLE_MAP = "z000.dds";
    private const int DDS_WIDTH_OFFSET = 16;

    public Task<UiSettings> ReadChoicesAsync(string customPath, CancellationToken ct) =>
        Task.Run(
            () =>
            {
                var variants = UiSettings.Default.Variants with { MapSize = this.ReadMapPack(customPath).Id };
                if (this.HasPurpleTarget(customPath))
                {
                    variants = variants.With(VariantKind.TargetWindow, VariantTable.PURPLE_TARGET_ID);
                }

                return UiSettings.Default with { Variants = variants };
            },
            ct);

    private MapPack ReadMapPack(string customPath)
    {
        var folder = MapsFolder.FindAll(fileSystem, customPath).FirstOrDefault();
        var sample = folder is null ? null : fileSystem.Path.Combine(folder, SAMPLE_MAP);
        if (sample is null || !fileSystem.File.Exists(sample))
        {
            return MapPack.Default;
        }

        var header = new byte[DDS_WIDTH_OFFSET + sizeof(int)];
        using var stream = fileSystem.File.OpenRead(sample);
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
        {
            return MapPack.Default;
        }

        var width = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(DDS_WIDTH_OFFSET));
        return MapPackTable.Sizes.Contains(width) ? new MapPack(width, true) : MapPack.Default;
    }

    private bool HasPurpleTarget(string customPath)
    {
        var variant = VariantTable.Get(VariantKind.TargetWindow);
        var purple = variant.Choices.First(choice => choice.Id == VariantTable.PURPLE_TARGET_ID);
        return variant.TargetFiles.All(file =>
        {
            var installed = fileSystem.Path.Combine(customPath, file);
            var option = fileSystem.Path.Combine(customPath, purple.SourceFolder!, file);
            return fileSystem.File.Exists(installed)
                && fileSystem.File.Exists(option)
                && fileSystem.File.ReadAllBytes(installed).AsSpan().SequenceEqual(fileSystem.File.ReadAllBytes(option));
        });
    }
}
