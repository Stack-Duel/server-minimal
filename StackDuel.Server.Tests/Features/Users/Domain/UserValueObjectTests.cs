using StackDuel.Server.Features.Users.Domain.Exceptions;
using StackDuel.Server.Features.Users.Domain.ValueObjects;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests.Features.Users.Domain;

public sealed class UserValueObjectTests
{
    [Fact]
    public void ValueObjects_RenderTheirUnderlyingValue()
    {
        Assert.Equal("a bio", new Bio("a bio").ToString());
        Assert.Equal("player_one", new Username("player_one").ToString());
        Assert.Equal("https://example.com/a.png", new ImageUrl("https://example.com/a.png").ToString());
    }

    [Theory]
    [InlineData("Ada_1")]
    [InlineData("a")]
    [InlineData("abcdefghijklmnopqrst")]
    public void Username_AcceptsValidValues(string value)
    {
        var username = UsernameSut(value);

        Assert.Equal(value, username.Value);
        Assert.Equal(value, username.ToString());
        Assert.Equal(value, (string)username);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("abcdefghijklmnopqrstu")]
    [InlineData("bad name")]
    [InlineData("bad.name")]
    public void Username_RejectsInvalidValues(string? value)
    {
        Assert.Throws<InvalidUsernameException>(() => new Username(value!));
    }

    [Fact]
    public void Bio_AcceptsMaximumLength()
    {
        string value = new('x', Bio.MaxLength);

        var bio = BioSut(value);

        Assert.Equal(value, bio.Value);
        Assert.Equal(value, (string)bio);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Bio_RejectsEmptyValues(string? value)
    {
        Assert.Throws<InvalidBioException>(() => new Bio(value!));
    }

    [Fact]
    public void Bio_RejectsValueLongerThanMaximum()
    {
        string value = new('x', Bio.MaxLength + 1);

        Assert.Throws<InvalidBioException>(() => new Bio(value));
    }

    [Theory]
    [InlineData("http://example.com/avatar.png")]
    [InlineData("https://example.com/avatar.png")]
    public void ImageUrl_AcceptsAbsoluteHttpUrls(string value)
    {
        var imageUrl = ImageUrlSut(value);

        Assert.Equal(value, imageUrl.Value);
        Assert.Equal(value, imageUrl.ToString());
        Assert.Equal(value, (string)imageUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/avatar.png")]
    [InlineData("ftp://example.com/avatar.png")]
    public void ImageUrl_RejectsInvalidUrls(string? value)
    {
        Assert.Throws<InvalidImageUrlException>(() => new ImageUrl(value!));
    }

    [Fact]
    public void ImageUrl_RejectsValueLongerThanMaximum()
    {
        string value = $"https://example.com/{new string('x', ImageUrl.MaxLength)}";

        Assert.Throws<InvalidImageUrlException>(() => new ImageUrl(value));
    }

    private static Username UsernameSut(string value)
    {
        return new SutProvider<Username>().SetDependency(value, "value").Create().Sut;
    }

    private static Bio BioSut(string value)
    {
        return new SutProvider<Bio>().SetDependency(value, "value").Create().Sut;
    }

    private static ImageUrl ImageUrlSut(string value)
    {
        return new SutProvider<ImageUrl>().SetDependency(value, "value").Create().Sut;
    }
}
