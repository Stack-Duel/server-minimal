using AutoFixture;
using AutoFixture.AutoNSubstitute;
using AutoFixture.Xunit3;

namespace StackDuel.TestCommon.AutoFixture;

internal static class SutFixtureFactory
{
    internal static IFixture Create() =>
        new Fixture()
            .Customize(new AutoNSubstituteCustomization { ConfigureMembers = true })
            .Customize(new SutProviderCustomization());
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public class SutAutoDataAttribute : AutoDataAttribute
{
    public SutAutoDataAttribute()
        : base(SutFixtureFactory.Create) { }
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public class InlineSutAutoDataAttribute(params object[] values)
    : InlineAutoDataAttribute(SutFixtureFactory.Create, values);
