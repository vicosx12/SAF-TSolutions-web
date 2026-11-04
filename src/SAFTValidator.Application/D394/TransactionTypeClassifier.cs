namespace SAFTValidator.Application.D394;

public enum TransactionDirection
{
    Purchase,
    Sale
}

public sealed record TransactionTypeInput(
    string? AnalyticPrefix,
    string? PartnerType,
    bool Services,
    bool ReverseCharge,
    bool CashAccounting,
    decimal VatRate = 0,
    string? ExistingType = null);

public static class TransactionTypeClassifier
{
    public static string PurchasePartnerType(decimal vatRate) => vatRate == 0 ? "2" : "1";

    public static string Classify(TransactionDirection direction, TransactionTypeInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (direction is not (TransactionDirection.Purchase or TransactionDirection.Sale))
            throw new ArgumentOutOfRangeException(nameof(direction));
        if (input.AnalyticPrefix is { Length: > 2 })
            throw new ArgumentException("The analytic prefix must contain at most two characters.", nameof(input));
        var type = input.ExistingType ?? "  ";
        bool Empty() => string.IsNullOrWhiteSpace(type);

        if (direction == TransactionDirection.Purchase)
        {
            if (input.PartnerType == "2" && input.VatRate == 0) type = "N";
            if (input.AnalyticPrefix == "01" && Empty()) type = input.Services ? "S" : "A";
            if (input.AnalyticPrefix == "05" && Empty()) type = input.Services ? "S" : "A";
            if (input.AnalyticPrefix == "02" && Empty()) type = "X";
            if (input.AnalyticPrefix == "06" && Empty()) type = "X";
            if (input.ReverseCharge && Empty()) type = "C";
            if (input.CashAccounting && Empty()) type = "AI";
            if (!input.ReverseCharge && Empty()) type = "A";
        }
        else
        {
            if (input.ReverseCharge && Empty()) type = "V";
            if (input.AnalyticPrefix == "01" && !input.Services && Empty()) type = "L";
            if (input.AnalyticPrefix == "01" && input.Services && Empty()) type = "P";
            if (input.AnalyticPrefix == "05" && Empty()) type = "L";
            if (input.AnalyticPrefix == "02" && Empty()) type = "L";
            if (input.AnalyticPrefix == "06" && Empty()) type = "L";
            if (!input.ReverseCharge && Empty()) type = "L";
        }

        return type;
    }
}
