using SAFTValidator.Application.D394;

public sealed class D394TransactionTypeClassifierTests
{
    private static string Classify(TransactionDirection direction, string? analytic = null, string? partner = null,
        bool services = false, bool reverseCharge = false, bool cashAccounting = false,
        decimal vatRate = 19, string? existingType = null) =>
        TransactionTypeClassifier.Classify(direction, new(analytic, partner, services, reverseCharge,
            cashAccounting, vatRate, existingType));

    [Theory]
    [InlineData(0, "2")]
    [InlineData(19, "1")]
    [InlineData(-1, "1")]
    public void Purchase_partner_type_is_derived_from_vat_rate(decimal rate, string expected) =>
        Assert.Equal(expected, TransactionTypeClassifier.PurchasePartnerType(rate));

    [Theory]
    [InlineData("01", false, "A")]
    [InlineData("01", true, "S")]
    [InlineData("05", false, "A")]
    [InlineData("05", true, "S")]
    [InlineData("02", false, "X")]
    [InlineData("06", false, "X")]
    public void Purchase_analytic_rules_precede_flags(string analytic, bool services, string expected) =>
        Assert.Equal(expected, Classify(TransactionDirection.Purchase, analytic, services: services,
            reverseCharge: true, cashAccounting: true));

    [Fact]
    public void Purchase_zero_rate_nonpayer_rule_is_unconditional_and_first() =>
        Assert.Equal("N", Classify(TransactionDirection.Purchase, "01", "2", true, true, true, 0));

    [Fact]
    public void Purchase_reverse_charge_precedes_cash_accounting_and_fallback()
    {
        Assert.Equal("C", Classify(TransactionDirection.Purchase, reverseCharge: true, cashAccounting: true));
        Assert.Equal("AI", Classify(TransactionDirection.Purchase, cashAccounting: true));
        Assert.Equal("A", Classify(TransactionDirection.Purchase, existingType: " "));
    }

    [Theory]
    [InlineData("01", false, "L")]
    [InlineData("01", true, "P")]
    [InlineData("05", true, "L")]
    [InlineData("02", false, "L")]
    [InlineData("06", false, "L")]
    public void Sale_analytic_rules_precede_fallback(string analytic, bool services, string expected) =>
        Assert.Equal(expected, Classify(TransactionDirection.Sale, analytic, services: services));

    [Fact]
    public void Sale_reverse_charge_precedes_analytic_rules() =>
        Assert.Equal("V", Classify(TransactionDirection.Sale, "01", reverseCharge: true));

    [Fact]
    public void Comparisons_are_exact_and_existing_nonempty_type_is_preserved()
    {
        Assert.Throws<ArgumentException>(() => Classify(TransactionDirection.Purchase, "0100123"));
        Assert.Equal("custom", Classify(TransactionDirection.Purchase, "01", existingType: "custom"));
    }
}
