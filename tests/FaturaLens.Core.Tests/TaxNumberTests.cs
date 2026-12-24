namespace FaturaLens.Core.Tests;

public class TaxNumberTests
{
    [Theory]
    [InlineData("9205121120", true)] // from the public UBL-TR sample invoice
    [InlineData("9205121121", false)]
    [InlineData("920512112", false)]
    [InlineData("92051211A0", false)]
    public void Vkn(string value, bool valid) => Assert.Equal(valid, TaxNumbers.IsVkn(value));

    [Theory]
    [InlineData("10000000146", true)]
    [InlineData("10000000147", false)]
    [InlineData("01000000146", false)]
    [InlineData("1234567890", false)]
    public void Tckn(string value, bool valid) => Assert.Equal(valid, TaxNumbers.IsTckn(value));

    [Theory]
    [InlineData("BE0202239951", true)]
    [InlineData("BE0202239952", false)]
    [InlineData("DE136695976", true)]
    [InlineData("DE136695977", false)]
    [InlineData("RO18547290", true)]
    [InlineData("RO18547291", false)]
    [InlineData("TR9205121120", true)]
    [InlineData("FR12345678901", null)]
    [InlineData("X", false)]
    public void Vat(string value, bool? valid) => Assert.Equal(valid, TaxNumbers.IsVat(value));

    [Theory]
    [InlineData("GB82 WEST 1234 5698 7654 32", true)]
    [InlineData("TR330006100519786457841326", true)]
    [InlineData("TR330006100519786457841362", false)]
    [InlineData("TR33", false)]
    public void Iban(string value, bool valid) => Assert.Equal(valid, TaxNumbers.IsIban(value));
}
