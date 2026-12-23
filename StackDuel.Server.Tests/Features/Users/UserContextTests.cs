using System.Security.Claims;
using StackDuel.Server.Features.Users;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests.Features.Users;

public sealed class UserContextTests
{
    [Fact]
    public void UserContext_ExposesSubjectFromPrincipal()
    {
        var principal = Principal(isAuthenticated: true, sub: "auth0|user-1");
        var userContext = new SutProvider<UserContext>().SetDependency(principal, "principal").Create().Sut;

        Assert.Equal("auth0|user-1", userContext.Sub);
        Assert.True(userContext.IsAuthenticated);
        Assert.True(userContext.HasSubject);
    }

    [Fact]
    public void UserContext_ReportsMissingSubject()
    {
        var principal = Principal(isAuthenticated: true, sub: null);
        var userContext = new SutProvider<UserContext>().SetDependency(principal, "principal").Create().Sut;

        Assert.Null(userContext.Sub);
        Assert.True(userContext.IsAuthenticated);
        Assert.False(userContext.HasSubject);
    }

    [Fact]
    public void UserContext_ReportsNothingWithoutAPrincipal()
    {
        var userContext = new SutProvider<UserContext>()
            .SetDependency<ClaimsPrincipal?>(null, "principal")
            .Create()
            .Sut;

        Assert.Null(userContext.Sub);
        Assert.False(userContext.IsAuthenticated);
        Assert.False(userContext.HasSubject);
    }

    [Fact]
    public void UserContext_ReportsNothingForAPrincipalWithoutAnIdentity()
    {
        var userContext = new SutProvider<UserContext>()
            .SetDependency<ClaimsPrincipal?>(new ClaimsPrincipal(), "principal")
            .Create()
            .Sut;

        Assert.False(userContext.IsAuthenticated);
        Assert.False(userContext.HasSubject);
    }

    [Fact]
    public void UserContext_ReportsUnauthenticatedPrincipal()
    {
        var principal = Principal(isAuthenticated: false, sub: "auth0|user-1");
        var userContext = new SutProvider<UserContext>().SetDependency(principal, "principal").Create().Sut;

        Assert.False(userContext.IsAuthenticated);
        Assert.True(userContext.HasSubject);
    }

    private static ClaimsPrincipal Principal(bool isAuthenticated, string? sub)
    {
        ClaimsIdentity identity = new(sub is null ? [] : [new Claim("sub", sub)], isAuthenticated ? "test" : null);
        return new ClaimsPrincipal(identity);
    }
}
