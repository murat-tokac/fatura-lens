namespace FaturaLens.Core;

public enum InvoiceFormat
{
    /// <summary>Turkish e-Fatura / e-Arşiv (UBL-TR).</summary>
    UblTr,
    /// <summary>Peppol BIS Billing 3.0.</summary>
    Peppol,
    /// <summary>Romanian e-Factura (CIUS-RO).</summary>
    CiusRo,
    /// <summary>German XRechnung in UBL syntax.</summary>
    XRechnung,
    /// <summary>Any other invoice that follows the European EN 16931 model.</summary>
    En16931,
    /// <summary>UBL 2.x without a profile this library knows.</summary>
    OtherUbl
}

public sealed record Invoice
{
    public required InvoiceFormat Format { get; init; }
    public required bool IsCreditNote { get; init; }
    public string? CustomizationId { get; init; }
    public string? ProfileId { get; init; }
    public string? Number { get; init; }
    public string? Uuid { get; init; }
    public DateOnly? IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? TypeCode { get; init; }
    public string? Currency { get; init; }
    public decimal? ExchangeRate { get; init; }
    public string? BuyerReference { get; init; }
    public string? OrderReference { get; init; }
    public string? PaymentTerms { get; init; }
    public IReadOnlyList<string> PaymentAccounts { get; init; } = [];
    public IReadOnlyList<string> Notes { get; init; } = [];
    public required Party Seller { get; init; }
    public required Party Buyer { get; init; }
    public IReadOnlyList<InvoiceLine> Lines { get; init; } = [];

    /// <summary>Tax totals in the document currency.</summary>
    public IReadOnlyList<TaxTotal> Taxes { get; init; } = [];

    /// <summary>Turkish tevkifat: the part of the VAT that the buyer pays directly to the state.</summary>
    public IReadOnlyList<TaxTotal> WithheldTaxes { get; init; } = [];

    public required Totals Totals { get; init; }

    /// <summary>Values that were present in the file but could not be read.</summary>
    public IReadOnlyList<UnreadableValue> Unreadable { get; init; } = [];

    public decimal TaxAmount => Taxes.Sum(t => t.Amount ?? 0);
    public decimal WithheldAmount => WithheldTaxes.Sum(t => t.Amount ?? 0);
}

public sealed record Party
{
    public string? Name { get; init; }
    public string? TaxId { get; init; }

    /// <summary>VKN, TCKN or VAT, depending on where the number was found.</summary>
    public string? TaxIdScheme { get; init; }
    public string? TaxOffice { get; init; }
    public string? EndpointId { get; init; }
    public string? Address { get; init; }
    public string? CountryCode { get; init; }
    public string? Email { get; init; }
    public string? Phone { get; init; }
}

public sealed record InvoiceLine
{
    public required string Id { get; init; }
    public string? Name { get; init; }
    public decimal? Quantity { get; init; }
    public string? UnitCode { get; init; }
    public decimal? UnitPrice { get; init; }

    /// <summary>The quantity that <see cref="UnitPrice"/> refers to. Almost always 1.</summary>
    public decimal PriceBaseQuantity { get; init; } = 1;
    public decimal Allowances { get; init; }
    public decimal Charges { get; init; }
    public decimal? NetAmount { get; init; }
    public decimal? TaxPercent { get; init; }
}

public sealed record TaxTotal(decimal? Amount, IReadOnlyList<TaxSubtotal> Subtotals);

public sealed record TaxSubtotal(decimal? TaxableAmount, decimal? TaxAmount, decimal? Percent, string? Code, string? Name);

public sealed record Totals
{
    public decimal? LineExtension { get; init; }
    public decimal? Allowances { get; init; }
    public decimal? Charges { get; init; }
    public decimal? TaxExclusive { get; init; }
    public decimal? TaxInclusive { get; init; }
    public decimal? Prepaid { get; init; }
    public decimal? Rounding { get; init; }
    public decimal? Payable { get; init; }
}

public sealed record UnreadableValue(string Element, string Value);
