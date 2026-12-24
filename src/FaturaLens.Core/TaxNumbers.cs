namespace FaturaLens.Core;

/// <summary>Check digits only: a number that passes can still belong to nobody.</summary>
public static class TaxNumbers
{
    /// <summary>Turkish company tax number (10 digits).</summary>
    public static bool IsVkn(string value)
    {
        if (!IsDigits(value, 10)) return false;

        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            var shifted = (value[i] - '0' + 9 - i) % 10;
            if (shifted == 0) continue;
            var weighted = shifted * (1 << (9 - i)) % 9;
            sum += weighted == 0 ? 9 : weighted;
        }
        return (10 - sum % 10) % 10 == value[9] - '0';
    }

    /// <summary>Turkish citizen number (11 digits).</summary>
    public static bool IsTckn(string value)
    {
        if (!IsDigits(value, 11) || value[0] == '0') return false;

        int odd = 0, even = 0;
        for (var i = 0; i < 9; i++)
        {
            if (i % 2 == 0) odd += value[i] - '0';
            else even += value[i] - '0';
        }
        var tenth = ((odd * 7 - even) % 10 + 10) % 10;
        return tenth == value[9] - '0' && (odd + even + tenth) % 10 == value[10] - '0';
    }

    /// <summary>
    /// Checks a VAT number that starts with a country code.
    /// Returns null when the check digit rule of that country is not implemented.
    /// </summary>
    public static bool? IsVat(string value)
    {
        var id = value.Replace(" ", "").Replace(".", "").ToUpperInvariant();
        if (id.Length < 3) return false;

        var number = id[2..];
        return id[..2] switch
        {
            "BE" => IsBelgian(number),
            "DE" => IsGerman(number),
            "RO" => IsRomanian(number),
            "TR" => IsVkn(number),
            _ => null
        };
    }

    public static bool IsIban(string value)
    {
        var iban = value.Replace(" ", "").ToUpperInvariant();
        if (iban.Length is < 15 or > 34 || !iban.All(char.IsAsciiLetterOrDigit)) return false;

        var remainder = 0;
        foreach (var c in iban[4..] + iban[..4])
        {
            remainder = char.IsAsciiDigit(c)
                ? (remainder * 10 + (c - '0')) % 97
                : (remainder * 100 + (c - 'A' + 10)) % 97;
        }
        return remainder == 1;
    }

    /// <summary>True when the text has the shape of an IBAN, even if its check digits are wrong.</summary>
    public static bool LooksLikeIban(string value)
    {
        var iban = value.Replace(" ", "");
        return iban.Length >= 15 && char.IsAsciiLetter(iban[0]) && char.IsAsciiLetter(iban[1])
               && char.IsAsciiDigit(iban[2]) && char.IsAsciiDigit(iban[3]);
    }

    private static bool IsBelgian(string n) =>
        IsDigits(n, 10) && 97 - int.Parse(n[..8]) % 97 == int.Parse(n[8..]);

    private static bool IsGerman(string n)
    {
        if (!IsDigits(n, 9)) return false;

        var product = 10;
        foreach (var c in n[..8])
        {
            var sum = (c - '0' + product) % 10;
            product = (sum == 0 ? 10 : sum) * 2 % 11;
        }
        return (11 - product) % 10 == n[8] - '0';
    }

    private static bool IsRomanian(string n)
    {
        if (n.Length is < 2 or > 10 || !n.All(char.IsAsciiDigit)) return false;

        const string weights = "753217532";
        var body = n[..^1].PadLeft(9, '0');
        var sum = 0;
        for (var i = 0; i < 9; i++) sum += (body[i] - '0') * (weights[i] - '0');
        return sum * 10 % 11 % 10 == n[^1] - '0';
    }

    private static bool IsDigits(string value, int length) =>
        value.Length == length && value.All(char.IsAsciiDigit);
}
