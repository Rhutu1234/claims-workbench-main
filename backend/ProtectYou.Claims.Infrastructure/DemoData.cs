using Microsoft.EntityFrameworkCore;
using ProtectYou.Claims.Domain;
using static ProtectYou.Claims.Domain.ClaimStatus;

namespace ProtectYou.Claims.Infrastructure;

public static class DemoData
{
    private sealed record Example(string Name, string Title, string Market, ClaimType Type, ClaimStatus Status,
        decimal Amount, Priority Priority, string? Repairer, string Description);
    private static readonly Example[] Examples =
    [
        new("Amelia Tan", "Rear-end collision", "SG", ClaimType.Motor, UnderReview, 8450, Priority.High,
            "Harbour Auto Works", "The insured vehicle was struck from behind while stationary. The rear bumper and boot lid require inspection. The claimant reported no injuries."),
        new("Daniel Lim", "Storm damage to roof", "SG", ClaimType.Property, Submitted, 12600, Priority.High,
            "Meridian Property Services", "Heavy rain displaced roof tiles. Water entered the upstairs storage room. Temporary weatherproofing is in place."),
        new("Sofia Rahman", "Parking lot impact", "MY", ClaimType.Motor, AwaitingRepairer, 7200, Priority.Normal,
            "Cedar Motor Repairs", "A parked vehicle was damaged along the passenger-side door. The repairer is preparing a parts and labour estimate."),
        new("Maya Chen", "Burst pipe and water damage", "HK", ClaimType.Property, UnderReview, 48200, Priority.High,
            "Peak Restoration", "A failed pipe damaged flooring and cabinetry. The claimant isolated the water supply and provided photographs."),
        new("Noah Williams", "Windscreen replacement", "AU", ClaimType.Motor, Approved, 980, Priority.Normal,
            "Banksia Auto Glass", "A road stone cracked the windscreen. The approved amount is pending settlement."),
        new("Niran Srisai", "Vehicle theft", "TH", ClaimType.Motor, Submitted, 325000, Priority.High,
            null, "The insured vehicle was reported stolen. The police report reference is pending and recovery has not been confirmed."),
        new("Isla Patel", "Fence damage", "NZ", ClaimType.Property, Closed, 1740, Priority.Normal,
            "Kauri Property Repairs", "Wind damaged the boundary fence. The repairs and settlement are complete."),
        new("Evan Koh", "Side mirror damage", "SG", ClaimType.Motor, Submitted, 890, Priority.Normal,
            "Harbour Auto Works", "A passing vehicle struck the right side mirror. The vehicle is otherwise driveable."),
        new("Avery Wong", "Kitchen smoke damage", "HK", ClaimType.Property, Approved, 18800, Priority.Normal,
            "Peak Restoration", "A small appliance fire caused smoke damage in the kitchen. An initial payment has been recorded."),
        new("Hannah Wilson", "Hail damage to bonnet", "AU", ClaimType.Motor, AwaitingRepairer, 3300, Priority.Normal,
            "Banksia Panel Repairs", "Hail dented the bonnet and roof. A paintless dent repair estimate has been requested."),
        new("Marcus Lee", "Appliance breakdown", "MY", ClaimType.Property, Declined, 1420, Priority.Normal,
            null, "The reported mechanical breakdown was outside the cover terms. A decision note is on file."),
        new("Aroha Martin", "Garage door damage", "NZ", ClaimType.Property, UnderReview, 2450, Priority.Normal,
            "Kauri Property Repairs", "An impact damaged the garage door track and bottom panel. A contractor inspection is planned."),
        new("Pim Kittisak", "Vehicle flood damage", "TH", ClaimType.Motor, AwaitingRepairer, 62800, Priority.High,
            "Riverside Motor Works", "Standing water reached the floor of the vehicle. Drying and diagnostic estimates are pending."),
        new("Chloe Ng", "Damage to rear quarter panel", "SG", ClaimType.Motor, Closed, 2690, Priority.Normal,
            "Harbour Auto Works", "The panel repairs and settlement are complete."),
        new("Lucas Teo", "Water ingress in living room", "SG", ClaimType.Property, Approved, 9100, Priority.High,
            "Meridian Property Services", "Water entered beneath a sliding door. Drying has been completed and the repair settlement is pending."),
        new("Brianna Ong", "Broken window", "MY", ClaimType.Property, Submitted, 1120, Priority.Normal,
            null, "A fallen branch broke a window. The claimant has made the opening safe.")
    ];

    public static async Task SeedAsync(ClaimsDbContext db, CancellationToken cancellation)
    {
        if (await db.Policies.AnyAsync(cancellation)) return;
        var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < Examples.Length; index++)
        {
            var sample = Examples[index];
            var updated = now.AddHours(-2 - 13 * index);
            var loss = DateOnly.FromDateTime(updated.UtcDateTime).AddDays(-8);
            var policy = new Policy
            {
                Number = $"POL-{sample.Market}-{2101 + index}", MarketCode = sample.Market, Type = sample.Type,
                EffectiveDate = loss.AddYears(-1).AddMonths(2), ExpiryDate = loss.AddYears(1).AddMonths(-2),
                CoverageLimit = sample.Market == "TH" ? 1_000_000 : 100_000,
                Claimant = new Claimant
                {
                    FullName = sample.Name, Email = sample.Name.ToLowerInvariant().Replace(' ', '.') + "@example.test",
                    Phone = $"Demo extension {4100 + index}"
                }
            };
            var opened = sample.Status == Submitted ? updated : updated.AddDays(-3);
            var claim = Claim.Submit(policy, sample.Title, sample.Description, loss, sample.Amount, sample.Priority,
                sample.Repairer, opened, $"CLM-{1042 - index}");
            if (sample.Status != Submitted)
                claim.ChangeStatus(UnderReview, "Intake details reviewed.", null,
                    sample.Status == UnderReview ? updated : updated.AddDays(-2));
            if (sample.Status == AwaitingRepairer)
                claim.ChangeStatus(AwaitingRepairer, "Waiting for an itemised estimate.", null, updated);
            if (sample.Status == Declined)
                claim.ChangeStatus(Declined, "Reported loss is outside the policy terms.", null, updated);
            if (sample.Status is Approved or Closed)
            {
                var amount = sample.Amount * 0.9m;
                var partialPayment = index == 8;
                claim.ChangeStatus(Approved, "Reviewed the estimate and policy coverage.", amount,
                    sample.Status == Closed || partialPayment ? updated.AddDays(-1) : updated);
                if (partialPayment) claim.RecordPayment(5000, "Initial settlement", updated);
                if (sample.Status == Closed)
                {
                    claim.RecordPayment(amount, "Final settlement", updated.AddHours(-2));
                    claim.ChangeStatus(Closed, "Settlement complete.", null, updated);
                }
            }
            db.Claims.Add(claim);
        }
        await db.SaveChangesAsync(cancellation);
    }
}
