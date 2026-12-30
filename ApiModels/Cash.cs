namespace PrepperApiModels;
// Public responses deliberately never contain a PIN or PIN hash.
public sealed record CashTotal(string Currency, decimal Amount);
public sealed record CashStashSummary(string Id, string Currency, decimal Amount, bool PinProtected, CashHintEnvelope? OfflineHint = null);
public sealed record CashOverview(CashTotal[] Totals, CashStashSummary[] Stashes,
    bool CanViewLocations, bool CanManageCash, bool CanManageAccess);
public sealed record CashLocationHint(string Hint)
{
    public override string ToString() => nameof(CashLocationHint);
}
public sealed record CashAccessMember(string UserId, string Name, bool CanViewCashLocations, bool IsOwner);
public sealed record CashAccessRequest(bool CanViewCashLocations);
public sealed record AdjustCashRequest(Guid RequestId, decimal Change);
// Classes avoid record-generated ToString methods that would expose PINs in diagnostics.
public sealed class CreateCashStashRequest
{
    public Guid RequestId { get; set; }
    public string Currency { get; set; } = "GBP";
    public decimal Amount { get; set; }
    public string Hint { get; set; } = "";
    public string? Pin { get; set; }
}
public sealed class RevealCashHintRequest
{
    public string? Pin { get; set; }
}


