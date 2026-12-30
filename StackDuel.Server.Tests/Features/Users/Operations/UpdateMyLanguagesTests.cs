using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Operations.UpdateMyLanguages;

namespace StackDuel.Server.Tests.Features.Users.Operations;

public sealed class UpdateMyLanguagesTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(50, true)]
    [InlineData(51, false)]
    public void Validator_LimitsHowManyLanguagesCanBeSaved(int count, bool isValid)
    {
        string[] languages = [.. Enumerable.Range(0, count).Select(index => $"language-{index}")];

        Assert.Equal(isValid, Validate(languages).IsValid);
    }

    [Fact]
    public void Validator_RejectsRepeatedLanguages()
    {
        var error = Assert.Single(Validate(["python", "python"]).Errors);

        Assert.Equal("Languages", error.PropertyName);
        Assert.Equal("Each language can only be listed once.", error.ErrorMessage);
    }

    [Fact]
    public void Validator_RejectsAMissingList()
    {
        Assert.Equal("Languages", Assert.Single(Validate(null).Errors).PropertyName);
    }

    private static FluentValidation.Results.ValidationResult Validate(string[]? languages) =>
        new UpdateMyLanguagesValidator().Validate(
            new UpdateMyLanguagesCommand("auth0|user-1", new UpdateMyLanguagesRequest(languages))
        );
}
