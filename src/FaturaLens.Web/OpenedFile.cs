using FaturaLens.Core;

namespace FaturaLens.Web;

public sealed record OpenedFile(string Name, Invoice? Invoice, IReadOnlyList<Finding> Findings, ReadError? Error)
{
    public int Errors => Findings.Count(f => f.Severity == Severity.Error);
    public int Warnings => Findings.Count - Errors;

    public static OpenedFile From(string name, Stream stream)
    {
        try
        {
            var invoice = InvoiceReader.Read(stream);
            return new OpenedFile(name, invoice, InvoiceChecker.Check(invoice), null);
        }
        catch (InvoiceReadException e)
        {
            return new OpenedFile(name, null, [], e.Error);
        }
    }
}
