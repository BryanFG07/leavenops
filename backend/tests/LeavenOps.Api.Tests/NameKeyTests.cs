using LeavenOps.Api.Shared.Text;

namespace LeavenOps.Api.Tests;

public class NameKeyTests
{
    [Theory]
    [InlineData("Azúcar", "azucar")]
    [InlineData("  Harina   de  Trigo ", "harina de trigo")]
    [InlineData("Relleno de PIÑA", "relleno de pina")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Key_ignores_case_accents_and_extra_spaces(string? input, string expected) =>
        Assert.Equal(expected, NameKey.From(input));

    [Fact]
    public void Clean_keeps_accents_and_case_but_collapses_spaces() =>
        Assert.Equal("Azúcar Glass", NameKey.Clean("  Azúcar \t Glass "));
}
