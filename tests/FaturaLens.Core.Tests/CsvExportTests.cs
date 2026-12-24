namespace FaturaLens.Core.Tests;

public class CsvExportTests
{
    [Fact]
    public void Writes_one_row_per_line_with_a_decimal_comma()
    {
        var csv = CsvExport.Write([("a.xml", InvoiceReader.Parse(Samples.Xml(Samples.Peppol)))], decimalComma: true);
        var rows = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(3, rows.Length);
        Assert.StartsWith("\uFEFFFile;", rows[0]);
        Assert.EndsWith(";266,7;1536,7", rows[1]);
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("a;b", "\"a;b\"")]
    public void Escapes_text_from_the_invoice(string name, string expected)
    {
        var invoice = Samples.With(Samples.Peppol, "City bike", name);
        Assert.Contains($";{expected};", CsvExport.Write([("a.xml", invoice)], decimalComma: false));
    }
}
