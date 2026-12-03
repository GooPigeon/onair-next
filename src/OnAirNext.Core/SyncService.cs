namespace OnAirNext.Core;

public static class SyncService
{
    public static LibraryEntry GetOrAdd(LibraryData data, Subject subject)
    {
        var entry = data.Entries.Find(e => e.Subject.Id == subject.Id);
        if (entry is null) { entry = new LibraryEntry { Subject = subject }; data.Entries.Add(entry); }
        return entry;
    }
    public static int MergeRemote(LibraryData data, IEnumerable<RemoteCollection> remote)
    {
        int changed = 0;
        foreach (var item in remote)
        {
            if (!Enum.IsDefined((CollectionStatus)item.Type)) continue;
            var entry = data.Entries.Find(e => e.Subject.Id == item.Subject.Id);
            // A pull never destroys local edits that have not been sent.
            if (entry?.Dirty == true) continue;
            if (entry is null) { entry = new LibraryEntry(); data.Entries.Add(entry); }
            entry.Subject = item.Subject;
            entry.Status = (CollectionStatus)item.Type;
            entry.Rate = item.Rate;
            entry.Comment = item.Comment;
            entry.Tags = item.Tags;
            entry.Private = item.Private;
            entry.RemoteWatchedCount = item.EpStatus;
            entry.Dirty = false;
            entry.LastSyncedAt = DateTimeOffset.UtcNow;
            changed++;
        }
        return changed;
    }
    public static async Task Push(BangumiClient api, LibraryEntry entry, Action checkpoint, CancellationToken ct = default)
    {
        await api.SaveCollection(entry, ct);
        foreach (var group in entry.PendingEpisodes.ToArray().GroupBy(id => entry.Episodes[id]))
        {
            foreach (var batch in group.Chunk(100))
            {
                await api.SaveEpisodes(entry.Subject.Id, batch, group.Key, ct);
                foreach (var id in batch) entry.PendingEpisodes.Remove(id);
                checkpoint();
            }
        }
        entry.Dirty = false;
        entry.LastSyncedAt = DateTimeOffset.UtcNow;
        checkpoint();
    }
}
