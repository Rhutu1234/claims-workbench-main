using ProtectYou.Claims.Domain;

namespace ProtectYou.Claims.Application;

public sealed class ClaimsService(IClaimsRepository repository, TimeProvider clock)
{
    public Task<PageResult<ClaimRow>> ListAsync(ClaimQuery query, CancellationToken cancellation) =>
        repository.ListAsync(query with { Search = Clean(query.Search), Market = MarketCode(query.Market) }, cancellation);
    public Task<DashboardSummary> SummaryAsync(string? market, CancellationToken cancellation) =>
        repository.SummaryAsync(MarketCode(market), cancellation);
    public Task<IReadOnlyList<PolicyOption>> PoliciesAsync(CancellationToken cancellation) =>
        repository.PoliciesAsync(cancellation);
    public async Task<ClaimDetails> DetailsAsync(Guid id, CancellationToken cancellation) =>
        Details(await ClaimAsync(id, cancellation));

    public async Task<ClaimDetails> SubmitAsync(CreateClaim request, CancellationToken cancellation)
    {
        var policy = await repository.FindPolicyAsync(request.PolicyId, cancellation)
            ?? throw new ClaimNotFoundException("Policy not found.");
        var claim = Claim.Submit(policy, RequiredText(request.Title), RequiredText(request.Description), request.IncidentDate!.Value,
            request.ClaimedAmount, request.Priority, Clean(request.Repairer), clock.GetUtcNow());
        repository.Add(claim);
        await repository.SaveAsync(cancellation);
        return Details(claim);
    }

    public async Task<ClaimDetails> UpdateAsync(Guid id, StatusChange request, CancellationToken cancellation)
    {
        var claim = await ClaimAsync(id, cancellation);
        RequireVersion(claim, request.RowVersion);
        claim.ChangeStatus(request.Status!.Value, Clean(request.Remarks), request.ApprovedAmount, clock.GetUtcNow());
        await repository.SaveAsync(cancellation);
        return Details(claim);
    }

    public async Task<ClaimDetails> PayAsync(Guid id, Payment request, CancellationToken cancellation)
    {
        var claim = await ClaimAsync(id, cancellation);
        RequireVersion(claim, request.RowVersion);
        claim.RecordPayment(request.Amount, Clean(request.Reference), clock.GetUtcNow());
        await repository.SaveAsync(cancellation);
        return Details(claim);
    }

    public async Task<IReadOnlyList<HistoryItem>> HistoryAsync(Guid id, CancellationToken cancellation)
    {
        await ClaimAsync(id, cancellation);
        return await repository.HistoryAsync(id, cancellation);
    }

    public async Task<IReadOnlyList<DocumentItem>> DocumentsAsync(Guid id, CancellationToken cancellation)
    {
        await ClaimAsync(id, cancellation);
        return await repository.DocumentsAsync(id, cancellation);
    }

    public async Task<DocumentItem> UploadAsync(Guid id, string name, string contentType, byte[] bytes, CancellationToken cancellation)
    {
        var claim = await ClaimAsync(id, cancellation);
        var document = claim.Attach(name, contentType, bytes, clock.GetUtcNow());
        await repository.SaveAsync(cancellation);
        return new(document.Id, document.Name, document.ContentType, document.SizeBytes, document.UploadedAt);
    }

    public async Task<ClaimDocument> DownloadAsync(Guid id, long documentId, CancellationToken cancellation) =>
        await repository.DownloadAsync(id, documentId, cancellation)
        ?? throw new ClaimNotFoundException("Document not found for this claim.");

    public async Task<IReadOnlyList<MessageItem>> MessagesAsync(Guid id, CancellationToken cancellation)
    {
        await ClaimAsync(id, cancellation);
        return await repository.MessagesAsync(id, cancellation);
    }

    public async Task<MessageItem> QueueAsync(Guid id, MessageDraft request, CancellationToken cancellation)
    {
        var claim = await ClaimAsync(id, cancellation);
        var message = claim.QueueMessage(RequiredText(request.Subject), RequiredText(request.Body), clock.GetUtcNow());
        await repository.SaveAsync(cancellation);
        return new(message.Id, message.Recipient, message.Subject, message.Body, message.CreatedAt);
    }

    private async Task<Claim> ClaimAsync(Guid id, CancellationToken cancellation) =>
        await repository.FindAsync(id, cancellation) ?? throw new ClaimNotFoundException("Claim not found.");

    private static void RequireVersion(Claim claim, byte[] version)
    {
        if (version.Length != 8 || !claim.RowVersion.AsSpan().SequenceEqual(version))
            throw new ClaimConflictException("This claim changed since you opened it. Review the latest details and try again.");
    }

    private static string? MarketCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var normalized = code.Trim().ToUpperInvariant();
        if (!Market.All.Any(market => market.Code == normalized)) throw new ClaimRuleException("Select a supported market.");
        return normalized;
    }

    private static ClaimDetails Details(Claim claim)
    {
        var policy = PolicyDetails(claim.Policy);
        return new(Row(claim), policy, claim.Description, claim.IncidentDate, claim.CreatedAt, claim.Repairer,
            claim.ApprovedAmount, claim.PaidAmount, claim.RowVersion, claim.AllowedStatuses());
    }

    public static ClaimRow Row(Claim claim)
    {
        var market = Market.For(claim.Policy.MarketCode);
        return new(claim.Id, claim.Number, claim.Title, claim.Policy.Type, claim.Status, claim.Priority,
            claim.Policy.Claimant.FullName, market.Code, market.Currency, claim.ClaimedAmount, claim.Outstanding, claim.UpdatedAt);
    }

    public static PolicyOption PolicyDetails(Policy policy) =>
        new(policy.Id, policy.Number, policy.Type, policy.MarketCode, Market.For(policy.MarketCode).Currency, policy.Claimant.FullName,
            policy.Claimant.Email, policy.Claimant.Phone, policy.EffectiveDate, policy.ExpiryDate, policy.CoverageLimit);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string RequiredText(string? value) => Clean(value) ?? throw new ClaimRuleException("Complete the required text fields.");
}
