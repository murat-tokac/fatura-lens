using System.Globalization;
using System.Text;

namespace FaturaLens.Core;

/// <summary>One row per invoice line, ready for Excel.</summary>
public static class CsvExport
{
    private static readonly string[] Header =
    [
        "File", "Format", "Number", "IssueDate", "Seller", "SellerTaxId", "Buyer", "BuyerTaxId", "Currency",
        "Line", "Item", "Quantity", "Unit", "UnitPrice", "TaxPercent", "NetAmount", "InvoiceTax", "InvoicePayable"
    ];

    /// <param name="decimalComma">Turkish and most European Excel versions expect 1,5 instead of 1.5.</param>
    public static string Write(IEnumerable<(string File, Invoice Invoice)> invoices, bool decimalComma)
    {
        // The byte order mark is what makes Excel read the file as UTF-8.
        var csv = new StringBuilder("\uFEFF").AppendJoin(';', Header).Append("\r\n");
        foreach (var (file, invoice) in invoices)
        {
            foreach (var line in invoice.Lines)
            {
                csv.AppendJoin(';',
                    Text(file), invoice.Format, Text(invoice.Number), invoice.IssueDate?.ToString("yyyy-MM-dd"),
                    Text(invoice.Seller.Name), Text(invoice.Seller.TaxId), Text(invoice.Buyer.Name), Text(invoice.Buyer.TaxId),
                    Text(invoice.Currency), Text(line.Id), Text(line.Name), Number(line.Quantity), Text(line.UnitCode),
                    Number(line.UnitPrice), Number(line.TaxPercent), Number(line.NetAmount),
                    Number(invoice.TaxAmount), Number(invoice.Totals.Payable)).Append("\r\n");
            }
        }
        return csv.ToString();

        string? Number(decimal? value)
        {
            var text = value?.ToString("0.########", CultureInfo.InvariantCulture);
            return decimalComma ? text?.Replace('.', ',') : text;
        }
    }

    private static string Text(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";

        // A cell that starts with one of these runs as a formula in Excel, and the text comes from a stranger.
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r') value = "'" + value;
        return value.AsSpan().IndexOfAny(";\"\r\n") < 0 ? value : $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
