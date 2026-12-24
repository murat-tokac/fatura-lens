using System.Globalization;

namespace FaturaLens.Core;

public enum Severity { Error, Warning }

/// <param name="Rule">Official rule id when the check follows one, otherwise an id starting with FL.</param>
/// <param name="Target">The part of the invoice the finding is about, for example "line:2" or "total:payable".</param>
public sealed record Finding(string Rule, Severity Severity, string Target, string English, string Turkish);

/// <summary>
/// Checks an invoice for missing fields, sums that do not add up and mistyped tax numbers.
/// This is a readable subset of the official rules, not a replacement for official validation.
/// </summary>
public static class InvoiceChecker
{
    private const decimal Cent = 0.01m;
    private const decimal LineTolerance = 0.02m; // the slack Peppol allows in R120
    private const string VatCode = "0015";
    private static readonly NumberFormatInfo TurkishNumbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public static IReadOnlyList<Finding> Check(Invoice invoice)
    {
        var findings = new List<Finding>();
        CheckUnreadable(invoice, findings);
        CheckRequired(invoice, findings);
        CheckLines(invoice, findings);
        CheckTaxes(invoice, findings);
        CheckTotals(invoice, findings);
        CheckIdentifiers(invoice, findings);

        if (invoice.Format == InvoiceFormat.UblTr) CheckTurkish(invoice, findings);
        if (invoice.Format == InvoiceFormat.Peppol) CheckPeppol(invoice, findings);

        return findings.OrderBy(f => f.Severity).ToList();
    }

    private static void CheckUnreadable(Invoice invoice, List<Finding> findings)
    {
        foreach (var (element, value) in invoice.Unreadable)
            findings.Add(Error("FL-01", "document",
                $"{element} contains \"{value}\", which is not a valid value. Numbers need a dot and no thousands separator, dates need YYYY-MM-DD.",
                $"{element} alanındaki \"{value}\" geçerli bir değer değil. Sayılar noktalı ve binlik ayraçsız, tarihler YYYY-AA-GG olmalı."));
    }

    private static void CheckRequired(Invoice invoice, List<Finding> findings)
    {
        Require("BR-02", "number", invoice.Number, "invoice number", "fatura numarası");
        Require("BR-04", "type", invoice.TypeCode, "invoice type", "fatura tipi");
        Require("BR-05", "currency", invoice.Currency, "currency", "para birimi");
        Require("BR-06", "seller", invoice.Seller.Name, "seller name", "satıcı adı");
        Require("BR-07", "buyer", invoice.Buyer.Name, "buyer name", "alıcı adı");

        if (invoice.IssueDate is null && invoice.Unreadable.All(u => u.Element != "IssueDate"))
            Require("BR-03", "date", null, "issue date", "fatura tarihi");

        if (IsEuropean(invoice))
        {
            Require("BR-09", "seller", invoice.Seller.CountryCode, "seller country code", "satıcı ülke kodu");
            Require("BR-11", "buyer", invoice.Buyer.CountryCode, "buyer country code", "alıcı ülke kodu");
        }

        if (invoice.Lines.Count == 0)
            findings.Add(Error("BR-16", "document", "The invoice has no lines.", "Faturada hiç satır yok."));

        void Require(string rule, string target, string? value, string english, string turkish)
        {
            if (string.IsNullOrEmpty(value))
                findings.Add(Error(rule, target, $"The {english} is missing.", $"Zorunlu alan eksik: {turkish}."));
        }
    }

    private static void CheckLines(Invoice invoice, List<Finding> findings)
    {
        foreach (var line in invoice.Lines)
        {
            if (line is not { Quantity: { } quantity, UnitPrice: { } price, NetAmount: { } net }) continue;

            var expected = quantity * (price / line.PriceBaseQuantity) + line.Charges - line.Allowances;
            if (Math.Abs(expected - net) <= LineTolerance) continue;

            findings.Add(Error("PEPPOL-EN16931-R120", $"line:{line.Id}",
                $"Line {line.Id}: quantity × price should give {Show(expected)}, but the line says {Show(net)}.",
                $"Satır {line.Id}: miktar × fiyat {ShowTurkish(expected)} etmeli, satırda {ShowTurkish(net)} yazıyor."));
        }
    }

    private static void CheckTaxes(Invoice invoice, List<Finding> findings)
    {
        foreach (var (total, withheld) in invoice.Taxes.Select(t => (t, false))
                     .Concat(invoice.WithheldTaxes.Select(t => (t, true))))
        {
            foreach (var part in total.Subtotals)
            {
                if (part is not { TaxableAmount: { } taxable, TaxAmount: { } tax, Percent: { } percent }) continue;

                var expected = Round(taxable * percent / 100);
                var difference = Math.Abs(expected - tax);
                if (difference <= LineTolerance) continue;

                // The official rule accepts a difference below 1, because tax may be rounded per line.
                var english = $"{percent.ToString("0.##", CultureInfo.InvariantCulture)}% of {Show(taxable)} is {Show(expected)}, but the tax says {Show(tax)}.";
                var turkish = $"{ShowTurkish(taxable)} üzerinden %{percent.ToString("0.##", CultureInfo.InvariantCulture)} vergi {ShowTurkish(expected)} eder, faturada {ShowTurkish(tax)} yazıyor.";
                findings.Add(difference >= 1
                    ? Error("BR-CO-17", withheld ? "withheld" : "tax", english, turkish)
                    : Warning("BR-CO-17", withheld ? "withheld" : "tax",
                        english + " This can be rounding.", turkish + " Yuvarlama farkı olabilir."));
            }

            if (total is { Amount: { } amount, Subtotals.Count: > 0 })
            {
                var sum = Round(total.Subtotals.Sum(s => s.TaxAmount ?? 0));
                if (Differs(sum, amount))
                    findings.Add(Error("BR-CO-14", withheld ? "withheld" : "tax",
                        $"The tax breakdown adds up to {Show(sum)}, but the tax total says {Show(amount)}.",
                        $"Vergi dökümünün toplamı {ShowTurkish(sum)}, vergi toplamında {ShowTurkish(amount)} yazıyor."));
            }
        }
    }

    private static void CheckTotals(Invoice invoice, List<Finding> findings)
    {
        var t = invoice.Totals;
        var turkish = invoice.Format == InvoiceFormat.UblTr;

        if (t.Payable is null && invoice.Unreadable.All(u => u.Element != "PayableAmount"))
            findings.Add(Error("BR-15", "total:payable", "The payable amount is missing.", "Zorunlu alan eksik: ödenecek tutar."));

        if (t.LineExtension is { } lines && invoice.Lines.Count > 0 && invoice.Lines.All(l => l.NetAmount is not null))
        {
            var net = Round(invoice.Lines.Sum(l => l.NetAmount!.Value));
            // Turkish invoices usually give this total before line discounts and list the discounts separately.
            var gross = Round(net + invoice.Lines.Sum(l => l.Allowances - l.Charges));
            if (Differs(net, lines) && !(turkish && !Differs(gross, lines)))
                findings.Add(Error("BR-CO-10", "total:lines",
                    $"The lines add up to {Show(net)}, but the line total says {Show(lines)}.",
                    $"Satırların toplamı {ShowTurkish(net)}, mal/hizmet toplamında {ShowTurkish(lines)} yazıyor."));
        }

        if (t is { LineExtension: { } extension, TaxExclusive: { } exclusive })
        {
            var expected = Round(extension - (t.Allowances ?? 0) + (t.Charges ?? 0));
            var alreadyNet = turkish && !Differs(extension, exclusive);
            if (Differs(expected, exclusive) && !alreadyNet)
                findings.Add(Problem("BR-CO-13", "total:exclusive",
                    $"Lines minus discounts plus charges is {Show(expected)}, but the total without tax says {Show(exclusive)}.",
                    $"Satırlar − iskonto + artırım {ShowTurkish(expected)} eder, vergiler hariç tutarda {ShowTurkish(exclusive)} yazıyor."));
        }

        // Some Turkish senders take the withheld tax out of the tax-inclusive total instead of the payable amount.
        var withheldEarly = turkish && invoice.WithheldAmount != 0
                            && t is { TaxExclusive: { } x1, TaxInclusive: { } x2 }
                            && !Differs(x1 + invoice.TaxAmount - invoice.WithheldAmount, x2);

        if (t is { TaxExclusive: { } withoutTax, TaxInclusive: { } withTax })
        {
            var expected = Round(withoutTax + invoice.TaxAmount);
            if (Differs(expected, withTax) && !withheldEarly)
                findings.Add(Problem("BR-CO-15", "total:inclusive",
                    $"Total without tax plus tax is {Show(expected)}, but the total with tax says {Show(withTax)}.",
                    $"Vergiler hariç tutar + vergi {ShowTurkish(expected)} eder, vergiler dahil tutarda {ShowTurkish(withTax)} yazıyor."));
        }

        if (t is { TaxInclusive: { } inclusive, Payable: { } payable })
        {
            var expected = Round(inclusive - (t.Prepaid ?? 0) + (t.Rounding ?? 0) - (withheldEarly ? 0 : invoice.WithheldAmount));
            if (Differs(expected, payable))
                findings.Add(Problem("BR-CO-16", "total:payable",
                    $"The amount to pay should be {Show(expected)}, but the invoice says {Show(payable)}.",
                    $"Ödenecek tutar {ShowTurkish(expected)} olmalı, faturada {ShowTurkish(payable)} yazıyor."));
        }

        // Turkish taxes other than VAT can be part of the VAT base or be deducted from the total,
        // so with them a different sum is a reason to look, not proof of a mistake.
        Finding Problem(string rule, string target, string english, string turkishText) =>
            turkish && invoice.Taxes.SelectMany(x => x.Subtotals).Any(s => s.Code is not null and not VatCode)
                ? Warning(rule, target, english, turkishText)
                : Error(rule, target, english, turkishText);
    }

    private static void CheckIdentifiers(Invoice invoice, List<Finding> findings)
    {
        CheckParty(invoice.Seller, "seller", "seller", "Satıcının");
        CheckParty(invoice.Buyer, "buyer", "buyer", "Alıcının");

        foreach (var account in invoice.PaymentAccounts.Where(TaxNumbers.LooksLikeIban).Where(a => !TaxNumbers.IsIban(a)))
            findings.Add(Error("FL-03", "payment",
                $"The IBAN {account} has a typo: its check digits do not match.",
                $"{account} IBAN'ında yazım hatası var: kontrol hanesi tutmuyor."));

        void CheckParty(Party party, string target, string english, string turkish)
        {
            if (party.TaxId is not { } id) return;

            var valid = party.TaxIdScheme switch
            {
                "VKN" => TaxNumbers.IsVkn(id),
                "TCKN" => TaxNumbers.IsTckn(id),
                _ => TaxNumbers.IsVat(id)
            };
            if (valid == false)
                findings.Add(Error("FL-02", target,
                    $"The {english}'s tax number {id} ({party.TaxIdScheme}) is not valid: wrong length or check digit.",
                    $"{turkish} vergi numarası {id} ({party.TaxIdScheme}) geçersiz: hane sayısı veya kontrol hanesi yanlış."));
        }
    }

    private static void CheckTurkish(Invoice invoice, List<Finding> findings)
    {
        if (invoice.Number is { } number && !IsTurkishNumber(number))
            findings.Add(Error("FL-TR-01", "number",
                $"Invoice number {number} should be 3 letters or digits, the year and 9 digits, for example ABC2026000000001.",
                $"Fatura numarası {number}, 3 harf/rakam + yıl + 9 rakam olmalı. Örnek: ABC2026000000001."));

        if (!Guid.TryParseExact(invoice.Uuid, "D", out _))
            findings.Add(Error("FL-TR-02", "uuid",
                "The ETTN (UUID) is missing or is not a valid UUID.",
                "ETTN (UUID) eksik veya geçerli bir UUID değil."));

        if (invoice.Seller.TaxId is null)
            findings.Add(Error("FL-TR-03", "seller", "The seller has no VKN or TCKN.", "Satıcının VKN veya TCKN bilgisi yok."));
        if (invoice.Buyer.TaxId is null)
            findings.Add(Error("FL-TR-03", "buyer", "The buyer has no VKN or TCKN.", "Alıcının VKN veya TCKN bilgisi yok."));

        if (invoice.Currency is not (null or "TRY") && invoice.ExchangeRate is null)
            findings.Add(Warning("FL-TR-04", "currency",
                $"The invoice is in {invoice.Currency} but has no exchange rate.",
                $"Fatura {invoice.Currency} cinsinden ama döviz kuru yazılmamış."));
    }

    private static void CheckPeppol(Invoice invoice, List<Finding> findings)
    {
        if (invoice.Seller.EndpointId is null)
            findings.Add(Error("PEPPOL-EN16931-R020", "seller",
                "The seller has no electronic address.", "Satıcının elektronik adresi (EndpointID) yok."));
        if (invoice.Buyer.EndpointId is null)
            findings.Add(Error("PEPPOL-EN16931-R010", "buyer",
                "The buyer has no electronic address.", "Alıcının elektronik adresi (EndpointID) yok."));
        if (invoice.BuyerReference is null && invoice.OrderReference is null)
            findings.Add(Error("PEPPOL-EN16931-R003", "reference",
                "A buyer reference or an order reference is required.",
                "Alıcı referansı veya sipariş numarası zorunlu."));
    }

    private static bool IsEuropean(Invoice invoice) =>
        invoice.Format is not (InvoiceFormat.UblTr or InvoiceFormat.OtherUbl);

    private static bool IsTurkishNumber(string number) =>
        number.Length == 16
        && number[..3].All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c))
        && number[3..].All(char.IsAsciiDigit)
        && number[3..5] == "20";

    private static bool Differs(decimal a, decimal b) => Math.Abs(a - b) >= Cent;
    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static string Show(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);
    private static string ShowTurkish(decimal value) => value.ToString("#,##0.00##", TurkishNumbers);

    private static Finding Error(string rule, string target, string english, string turkish) =>
        new(rule, Severity.Error, target, english, turkish);

    private static Finding Warning(string rule, string target, string english, string turkish) =>
        new(rule, Severity.Warning, target, english, turkish);
}
