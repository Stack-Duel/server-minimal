using StackDuel.Kernel.Results;

namespace StackDuel.Kernel.Tests;

public sealed class ResultTests
{
    [Fact]
    public void Success_PreservesValueAndMarksResultSuccessful()
    {
        var result = Result<string>.Success("value");

        Assert.True(result.IsSuccess);
        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("value", result.Value);
        Assert.Null(result.Message);
        Assert.Empty(result.ValidationErrors);
    }

    [Theory]
    [InlineData(ResultStatus.Invalid)]
    [InlineData(ResultStatus.NotFound)]
    [InlineData(ResultStatus.Unauthorized)]
    [InlineData(ResultStatus.Forbidden)]
    [InlineData(ResultStatus.Conflict)]
    [InlineData(ResultStatus.NotImplemented)]
    [InlineData(ResultStatus.Failure)]
    public void FailureResults_AreNotSuccessfulAndHaveNoValue(ResultStatus expectedStatus)
    {
        var result = CreateFailure(expectedStatus);

        Assert.False(result.IsSuccess);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Null(result.Value);
        Assert.NotNull(result.Message);
    }

    [Fact]
    public void Invalid_PreservesFieldErrors()
    {
        Dictionary<string, string[]> errors = new() { ["username"] = ["Username is required."] };

        var result = Result<string>.Invalid(errors);

        Assert.Equal("Request validation failed.", result.Message);
        Assert.Equal(errors, result.ValidationErrors);
    }

    [Fact]
    public void FailureFactories_UseTheirDefaultMessages()
    {
        Assert.Equal("Resource not found.", Result<string>.NotFound().Message);
        Assert.Equal("Authentication is required.", Result<string>.Unauthorized().Message);
        Assert.Equal("Access is forbidden.", Result<string>.Forbidden().Message);
        Assert.Equal("This operation is not implemented yet.", Result<string>.NotImplemented().Message);
        Assert.Equal("The operation failed.", Result<string>.Failure().Message);
    }

    private static Result<string> CreateFailure(ResultStatus status)
    {
        return status switch
        {
            ResultStatus.Invalid => Result<string>.Invalid(new Dictionary<string, string[]>()),
            ResultStatus.NotFound => Result<string>.NotFound(),
            ResultStatus.Unauthorized => Result<string>.Unauthorized(),
            ResultStatus.Forbidden => Result<string>.Forbidden(),
            ResultStatus.Conflict => Result<string>.Conflict("Conflict."),
            ResultStatus.NotImplemented => Result<string>.NotImplemented(),
            ResultStatus.Failure => Result<string>.Failure(),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };
    }
}
