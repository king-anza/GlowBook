namespace GlowBook.Domain.Discovery;

public sealed class SavedBusiness
{
    public Guid UserId { get; set; }
    public Guid BusinessId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class RecentlyViewedBusiness
{
    public Guid UserId { get; set; }
    public Guid BusinessId { get; set; }
    public DateTime ViewedAtUtc { get; set; }
}

public sealed class CuratedDiscoveryCollection
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public bool IsActive { get; set; }
    public Guid CreatedByAdminUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public ICollection<CuratedDiscoveryCollectionBusiness> Businesses { get; set; } = [];
}

public sealed class CuratedDiscoveryCollectionBusiness
{
    public Guid CollectionId { get; set; }
    public CuratedDiscoveryCollection Collection { get; set; } = null!;
    public Guid BusinessId { get; set; }
    public int DisplayOrder { get; set; }
}
