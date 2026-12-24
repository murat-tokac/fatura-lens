namespace FaturaLens.Core.Tests;

public class InvoiceReaderTests
{
    [Fact]
    public void Reads_a_Turkish_invoice()
    {
        var invoice = InvoiceReader.Parse(Samples.Xml(Samples.Turkish));

        Assert.Equal(InvoiceFormat.UblTr, invoice.Format);
        Assert.Equal("Örnek Tesis Hizmetleri A.Ş.", invoice.Seller.Name);
        Assert.Equal("VKN", invoice.Seller.TaxIdScheme);
        Assert.Equal("Osmangazi", invoice.Seller.TaxOffice);
        Assert.Equal(new DateOnly(2026, 12, 31), invoice.DueDate);
        Assert.Equal(2000m, invoice.TaxAmount);
        Assert.Equal(1800m, invoice.WithheldAmount);
        Assert.Equal(500m, invoice.Lines[0].Allowances);
        Assert.Equal(20m, invoice.Lines[0].TaxPercent);
    }

    [Fact]
    public void Reads_a_Peppol_invoice()
    {
        var invoice = InvoiceReader.Parse(Samples.Xml(Samples.Peppol));

        Assert.Equal(InvoiceFormat.Peppol, invoice.Format);
        Assert.Equal("Example Bikes BV", invoice.Seller.Name);
        Assert.Equal("VAT", invoice.Seller.TaxIdScheme);
        Assert.Equal(21m, invoice.Lines[0].TaxPercent);
        Assert.Equal(1536.70m, invoice.Totals.Payable);
    }

    [Fact]
    public void Uses_first_and_last_name_when_the_buyer_is_a_person()
    {
        var invoice = Samples.With(Samples.Turkish,
            "<cac:PartyName>\n        <cbc:Name>Kurgu Otomotiv Ltd. Şti.</cbc:Name>\n      </cac:PartyName>",
            "<cac:Person><cbc:FirstName>Ali</cbc:FirstName><cbc:FamilyName>Yılmaz</cbc:FamilyName></cac:Person>");

        Assert.Equal("Ali Yılmaz", invoice.Buyer.Name);
    }

    [Theory]
    [InlineData("urn:cen.eu:en16931:2017#compliant#urn:efactura.mfinante.ro:CIUS-RO:1.0.1", InvoiceFormat.CiusRo)]
    [InlineData("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", InvoiceFormat.XRechnung)]
    [InlineData("urn:cen.eu:en16931:2017", InvoiceFormat.En16931)]
    [InlineData("something-else", InvoiceFormat.OtherUbl)]
    public void Detects_the_format(string customization, InvoiceFormat expected)
    {
        var invoice = Samples.With(Samples.Peppol,
            "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0", customization);
        Assert.Equal(expected, invoice.Format);
    }

    [Fact]
    public void Ignores_a_tax_total_in_the_accounting_currency()
    {
        var invoice = Samples.With(Samples.Peppol, "<cac:LegalMonetaryTotal>",
            "<cac:TaxTotal><cbc:TaxAmount currencyID=\"SEK\">2900</cbc:TaxAmount></cac:TaxTotal><cac:LegalMonetaryTotal>");
        Assert.Equal(266.70m, invoice.TaxAmount);
    }

    [Theory]
    [InlineData("1,536.70")]
    [InlineData("1536,70")]
    [InlineData("abc")]
    public void Does_not_guess_badly_written_numbers(string value)
    {
        var invoice = Samples.With(Samples.Peppol,
            "<cbc:PayableAmount currencyID=\"EUR\">1536.70", $"<cbc:PayableAmount currencyID=\"EUR\">{value}");

        Assert.Null(invoice.Totals.Payable);
        Assert.Equal(["FL-01"], Samples.Rules(invoice));
    }

    [Theory]
    [InlineData("not xml", ReadError.NotXml)]
    [InlineData("<html/>", ReadError.NotAnInvoice)]
    [InlineData("<Invoice/>", ReadError.NotAnInvoice)]
    [InlineData("<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>", ReadError.NotXml)]
    public void Rejects_other_files(string xml, ReadError expected) =>
        Assert.Equal(expected, Assert.Throws<InvoiceReadException>(() => InvoiceReader.Parse(xml)).Error);

    [Fact]
    public void Rejects_a_huge_file()
    {
        var xml = $"<Invoice>{new string('a', 20_000_001)}</Invoice>";
        Assert.Equal(ReadError.TooLarge, Assert.Throws<InvoiceReadException>(() => InvoiceReader.Parse(xml)).Error);
    }
}
