using Microsoft.EntityFrameworkCore;
using ProtectYou.Claims.Application;
using ProtectYou.Claims.Domain;

namespace ProtectYou.Claims.Infrastructure;

public sealed class ClaimsRepository(ClaimsDbContext db) : IClaimsRepository
{
    private IQueryable<Claim> WithPolicy => db.Claims.Include(claim => claim.Policy).ThenInclude(policy => policy.Claimant);

    public async Task<PageResult<ClaimRow>> ListAsync(ClaimQuery request, CancellationToken cancellation)
    {
        var query = WithPolicy.AsNoTracking();
        if (request.Market is { } market) query = query.Where(claim => claim.Policy.MarketCode == market);
        if (request.Status is { } status) query = query.Where(claim => claim.Status == status);
        if (request.Type is { } type) query = query.Where(claim => claim.Policy.Type == type);
        if (request.Priority is { } priority) query = query.Where(claim => claim.Priority == priority);
        if (request.Search is { } search)
            query = query.Where(claim => claim.Number.Contains(search) || claim.Title.Contains(search) ||
                claim.Policy.Claimant.FullName.Contains(search) || claim.Policy.Number.Contains(search));
        var total = await query.CountAsync(cancellation);
        var claims = await query.OrderByDescending(claim => claim.UpdatedAt).ThenByDescending(claim => claim.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellation);
        return new(claims.Select(ClaimsService.Row).ToList(), total, request.Page, request.PageSize);
    }

    public async Task<DashboardSummary> SummaryAsync(string? market, CancellationToken cancellation)
    {
        var query = db.Claims.AsNoTracking();
        if (market is not null) query = query.Where(claim => claim.Policy.MarketCode == market);
        var groups = await query.GroupBy(claim => claim.Policy.MarketCode).Select(group => new
        {
            Market = group.Key,
            Total = group.Count(),
            Open = group.Count(claim => claim.Status != ClaimStatus.Declined && claim.Status != ClaimStatus.Closed),
            Pending = group.Count(claim => claim.Status == ClaimStatus.AwaitingRepairer),
            High = group.Count(claim => claim.Priority == Priority.High && claim.Status != ClaimStatus.Declined && claim.Status != ClaimStatus.Closed),
            Outstanding = group.Sum(claim => claim.Status == ClaimStatus.Approved ? claim.ApprovedAmount - claim.PaidAmount : 0)
        }).ToListAsync(cancellation);

        var exposure = Market.All.Where(item => market is null || item.Code == market)
            .Select(item => new CurrencyExposure(item.Currency,
                groups.FirstOrDefault(group => group.Market == item.Code)?.Outstanding ?? 0)).ToList();
        return new(groups.Sum(group => group.Total), groups.Sum(group => group.Open),
            groups.Sum(group => group.Pending), groups.Sum(group => group.High), exposure);
    }

    public async Task<IReadOnlyList<PolicyOption>> PoliciesAsync(CancellationToken cancellation) =>
        (await db.Policies.AsNoTracking().Include(policy => policy.Claimant).OrderBy(policy => policy.Number).ToListAsync(cancellation))
            .Select(ClaimsService.PolicyDetails).ToList();

    public Task<Policy?> FindPolicyAsync(long id, CancellationToken cancellation) =>
        db.Policies.Include(policy => policy.Claimant).SingleOrDefaultAsync(policy => policy.Id == id, cancellation);

    public Task<Claim?> FindAsync(long id, CancellationToken cancellation) =>
        WithPolicy.SingleOrDefaultAsync(claim => claim.Id == id, cancellation);

    public async Task<IReadOnlyList<HistoryItem>> HistoryAsync(long id, CancellationToken cancellation) =>
        await db.History.AsNoTracking().Where(item => item.ClaimId == id)
            .OrderByDescending(item => item.Id)
            .Select(item => new HistoryItem(item.Id, item.Kind, item.Title, item.Remarks, item.ChangedBy, item.ChangedAt,
                item.FromStatus, item.ToStatus, item.Amount)).ToListAsync(cancellation);

    public async Task<IReadOnlyList<DocumentItem>> DocumentsAsync(long id, CancellationToken cancellation) =>
        await db.Documents.AsNoTracking().Where(item => item.ClaimId == id).OrderByDescending(item => item.Id)
            .Select(item => new DocumentItem(item.Id, item.Name, item.ContentType, item.SizeBytes, item.UploadedAt))
            .ToListAsync(cancellation);

    public Task<ClaimDocument?> DownloadAsync(long id, long documentId, CancellationToken cancellation) =>
        db.Documents.AsNoTracking().SingleOrDefaultAsync(item => item.ClaimId == id && item.Id == documentId, cancellation);

    public async Task<IReadOnlyList<MessageItem>> MessagesAsync(long id, CancellationToken cancellation) =>
        await db.Messages.AsNoTracking().Where(item => item.ClaimId == id).OrderByDescending(item => item.Id)
            .Select(item => new MessageItem(item.Id, item.Recipient, item.Subject, item.Body, item.CreatedAt, "Queued locally"))
            .ToListAsync(cancellation);

    public void Add(Claim claim) => db.Claims.Add(claim);

    public async Task SaveAsync(CancellationToken cancellation)
    {
        try { await db.SaveChangesAsync(cancellation); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ClaimConflictException("This claim changed while you were saving. Reload and try again.");
        }
    }
}
