using System.IO.Abstractions;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class FileVariantStore(IFileSystem fileSystem, IBackupStore backupStore) : IVariantStore
{
    public bool IsAvailable(string customPath, Variant variant, VariantChoice choice) =>
        choice.Id == VariantChoice.DEFAULT_ID || choice.SourceFolder is null || this.HasFiles(customPath, variant, choice.SourceFolder);

    public async Task ApplyAsync(string customPath, Variant variant, VariantChoice choice, CancellationToken ct)
    {
        if (choice.SourceFolder is null)
        {
            await this.RestoreOriginalsAsync(customPath, variant, ct).ConfigureAwait(false);
            return;
        }

        var sourceFolder = fileSystem.Path.Combine(customPath, choice.SourceFolder);
        if (!this.HasFiles(customPath, variant, choice.SourceFolder))
        {
            // An older UI without this folder already has its own default, also beside the square bars.
            if (choice.Id == VariantChoice.DEFAULT_ID)
            {
                await this.RestoreOriginalsAsync(customPath, variant, ct).ConfigureAwait(false);
                return;
            }

            throw new FileNotFoundException($"The installed UI does not include \"{choice.Label}\" ({choice.SourceFolder}). Update the UI first.");
        }

        foreach (var file in variant.AllFiles.Where(file => fileSystem.File.Exists(fileSystem.Path.Combine(sourceFolder, file))))
        {
            // A backup from before a manual UI update would bring old windows back, so every original replaces it.
            if (!VariantFiles.IsChoiceInstalled(fileSystem, customPath, variant, file))
            {
                await backupStore.BackupAsync(customPath, file, ct).ConfigureAwait(false);
            }

            fileSystem.File.Copy(fileSystem.Path.Combine(sourceFolder, file), fileSystem.Path.Combine(customPath, file), overwrite: true);
        }
    }

    private bool HasFiles(string customPath, Variant variant, string sourceFolder) =>
        variant.TargetFiles.All(file => fileSystem.File.Exists(fileSystem.Path.Combine(customPath, sourceFolder, file)));

    private async Task RestoreOriginalsAsync(string customPath, Variant variant, CancellationToken ct)
    {
        foreach (var file in variant.AllFiles)
        {
            if (VariantFiles.IsChoiceInstalled(fileSystem, customPath, variant, file)
                && !await backupStore.RestoreAsync(customPath, file, ct).ConfigureAwait(false))
            {
                throw new FileNotFoundException($"The original {file} is missing. Install the UI again to get it back.");
            }
        }
    }
}
