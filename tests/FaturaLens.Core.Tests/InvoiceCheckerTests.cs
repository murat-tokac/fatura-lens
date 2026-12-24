namespace FaturaLens.Core.Tests;

public class InvoiceCheckerTests
{
    [Theory]
    [InlineData(Samples.Turkish)]
    [InlineData(Samples.Peppol)]
    public void Correct_invoices_have_no_findings(string sample) =>
        Assert.Empty(InvoiceChecker.Check(InvoiceReader.Parse(Samples.Xml(sample))));

    [Fact]
    public void Finds_every_mistake_in_the_broken_sample()
    {
        var findings = InvoiceChecker.Check(InvoiceReader.Parse(Samples.Xml(Samples.Broken)));

        Assert.Equal(
            ["BR-CO-16", "BR-CO-17", "FL-02", "FL-03", "PEPPOL-EN16931-R120"],
            findings.Select(f => f.Rule).Order(StringComparer.Ordinal));
        Assert.Contains(findings, f => f.Target == "line:2");
    }

    [Fact]
    public void Messages_use_the_number_format_of_their_language()
    {
        var findings = InvoiceChecker.Check(InvoiceReader.Parse(Samples.Xml(Samples.Broken)));
        var payable = findings.Single(f => f.Rule == "BR-CO-16");

        Assert.Contains("2175.00", payable.English);
        Assert.Contains("2.175,00", payable.Turkish);
    }

    [Theory]
    [InlineData("<cbc:LineExtensionAmount currencyID=\"EUR\">1270.00", "<cbc:LineExtensionAmount currencyID=\"EUR\">1271.00", "BR-CO-10")]
    [InlineData("<cbc:TaxInclusiveAmount currencyID=\"EUR\">1536.70", "<cbc:TaxInclusiveAmount currencyID=\"EUR\">1536.71", "BR-CO-15")]
    [InlineData("<cbc:PayableAmount currencyID=\"EUR\">1536.70", "<cbc:PayableAmount currencyID=\"EUR\">1563.70", "BR-CO-16")]
    [InlineData("<cbc:BuyerReference>PO-4471</cbc:BuyerReference>", "", "PEPPOL-EN16931-R003")]
    [InlineData("<cbc:ID>2026-0117</cbc:ID>", "", "BR-02")]
    [InlineData("<cbc:IssueDate>2026-12-01</cbc:IssueDate>", "", "BR-03")]
    [InlineData("Example Bikes BV", "", "BR-06")]
    public void Reports_a_single_mistake(string oldText, string newText, string rule) =>
        Assert.Contains(rule, Samples.Rules(Samples.With(Samples.Peppol, oldText, newText)));

    [Fact]
    public void Small_tax_difference_is_only_a_warning()
    {
        var invoice = Samples.With(Samples.Peppol, "266.70", "266.90");
        var finding = Assert.Single(InvoiceChecker.Check(invoice), f => f.Rule == "BR-CO-17");
        Assert.Equal(Severity.Warning, finding.Severity);
    }

    [Fact]
    public void Turkish_line_total_may_already_be_net_of_discounts()
    {
        var invoice = Samples.With(Samples.Turkish,
            "<cbc:LineExtensionAmount currencyID=\"TRY\">10500.00", "<cbc:LineExtensionAmount currencyID=\"TRY\">10000.00");
        Assert.Empty(InvoiceChecker.Check(invoice));
    }

    [Fact]
    public void Withheld_vat_must_be_deducted()
    {
        var invoice = Samples.With(Samples.Turkish,
            "<cbc:PayableAmount currencyID=\"TRY\">10200.00", "<cbc:PayableAmount currencyID=\"TRY\">12000.00");
        Assert.Equal(["BR-CO-16"], Samples.Rules(invoice));
    }

    [Fact]
    public void Withheld_vat_may_be_deducted_from_the_tax_inclusive_total()
    {
        var invoice = Samples.With(Samples.Turkish,
            "<cbc:TaxInclusiveAmount currencyID=\"TRY\">12000.00", "<cbc:TaxInclusiveAmount currencyID=\"TRY\">10200.00");
        Assert.Empty(InvoiceChecker.Check(invoice));
    }

    [Theory]
    [InlineData("ORN2026000000042", "ORN-42", "FL-TR-01")]
    [InlineData("7b0c4d52-3c1e-4f0a-9d55-2f6f0a4c1e11", "123", "FL-TR-02")]
    [InlineData(">TRY</cbc:DocumentCurrencyCode>", ">EUR</cbc:DocumentCurrencyCode>", "FL-TR-04")]
    public void Checks_Turkish_fields(string oldText, string newText, string rule) =>
        Assert.Contains(rule, Samples.Rules(Samples.With(Samples.Turkish, oldText, newText)));
}
