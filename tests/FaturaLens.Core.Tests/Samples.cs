namespace FaturaLens.Core.Tests;

internal static class Samples
{
    public const string Turkish = "tr-tevkifat.xml";
    public const string Broken = "tr-with-mistakes.xml";
    public const string Peppol = "peppol-invoice.xml";

    public static string Xml(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", name));

    /// <summary>Reads a sample after replacing one piece of it. Fails if that piece is not there.</summary>
    public static Invoice With(string name, string oldText, string newText)
    {
        var xml = Xml(name);
        Assert.Contains(oldText, xml);
        return InvoiceReader.Parse(xml.Replace(oldText, newText));
    }

    public static string[] Rules(Invoice invoice) => InvoiceChecker.Check(invoice).Select(f => f.Rule).ToArray();
}
