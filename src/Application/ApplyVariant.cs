using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application;

public sealed class ApplyVariant(IVariantStore variantStore, ISettingsRepository settingsRepository)
{
    public async Task<ApplyResult> ExecuteAsync(string customPath, VariantKind kind, string choiceId, CancellationToken ct)
    {
        var variant = VariantTable.Get(kind);
        if (variant.Choices.All(c => c.Id != choiceId))
        {
            return ApplyResult.Fail($"Unknown choice '{choiceId}' for {kind}.");
        }

        try
        {
            var existing = await settingsRepository.LoadAsync(customPath, ct).ConfigureAwait(false) ?? UiSettings.Default;
            var selection = existing.Variants.With(kind, choiceId);

            await variantStore.ApplyAsync(customPath, variant, VariantTable.Resolve(variant, selection), ct).ConfigureAwait(false);
            if (kind == VariantKind.FloatingBars)
            {
                foreach (var follower in VariantTable.All.Where(v => v.FollowsFloatingBars))
                {
                    await variantStore.ApplyAsync(customPath, follower, VariantTable.Resolve(follower, selection), ct).ConfigureAwait(false);
                }
            }

            await settingsRepository.SaveAsync(customPath, existing with { Variants = selection }, ct).ConfigureAwait(false);

            return ApplyResult.Ok();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ApplyResult.Fail(ex.Message);
        }
    }
}
