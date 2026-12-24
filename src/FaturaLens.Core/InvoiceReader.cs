using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace FaturaLens.Core;

public enum ReadError { NotXml, NotAnInvoice, TooLarge }

public sealed class InvoiceReadException(ReadError error, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ReadError Error { get; } = error;
}

/// <summary>Reads UBL 2.x invoices and credit notes.</summary>
public static class InvoiceReader
{
    private const long MaxCharacters = 20_000_000;
    private const string InvoiceNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string CreditNoteNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";

    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    // Invoices come from strangers: no DTDs, no external files, and a limit on size.
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxCharacters
    };

    public static Invoice Read(Stream stream)
    {
        using var reader = XmlReader.Create(stream, Settings);
        return Read(reader);
    }

    public static Invoice Parse(string xml)
    {
        using var text = new StringReader(xml);
        using var reader = XmlReader.Create(text, Settings);
        return Read(reader);
    }

    private static Invoice Read(XmlReader reader)
    {
        XElement root;
        try
        {
            root = XDocument.Load(reader).Root!;
        }
        catch (XmlException e) when (e.Message.Contains("MaxCharactersInDocument"))
        {
            throw new InvoiceReadException(ReadError.TooLarge, "The file is too large.", e);
        }
        catch (XmlException e)
        {
            throw new InvoiceReadException(ReadError.NotXml, $"The file is not valid XML: {e.Message}", e);
        }

        return (root.Name.LocalName, root.Name.NamespaceName) switch
        {
            ("Invoice", InvoiceNamespace) => new Mapper(root, isCreditNote: false).Map(),
            ("CreditNote", CreditNoteNamespace) => new Mapper(root, isCreditNote: true).Map(),
            _ => throw new InvoiceReadException(ReadError.NotAnInvoice,
                $"Expected a UBL Invoice or CreditNote but found <{root.Name.LocalName}>.")
        };
    }

    private sealed class Mapper(XElement root, bool isCreditNote)
    {
        private readonly List<UnreadableValue> _unreadable = [];

        public Invoice Map()
        {
            var customization = Text(root, "CustomizationID");
            var currency = Text(root, "DocumentCurrencyCode");
            var paymentMeans = root.Elements(Cac + "PaymentMeans").ToList();
            var terms = root.Element(Cac + "PaymentTerms");
            var totals = root.Element(Cac + "LegalMonetaryTotal");

            return new Invoice
            {
                Format = DetectFormat(customization),
                IsCreditNote = isCreditNote,
                CustomizationId = customization,
                ProfileId = Text(root, "ProfileID"),
                Number = Text(root, "ID"),
                Uuid = Text(root, "UUID"),
                IssueDate = Date(root, "IssueDate"),
                DueDate = Date(root, "DueDate")
                          ?? paymentMeans.Select(p => Date(p, "PaymentDueDate")).FirstOrDefault(d => d is not null)
                          ?? Date(terms, "PaymentDueDate"),
                TypeCode = Text(root, isCreditNote ? "CreditNoteTypeCode" : "InvoiceTypeCode"),
                Currency = currency,
                ExchangeRate = Number(root.Element(Cac + "PricingExchangeRate"), "CalculationRate"),
                BuyerReference = Text(root, "BuyerReference"),
                OrderReference = Text(root.Element(Cac + "OrderReference"), "ID"),
                PaymentTerms = Text(terms, "Note"),
                PaymentAccounts = paymentMeans
                    .Select(p => Text(p.Element(Cac + "PayeeFinancialAccount"), "ID"))
                    .OfType<string>().Distinct().ToList(),
                Notes = root.Elements(Cbc + "Note").Select(n => n.Value.Trim()).Where(n => n.Length > 0).ToList(),
                Seller = MapParty("AccountingSupplierParty"),
                Buyer = MapParty("AccountingCustomerParty"),
                Lines = root.Elements(Cac + (isCreditNote ? "CreditNoteLine" : "InvoiceLine")).Select(MapLine).ToList(),
                Taxes = MapTaxes(root, "TaxTotal", currency),
                WithheldTaxes = MapTaxes(root, "WithholdingTaxTotal", currency),
                Totals = new Totals
                {
                    LineExtension = Number(totals, "LineExtensionAmount"),
                    Allowances = Number(totals, "AllowanceTotalAmount"),
                    Charges = Number(totals, "ChargeTotalAmount"),
                    TaxExclusive = Number(totals, "TaxExclusiveAmount"),
                    TaxInclusive = Number(totals, "TaxInclusiveAmount"),
                    Prepaid = Number(totals, "PrepaidAmount"),
                    Rounding = Number(totals, "PayableRoundingAmount"),
                    Payable = Number(totals, "PayableAmount")
                },
                Unreadable = _unreadable
            };
        }

        private static InvoiceFormat DetectFormat(string? customization)
        {
            if (customization is null) return InvoiceFormat.OtherUbl;
            bool Has(string part) => customization.Contains(part, StringComparison.OrdinalIgnoreCase);

            if (customization.StartsWith("TR", StringComparison.OrdinalIgnoreCase)) return InvoiceFormat.UblTr;
            if (Has("CIUS-RO")) return InvoiceFormat.CiusRo;
            if (Has("xrechnung")) return InvoiceFormat.XRechnung;
            if (Has("peppol.eu:2017:poacc:billing")) return InvoiceFormat.Peppol;
            return Has("urn:cen.eu:en16931") ? InvoiceFormat.En16931 : InvoiceFormat.OtherUbl;
        }

        private Party MapParty(string element)
        {
            var party = root.Element(Cac + element)?.Element(Cac + "Party");
            var address = party?.Element(Cac + "PostalAddress");
            var country = address?.Element(Cac + "Country");
            var contact = party?.Element(Cac + "Contact");
            var person = party?.Element(Cac + "Person");
            var (taxId, scheme) = TaxIdOf(party);

            var personName = string.Join(' ', new[] { Text(person, "FirstName"), Text(person, "FamilyName") }.OfType<string>());
            var street = string.Join(' ', new[] { Text(address, "StreetName"), Text(address, "BuildingNumber") }.OfType<string>());
            var city = string.Join(' ', new[] { Text(address, "PostalZone"), Text(address, "CityName") }.OfType<string>());
            var parts = new[]
            {
                street, Text(address, "AdditionalStreetName"), Text(address, "CitySubdivisionName"), city,
                Text(country, "Name") ?? Text(country, "IdentificationCode")
            };

            return new Party
            {
                Name = Text(party?.Element(Cac + "PartyLegalEntity"), "RegistrationName")
                       ?? Text(party?.Element(Cac + "PartyName"), "Name")
                       ?? (personName.Length > 0 ? personName : null),
                TaxId = taxId,
                TaxIdScheme = scheme,
                TaxOffice = Text(party?.Element(Cac + "PartyTaxScheme")?.Element(Cac + "TaxScheme"), "Name"),
                EndpointId = Text(party, "EndpointID"),
                Address = string.Join(", ", parts.Where(p => !string.IsNullOrEmpty(p))),
                CountryCode = Text(country, "IdentificationCode"),
                Email = Text(contact, "ElectronicMail"),
                Phone = Text(contact, "Telephone")
            };
        }

        /// <summary>Turkey keeps the tax number in PartyIdentification, Europe in PartyTaxScheme.</summary>
        private static (string? Id, string? Scheme) TaxIdOf(XElement? party)
        {
            if (party is null) return (null, null);

            foreach (var id in party.Elements(Cac + "PartyIdentification").Elements(Cbc + "ID"))
            {
                if (id.Attribute("schemeID")?.Value is "VKN" or "TCKN")
                    return (id.Value.Trim(), id.Attribute("schemeID")!.Value);
            }

            var vat = party.Elements(Cac + "PartyTaxScheme")
                .Where(s => string.Equals(Text(s.Element(Cac + "TaxScheme"), "ID"), "VAT", StringComparison.OrdinalIgnoreCase))
                .Select(s => Text(s, "CompanyID"))
                .FirstOrDefault(id => id is not null);
            return vat is null ? (null, null) : (vat, "VAT");
        }

        private InvoiceLine MapLine(XElement line, int index)
        {
            var item = line.Element(Cac + "Item");
            var price = line.Element(Cac + "Price");
            var quantity = line.Element(Cbc + (isCreditNote ? "CreditedQuantity" : "InvoicedQuantity"));
            var adjustments = line.Elements(Cac + "AllowanceCharge").ToList();

            return new InvoiceLine
            {
                Id = Text(line, "ID") ?? (index + 1).ToString(CultureInfo.InvariantCulture),
                Name = Text(item, "Name") ?? Text(item, "Description"),
                Quantity = Number(quantity),
                UnitCode = quantity?.Attribute("unitCode")?.Value,
                UnitPrice = Number(price, "PriceAmount"),
                PriceBaseQuantity = Number(price, "BaseQuantity") is { } q and not 0 ? q : 1,
                Allowances = adjustments.Where(a => !IsCharge(a)).Sum(a => Number(a, "Amount") ?? 0),
                Charges = adjustments.Where(IsCharge).Sum(a => Number(a, "Amount") ?? 0),
                NetAmount = Number(line, "LineExtensionAmount"),
                TaxPercent = Number(item?.Element(Cac + "ClassifiedTaxCategory"), "Percent")
                             ?? line.Elements(Cac + "TaxTotal").Elements(Cac + "TaxSubtotal")
                                 .Select(s => Number(s, "Percent")).FirstOrDefault(p => p is not null)
            };
        }

        private static bool IsCharge(XElement adjustment) =>
            Text(adjustment, "ChargeIndicator") is "true" or "1";

        /// <summary>
        /// A European invoice may repeat its tax total in a second, accounting currency.
        /// Adding the two together would be wrong, so only the document currency is kept.
        /// </summary>
        private List<TaxTotal> MapTaxes(XElement parent, string element, string? currency) =>
            parent.Elements(Cac + element)
                .Where(t => currency is null
                            || t.Element(Cbc + "TaxAmount")?.Attribute("currencyID")?.Value is not { } c
                            || c == currency)
                .Select(t => new TaxTotal(Number(t, "TaxAmount"),
                    t.Elements(Cac + "TaxSubtotal").Select(MapSubtotal).ToList()))
                .ToList();

        private TaxSubtotal MapSubtotal(XElement subtotal)
        {
            var category = subtotal.Element(Cac + "TaxCategory");
            var scheme = category?.Element(Cac + "TaxScheme");
            return new TaxSubtotal(
                Number(subtotal, "TaxableAmount"),
                Number(subtotal, "TaxAmount"),
                Number(subtotal, "Percent") ?? Number(category, "Percent"),
                Text(scheme, "TaxTypeCode") ?? Text(category, "ID"),
                Text(scheme, "Name") ?? Text(scheme, "ID"));
        }

        private static string? Text(XElement? parent, string name)
        {
            var value = parent?.Element(Cbc + name)?.Value.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private decimal? Number(XElement? parent, string name) => Number(parent?.Element(Cbc + name));

        private decimal? Number(XElement? element)
        {
            var value = element?.Value.Trim();
            if (string.IsNullOrEmpty(value)) return null;

            // Thousands separators are not allowed in UBL, so "1,250.00" must not silently become a number.
            const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            if (decimal.TryParse(value, style, CultureInfo.InvariantCulture, out var number)) return number;

            Report(element!, value);
            return null;
        }

        private DateOnly? Date(XElement? parent, string name)
        {
            var value = Text(parent, name);
            if (value is null) return null;

            // xs:date allows a time zone after the date, for example 2026-12-24+03:00.
            if (value.Length is 10 or 11 or 16
                && DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;

            Report(parent!.Element(Cbc + name)!, value);
            return null;
        }

        private void Report(XElement element, string value)
        {
            var entry = new UnreadableValue(element.Name.LocalName, value);
            if (!_unreadable.Contains(entry)) _unreadable.Add(entry);
        }
    }
}
