using System.Globalization;
using FaturaLens.Core;

namespace FaturaLens.Web;

/// <summary>Everything on the page that changes with the language.</summary>
public sealed record Ui(bool Turkish)
{
    private static readonly NumberFormatInfo TurkishNumbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public string T(string english, string turkish) => Turkish ? turkish : english;

    public string Money(decimal? value) => Format(value, "#,##0.00");
    public string Number(decimal? value) => Format(value, "#,##0.####");
    public string Date(DateOnly? date) => date?.ToString(Turkish ? "dd.MM.yyyy" : "yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "–";
    public string Message(Finding finding) => Turkish ? finding.Turkish : finding.English;

    public string FormatName(InvoiceFormat format) => format switch
    {
        InvoiceFormat.UblTr => "e-Fatura (UBL-TR)",
        InvoiceFormat.Peppol => "Peppol BIS 3.0",
        InvoiceFormat.CiusRo => "RO e-Factura",
        InvoiceFormat.XRechnung => "XRechnung",
        InvoiceFormat.En16931 => "EN 16931",
        _ => "UBL"
    };

    public string Unit(string? code) => code switch
    {
        null => "",
        "C62" or "NIU" or "EA" or "H87" => T("pcs", "adet"),
        "HUR" => T("h", "saat"),
        "DAY" => T("days", "gün"),
        "MON" => T("months", "ay"),
        "KGM" => "kg",
        "LTR" => "L",
        "MTR" => "m",
        "MTK" => "m²",
        "KWH" => "kWh",
        _ => code
    };

    public string Error(ReadError error) => error switch
    {
        ReadError.NotXml => T("This is not a readable XML file.", "Bu dosya okunabilir bir XML değil."),
        ReadError.TooLarge => T("This file is too large (limit 20 MB).", "Dosya çok büyük (sınır 20 MB)."),
        _ => T("This XML is not a UBL invoice or credit note.", "Bu XML bir UBL faturası veya iade faturası değil.")
    };

    private string Format(decimal? value, string format) =>
        value?.ToString(format, Turkish ? TurkishNumbers : NumberFormatInfo.InvariantInfo) ?? "–";
}
