namespace OnAirNext.Core;

public static class Safety
{
    public static Uri HttpsLink(string input)
    {
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("请输入不含用户名或密码的 HTTPS 地址。");
        return uri;
    }
    public static void MarkThrough(LibraryEntry entry, IEnumerable<Episode> episodes, Episode target)
    {
        // Only within the same episode kind: SP/OP must not be marked by an EP action.
        foreach (var ep in episodes.Where(e => e.Type == target.Type && e.Sort <= target.Sort))
        {
            entry.Episodes[ep.Id] = EpisodeStatus.Watched;
            entry.PendingEpisodes.Add(ep.Id);
        }
        entry.Dirty = true;
        entry.UpdatedAt = DateTimeOffset.UtcNow;
    }
}
