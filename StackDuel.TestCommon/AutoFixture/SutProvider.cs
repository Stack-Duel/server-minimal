using System.Reflection;
using AutoFixture;
using AutoFixture.AutoNSubstitute;
using AutoFixture.Kernel;

namespace StackDuel.TestCommon.AutoFixture;

public interface ISutProvider
{
    Type SutType { get; }

    ISutProvider Create();
}

public class SutProvider<TSut> : ISutProvider
    where TSut : class
{
    private readonly IFixture _fixture;
    private readonly Dictionary<DependencyKey, object> _dependencies = [];

    public SutProvider()
        : this(new Fixture().Customize(new AutoNSubstituteCustomization { ConfigureMembers = true })) { }

    public SutProvider(IFixture fixture) => _fixture = fixture;

    public Type SutType => typeof(TSut);

    public TSut Sut { get; private set; } = null!;

    public SutProvider<TSut> SetDependency<TDependency>(TDependency dependency, string parameterName = "")
    {
        _dependencies[new DependencyKey(typeof(TDependency), parameterName)] = dependency!;
        return this;
    }

    public TDependency GetDependency<TDependency>(string parameterName = "")
    {
        if (_dependencies.TryGetValue(new DependencyKey(typeof(TDependency), parameterName), out object? exact))
        {
            return (TDependency)exact;
        }

        var matches = _dependencies
            .Where(entry => entry.Key.Type == typeof(TDependency))
            .Select(entry => entry.Value)
            .Distinct()
            .ToList();

        return matches.Count switch
        {
            1 => (TDependency)matches[0],
            0 => throw new ArgumentException(
                $"{typeof(TSut).Name} takes no dependency of type {typeof(TDependency).Name}."
            ),
            _ => throw new ArgumentException(
                $"{typeof(TSut).Name} takes several dependencies of type {typeof(TDependency).Name}. Pass the constructor parameter name."
            ),
        };
    }

    public SutProvider<TSut> Create()
    {
        var constructor = GreediestConstructor();
        var context = new SpecimenContext(_fixture);
        object[] arguments = constructor
            .GetParameters()
            .Select(parameter => ResolveParameter(parameter, context))
            .ToArray();

        Sut = (TSut)constructor.Invoke(arguments);
        return this;
    }

    ISutProvider ISutProvider.Create() => Create();

    private object ResolveParameter(ParameterInfo parameter, SpecimenContext context)
    {
        var named = new DependencyKey(parameter.ParameterType, parameter.Name ?? "");
        if (_dependencies.TryGetValue(named, out object? existing))
        {
            return existing;
        }

        var unnamed = new DependencyKey(parameter.ParameterType, "");
        if (_dependencies.TryGetValue(unnamed, out object? shared))
        {
            return shared;
        }

        object created = context.Resolve(parameter.ParameterType);
        _dependencies[named] = created;
        _dependencies.TryAdd(unnamed, created);
        return created;
    }

    private static ConstructorInfo GreediestConstructor() =>
        typeof(TSut)
            .GetConstructors()
            .OrderByDescending(constructor => constructor.GetParameters().Length)
            .FirstOrDefault()
        ?? throw new InvalidOperationException($"{typeof(TSut).Name} has no public constructor.");

    private readonly record struct DependencyKey(Type Type, string ParameterName);
}
