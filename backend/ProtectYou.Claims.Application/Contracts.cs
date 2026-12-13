using System.ComponentModel.DataAnnotations;
using ProtectYou.Claims.Domain;

namespace ProtectYou.Claims.Application;

public sealed record ClaimQuery(
    [StringLength(160)] string? Search, string? Market, ClaimStatus? Status, ClaimType? Type, Priority? Priority,
    [Range(1, 100_000)] int Page = 1, [Range(1, 50)] int PageSize = 8);
public sealed record PageResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
public sealed record ClaimRow(long Id, string Number, string Title, ClaimType Type, ClaimStatus Status, Priority Priority,
    string Claimant, string Market, string Currency, decimal ClaimedAmount, decimal Outstanding, DateTimeOffset UpdatedAt);
public sealed record PolicyOption(long Id, string Number, ClaimType Type, string Market, string Currency, string Claimant,
    string Email, string Phone, DateOnly EffectiveDate, DateOnly ExpiryDate, decimal CoverageLimit);
public sealed record ClaimDetails(ClaimRow Claim, PolicyOption Policy, string Description, DateOnly IncidentDate,
    DateTimeOffset CreatedAt, string? Repairer, decimal ApprovedAmount, decimal PaidAmount, byte[] RowVersion,
    IReadOnlyList<ClaimStatus> AllowedStatuses);
public sealed record HistoryItem(long Id, string Kind, string Title, string? Remarks, string ChangedBy, DateTimeOffset ChangedAt,
    ClaimStatus? FromStatus, ClaimStatus? ToStatus, decimal? Amount);
public sealed record DocumentItem(long Id, string Name, string ContentType, int SizeBytes, DateTimeOffset UploadedAt);
public sealed record MessageItem(long Id, string Recipient, string Subject, string Body, DateTimeOffset CreatedAt,
    string Status = "Queued locally");
public sealed record CurrencyExposure(string Currency, decimal Amount);
public sealed record DashboardSummary(int Total, int Open, int AwaitingRepairer, int HighPriority, IReadOnlyList<CurrencyExposure> Outstanding);

public sealed record CreateClaim(
    [Range(1, long.MaxValue)] long PolicyId,
    [Required, StringLength(120)] string Title,
    [Required, StringLength(2500)] string Description,
    [Required] DateOnly? IncidentDate,
    decimal ClaimedAmount,
    Priority Priority,
    [StringLength(120)] string? Repairer);
public sealed record StatusChange(
    [Required] ClaimStatus? Status, [Required] byte[] RowVersion,
    [StringLength(1000)] string? Remarks, decimal? ApprovedAmount);
public sealed record Payment(
    [Required] byte[] RowVersion, decimal Amount, [StringLength(120)] string? Reference);
public sealed record MessageDraft([Required, StringLength(120)] string Subject, [Required, StringLength(2000)] string Body);

public interface IClaimsRepository
{
    Task<PageResult<ClaimRow>> ListAsync(ClaimQuery query, CancellationToken cancellation);
    Task<DashboardSummary> SummaryAsync(string? market, CancellationToken cancellation);
    Task<IReadOnlyList<PolicyOption>> PoliciesAsync(CancellationToken cancellation);
    Task<Policy?> FindPolicyAsync(long id, CancellationToken cancellation);
    Task<Claim?> FindAsync(long id, CancellationToken cancellation);
    Task<IReadOnlyList<HistoryItem>> HistoryAsync(long id, CancellationToken cancellation);
    Task<IReadOnlyList<DocumentItem>> DocumentsAsync(long id, CancellationToken cancellation);
    Task<ClaimDocument?> DownloadAsync(long id, long documentId, CancellationToken cancellation);
    Task<IReadOnlyList<MessageItem>> MessagesAsync(long id, CancellationToken cancellation);
    void Add(Claim claim);
    Task SaveAsync(CancellationToken cancellation);
}

public sealed class ClaimNotFoundException(string message) : Exception(message);
