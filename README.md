# Fatura Lens

[![CI](https://github.com/murat-tokac/fatura-lens/actions/workflows/ci.yml/badge.svg)](https://github.com/murat-tokac/fatura-lens/actions/workflows/ci.yml)

Opens an e-invoice XML file, shows it as a normal invoice and marks what is wrong with it.
It works with Turkish e-Fatura and with European invoices, in English and Turkish.

**[Open the app](https://murat-tokac.github.io/fatura-lens/)** or go straight to
[an invoice with mistakes](https://murat-tokac.github.io/fatura-lens/?sample=tr-with-mistakes).

![A Turkish invoice with five mistakes marked in red](src/FaturaLens.Web/wwwroot/preview.png)

Everything runs in the browser with Blazor WebAssembly. Invoices contain private data, so there is no
server and nothing is uploaded.

## Supported formats

| Format | Where it is used |
|---|---|
| UBL-TR (e-Fatura, e-Arşiv) | Türkiye |
| Peppol BIS Billing 3.0 | Belgium and other Peppol countries |
| CIUS-RO (e-Factura) | Romania |
| XRechnung, UBL syntax | Germany |
| Other EN 16931 or UBL 2.x invoices and credit notes | |

Turkish e-İrsaliye and the CII syntax (ZUGFeRD, Factur-X) are not supported.

## What it checks

- Required fields
- Quantity × price on every line, line totals, tax, and the amount to pay
- Turkish withheld VAT (tevkifat)
- Check digits of VKN, TCKN, IBAN and Belgian, German and Romanian VAT numbers
- Turkish invoice number and ETTN format
- Peppol electronic addresses and buyer reference

Where a check follows an official rule, the message shows its id, for example `BR-CO-16`.
Ids that start with `FL` are this project's own.

This is a readable subset of the official rules. It does not verify the e-signature and does not replace
official validation.

### One format, two habits

Both formats have a field called `LineExtensionAmount`. In a European invoice it is the total after line
discounts. Turkish invoices usually write the total before discounts there. A checker that only knows the
European rule reports correct Turkish invoices as wrong, so Fatura Lens accepts both for UBL-TR.

## Project layout

| Project | Responsibility |
|---|---|
| `FaturaLens.Core` | Reading, checking and CSV export. No dependencies |
| `FaturaLens.Web` | Blazor WebAssembly app |
| `FaturaLens.Cli` | The same checks from the command line |
| `FaturaLens.Core.Tests` | xUnit tests |

## Running it

Requires the .NET 10 SDK.

```
dotnet run --project src/FaturaLens.Web
dotnet test
dotnet run --project src/FaturaLens.Cli -- samples/tr-with-mistakes.xml
```

The command line tool accepts several files, `--tr` for Turkish messages and `--csv` for one row per
invoice line. It exits with 1 when an invoice has errors, so it can be used in a script.

Using the library:

```csharp
var invoice = InvoiceReader.Read(stream);
foreach (var finding in InvoiceChecker.Check(invoice))
    Console.WriteLine($"{finding.Rule}: {finding.English}");
```

## Testing against official samples

CI also runs the checker on the example invoices published in
[OpenPeppol/peppol-bis-invoice-3](https://github.com/OpenPeppol/peppol-bis-invoice-3). The only finding it
may report there is the placeholder IBAN that some of them use.

The invoices in `samples` use made-up companies and numbers.

## Related projects

- [einvoice-bridge](https://github.com/atg06/einvoice-bridge) converts between UBL-TR and Peppol (JavaScript)
- [UblTr](https://github.com/hkutluay/UblTr) creates UBL-TR documents (.NET)

## Türkçe

e-Fatura XML dosyasını normal bir fatura gibi gösterir ve hataları üzerinde işaretler. Toplamları, KDV'yi,
tevkifatı, VKN/TCKN'yi ve IBAN'ı kontrol eder. Dosyalar tarayıcıdan çıkmaz. Resmi doğrulamanın yerine
geçmez, e-imzayı kontrol etmez.

## License

MIT
