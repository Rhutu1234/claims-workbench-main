namespace ProtectYou.Claims.Domain;

public enum ClaimType { Motor, Property }
public enum ClaimStatus { Submitted, UnderReview, AwaitingRepairer, Approved, Declined, Closed }
public enum Priority { Normal, High }

public sealed record Market(string Code, string Name, string Currency)
{
    public static readonly IReadOnlyList<Market> All = Array.AsReadOnly<Market>(
    [
        new("SG", "Singapore", "SGD"), new("MY", "Malaysia", "MYR"), new("TH", "Thailand", "THB"),
        new("HK", "Hong Kong", "HKD"), new("AU", "Australia", "AUD"), new("NZ", "New Zealand", "NZD")
    ]);
    public static Market For(string code) => All.Single(market => market.Code == code);
}

public sealed class Claimant
{
    public int Id { get; init; }
    public required string FullName { get; init; }
    public required string Email { get; init; }
    public required string Phone { get; init; }
}

public sealed class Policy
{
    public int Id { get; init; }
    public required string Number { get; init; }
    public required Claimant Claimant { get; init; }
    public required string MarketCode { get; init; }
    public ClaimType Type { get; init; }
    public DateOnly EffectiveDate { get; init; }
    public DateOnly ExpiryDate { get; init; }
    public decimal CoverageLimit { get; init; }
}

public sealed class Claim
{
    private Claim() { }

    public Guid Id { get; private set; }
    public string Number { get; private set; } = null!;
    public Policy Policy { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string? Repairer { get; private set; }
    public DateOnly IncidentDate { get; private set; }
    public ClaimStatus Status { get; private set; }
    public Priority Priority { get; private set; }
    public decimal ClaimedAmount { get; private set; }
    public decimal ApprovedAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public List<ClaimEvent> History { get; private set; } = [];
    public List<ClaimDocument> Documents { get; private set; } = [];
    public List<RepairerMessage> Messages { get; private set; } = [];

    public decimal Outstanding => Status == ClaimStatus.Approved ? Math.Max(ApprovedAmount - PaidAmount, 0) : 0;

    public static Claim Submit(Policy policy, string title, string description, DateOnly incidentDate,
        decimal claimedAmount, Priority priority, string? repairer, DateTimeOffset now, string? seedNumber = null)
    {
        if (incidentDate < policy.EffectiveDate || incidentDate > policy.ExpiryDate)
            throw new ClaimRuleException("The incident date must fall within the policy dates.");
        if (incidentDate > DateOnly.FromDateTime(now.UtcDateTime))
            throw new ClaimRuleException("The incident date cannot be in the future.");
        if (!ValidMoney(claimedAmount) || claimedAmount == 0)
            throw new ClaimRuleException("Enter a positive claim amount with at most two decimal places.");
        if (!Enum.IsDefined(priority)) throw new ClaimRuleException("Select a claim priority.");
        var id = Guid.NewGuid();
        var claim = new Claim
        {
            Id = id, Number = seedNumber ?? "CLM-" + id.ToString("N")[..12].ToUpperInvariant(), Policy = policy,
            Title = title, Description = description, IncidentDate = incidentDate, ClaimedAmount = claimedAmount,
            Priority = priority, Status = ClaimStatus.Submitted, Repairer = repairer, CreatedAt = now, UpdatedAt = now
        };
        claim.AddEvent("Intake", "Claim submitted", null, now, null, ClaimStatus.Submitted);
        return claim;
    }

    public IReadOnlyList<ClaimStatus> AllowedStatuses() => Status switch
    {
        ClaimStatus.Submitted => [ClaimStatus.UnderReview],
        ClaimStatus.UnderReview when Repairer is not null => [ClaimStatus.AwaitingRepairer, ClaimStatus.Approved, ClaimStatus.Declined],
        ClaimStatus.UnderReview => [ClaimStatus.Approved, ClaimStatus.Declined],
        ClaimStatus.AwaitingRepairer => [ClaimStatus.UnderReview],
        ClaimStatus.Declined => [ClaimStatus.Closed],
        ClaimStatus.Approved when Outstanding == 0 => [ClaimStatus.Closed],
        _ => []
    };

    public void ChangeStatus(ClaimStatus next, string? remarks, decimal? approvedAmount, DateTimeOffset now)
    {
        if (!AllowedStatuses().Contains(next))
            throw new ClaimConflictException("This status change is unavailable for the current claim.");
        if (next is ClaimStatus.Approved or ClaimStatus.Declined && string.IsNullOrWhiteSpace(remarks))
            throw new ClaimRuleException("Add a decision note before approving or declining the claim.");
        if (next == ClaimStatus.Approved)
        {
            if (approvedAmount is not decimal amount || !ValidMoney(amount) || amount == 0 ||
                amount > ClaimedAmount || amount > Policy.CoverageLimit)
                throw new ClaimRuleException("Use a positive approved amount within the claimed amount and policy limit.");
            ApprovedAmount = amount;
        }
        else if (approvedAmount is not null)
            throw new ClaimRuleException("An approved amount applies only when approving a claim.");

        var previous = Status;
        Status = next;
        AddEvent("Status", "Status updated", remarks, now, previous, next);
    }

    public void RecordPayment(decimal amount, string? reference, DateTimeOffset now)
    {
        if (Status != ClaimStatus.Approved)
            throw new ClaimConflictException("Payments can only be recorded for an approved claim.");
        if (!ValidMoney(amount) || amount == 0 || amount > Outstanding)
            throw new ClaimRuleException("Enter a positive payment within the outstanding amount.");
        PaidAmount += amount;
        AddEvent("Payment", "Payment recorded", reference, now, amount: amount);
    }

    public ClaimDocument Attach(string name, string contentType, byte[] bytes, DateTimeOffset now)
    {
        var document = new ClaimDocument { Name = name, ContentType = contentType, Contents = bytes, SizeBytes = bytes.Length, UploadedAt = now };
        Documents.Add(document);
        AddEvent("Document", "Document attached", name, now);
        return document;
    }

    public RepairerMessage QueueMessage(string subject, string body, DateTimeOffset now)
    {
        if (Repairer is null || Status is ClaimStatus.Declined or ClaimStatus.Closed)
            throw new ClaimConflictException("A repairer message requires an active claim with an assigned repairer.");
        var message = new RepairerMessage { Recipient = Repairer, Subject = subject, Body = body, CreatedAt = now };
        Messages.Add(message);
        AddEvent("Repairer", "Repairer message queued locally", subject, now);
        return message;
    }

    private void AddEvent(string kind, string title, string? remarks, DateTimeOffset now,
        ClaimStatus? from = null, ClaimStatus? to = null, decimal? amount = null)
    {
        UpdatedAt = now;
        History.Add(new ClaimEvent { Kind = kind, Title = title, Remarks = remarks, ChangedAt = now,
            FromStatus = from, ToStatus = to, Amount = amount });
    }

    private static bool ValidMoney(decimal amount) =>
        amount >= 0 && amount <= 999_999_999.99m && decimal.Round(amount, 2) == amount;
}

public sealed class ClaimEvent
{
    public long Id { get; init; }
    public Guid ClaimId { get; init; }
    public required string Kind { get; init; }
    public required string Title { get; init; }
    public string? Remarks { get; init; }
    public ClaimStatus? FromStatus { get; init; }
    public ClaimStatus? ToStatus { get; init; }
    public decimal? Amount { get; init; }
    public string ChangedBy { get; init; } = "Demo adjuster";
    public DateTimeOffset ChangedAt { get; init; }
}

public sealed class ClaimDocument
{
    public long Id { get; init; }
    public Guid ClaimId { get; init; }
    public required string Name { get; init; }
    public required string ContentType { get; init; }
    public required byte[] Contents { get; init; }
    public int SizeBytes { get; init; }
    public DateTimeOffset UploadedAt { get; init; }
}

public sealed class RepairerMessage
{
    public long Id { get; init; }
    public Guid ClaimId { get; init; }
    public required string Recipient { get; init; }
    public required string Subject { get; init; }
    public required string Body { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class ClaimRuleException(string message) : Exception(message);
public sealed class ClaimConflictException(string message) : Exception(message);
