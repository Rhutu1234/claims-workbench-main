using ProtectYou.Claims.Domain;
using Xunit;

namespace ProtectYou.Claims.Tests;

public sealed class WorkflowTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Loss = new(2026, 5, 20);
    private static readonly Policy Policy = new()
    {
        Number = "DEMO-POL", MarketCode = "SG", Type = ClaimType.Motor,
        EffectiveDate = new(2026, 1, 1), ExpiryDate = new(2026, 12, 31), CoverageLimit = 900,
        Claimant = new() { FullName = "Demo Claimant", Email = "demo@example.test", Phone = "Demo" }
    };

    [Fact]
    public void NewClaimUsesGuidDerivedNumberAndLeavesLongIdForDatabaseGeneration()
    {
        var claim = Create();
        Assert.Matches("^CLM-[0-9A-F]{12}$", claim.Number);
        Assert.Equal(0L, claim.Id);
    }

    [Fact]
    public void StatusChangeRecordsBothStatusesAndRemarks()
    {
        var claim = Create();
        claim.ChangeStatus(ClaimStatus.UnderReview, "Reviewed intake", null, Now.AddMinutes(1));
        var item = claim.History.Last();
        Assert.Equal(ClaimStatus.UnderReview, claim.Status);
        Assert.Equal(ClaimStatus.Submitted, item.FromStatus);
        Assert.Equal(ClaimStatus.UnderReview, item.ToStatus);
        Assert.Equal("Reviewed intake", item.Remarks);
    }

    [Fact]
    public void InvalidTransitionLeavesTheAggregateUntouched()
    {
        var claim = Create();
        Assert.Throws<ClaimConflictException>(() => claim.ChangeStatus(ClaimStatus.Closed, null, null, Now));
        Assert.Equal(ClaimStatus.Submitted, claim.Status);
        Assert.Single(claim.History);
    }

    [Fact]
    public void OutstandingFallsWithPaymentsAndRestrictsClosure()
    {
        var claim = Create();
        claim.ChangeStatus(ClaimStatus.UnderReview, null, null, Now);
        claim.ChangeStatus(ClaimStatus.Approved, "Cover confirmed", 900, Now);
        Assert.Equal(900, claim.Outstanding);
        claim.RecordPayment(400, null, Now);
        Assert.Equal(500, claim.Outstanding);
        Assert.Throws<ClaimRuleException>(() => claim.RecordPayment(501, null, Now));
        Assert.Throws<ClaimConflictException>(() => claim.ChangeStatus(ClaimStatus.Closed, null, null, Now));
        claim.RecordPayment(500, null, Now);
        claim.ChangeStatus(ClaimStatus.Closed, null, null, Now);
        Assert.Equal(0, claim.Outstanding);
        Assert.Equal(900, claim.PaidAmount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(901)]
    public void ApprovalRequiresAPositiveAmountWithinTheCoverageLimit(int amount)
    {
        var claim = Create();
        claim.ChangeStatus(ClaimStatus.UnderReview, null, null, Now);
        Assert.Throws<ClaimRuleException>(() => claim.ChangeStatus(ClaimStatus.Approved, "Decision note", amount, Now));
        Assert.Equal(ClaimStatus.UnderReview, claim.Status);
    }

    [Fact]
    public void RepairerWaitRequiresAnAssignedRepairer()
    {
        var claim = Create();
        claim.ChangeStatus(ClaimStatus.UnderReview, null, null, Now);
        Assert.DoesNotContain(ClaimStatus.AwaitingRepairer, claim.AllowedStatuses());
    }

    [Fact]
    public void ClaimCannotBeSubmittedOutsideThePolicyPeriod()
    {
        Assert.Throws<ClaimRuleException>(() => Claim.Submit(Policy, "Glass damage", "Broken glass",
            Policy.EffectiveDate.AddDays(-1), 1000, Priority.Normal, null, Now));
    }

    private static Claim Create() =>
        Claim.Submit(Policy, "Glass damage", "Broken glass", Loss, 1000, Priority.Normal, null, Now);
}
