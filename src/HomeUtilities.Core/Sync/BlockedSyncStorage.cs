namespace HomeUtilities.Core.Sync;

/// <summary>The storage of test mode (T-059): every call fails and no connection is ever opened.</summary>
public sealed class BlockedSyncStorage : ISyncStorage
{
    public Task<IReadOnlyList<SyncFileInfo>> ListAsync(string prefix, CancellationToken ct = default) =>
        Task.FromException<IReadOnlyList<SyncFileInfo>>(Blocked());

    public Task UploadAsync(string path, Stream content, CancellationToken ct = default) => Task.FromException(Blocked());

    public Task<Stream> DownloadAsync(string path, CancellationToken ct = default) => Task.FromException<Stream>(Blocked());

    public Task DeleteAsync(string path, CancellationToken ct = default) => Task.FromException(Blocked());

    private static SyncException Blocked() => new(SyncErrorKind.NotConfigured, "Sync is switched off in test mode.");
}
