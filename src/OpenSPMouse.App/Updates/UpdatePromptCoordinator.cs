namespace OpenSPMouse.App.Updates;

internal static class UpdatePromptCoordinator
{
    /// <summary>Fetches off-thread and posts any prompt to the supplied UI context.</summary>
    internal static async Task CheckAndPostAsync(GitHubReleaseUpdateChecker checker,
        SemanticVersion installed, SynchronizationContext uiContext,
        Action<ReleaseUpdate> offer, CancellationToken cancellationToken = default)
    {
        var update = await checker.CheckAsync(installed, cancellationToken).ConfigureAwait(false);
        if (update is null || cancellationToken.IsCancellationRequested) return;
        uiContext.Post(state =>
        {
            if (!cancellationToken.IsCancellationRequested)
                offer((ReleaseUpdate)state!);
        }, update);
    }
}
