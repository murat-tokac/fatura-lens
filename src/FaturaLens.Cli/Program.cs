using System.Text;
using FaturaLens.Core;

Console.OutputEncoding = Encoding.UTF8;

var turkish = args.Contains("--tr");
var csv = args.Contains("--csv");
var files = args.Where(a => !a.StartsWith("--")).ToList();
var unknown = args.FirstOrDefault(a => a.StartsWith("--") && a is not ("--tr" or "--csv"));

if (files.Count == 0 || unknown is not null)
{
    if (unknown is not null) Console.Error.WriteLine($"Unknown option: {unknown}");
    Console.Error.WriteLine("Usage: fatura-lens <invoice.xml> [more.xml ...] [--tr] [--csv]");
    return 2;
}

var hasErrors = false;
var unreadable = false;
var invoices = new List<(string File, Invoice Invoice)>();

foreach (var file in files)
{
    try
    {
        using var stream = File.OpenRead(file);
        invoices.Add((Path.GetFileName(file), InvoiceReader.Read(stream)));
    }
    catch (Exception e) when (e is InvoiceReadException or IOException or UnauthorizedAccessException)
    {
        unreadable = true;
        Console.Error.WriteLine($"{file}: {e.Message}");
    }
}

if (csv) Console.Out.Write(CsvExport.Write(invoices, decimalComma: turkish));

foreach (var (file, invoice) in invoices)
{
    var findings = InvoiceChecker.Check(invoice);
    hasErrors |= findings.Any(f => f.Severity == Severity.Error);
    if (csv) continue;

    Console.WriteLine($"{file}  {invoice.Format}  {invoice.Number}  {invoice.Totals.Payable} {invoice.Currency}");
    Console.WriteLine($"  {invoice.Seller.Name} -> {invoice.Buyer.Name}");
    if (findings.Count == 0) Console.WriteLine(turkish ? "  Sorun bulunmadı." : "  No problems found.");
    foreach (var f in findings)
        Console.WriteLine($"  {(f.Severity == Severity.Error ? "x" : "!")} [{f.Rule}] {(turkish ? f.Turkish : f.English)}");
}

return unreadable ? 2 : hasErrors ? 1 : 0;
