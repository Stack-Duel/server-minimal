using NSubstitute;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests;

public interface IGreetingSource
{
    string Greeting { get; }
}

public sealed class Greeter(IGreetingSource source)
{
    public string Greet(string name) => $"{source.Greeting}, {name}";
}

public class SutProviderTests
{
    [Theory]
    [SutAutoData]
    public void Greet_UsesTheInjectedGreetingSource(SutProvider<Greeter> sutProvider, string name)
    {
        sutProvider.GetDependency<IGreetingSource>().Greeting.Returns("Hello");

        string greeting = sutProvider.Sut.Greet(name);

        Assert.Equal($"Hello, {name}", greeting);
    }

    [Theory]
    [InlineSutAutoData("Ada")]
    public void Greet_UsesTheInlineName(string name, SutProvider<Greeter> sutProvider)
    {
        sutProvider.GetDependency<IGreetingSource>().Greeting.Returns("Hi");

        string greeting = sutProvider.Sut.Greet(name);

        Assert.Equal("Hi, Ada", greeting);
    }
}
