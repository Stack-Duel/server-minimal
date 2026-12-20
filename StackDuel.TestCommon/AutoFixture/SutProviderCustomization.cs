using AutoFixture;
using AutoFixture.Kernel;

namespace StackDuel.TestCommon.AutoFixture;

public sealed class SutProviderCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Insert(0, new SutProviderSpecimenBuilder(fixture));
}

internal sealed class SutProviderSpecimenBuilder(IFixture fixture) : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type type || !type.IsGenericType || type.GetGenericTypeDefinition() != typeof(SutProvider<>))
        {
            return new NoSpecimen();
        }

        var sutProvider = (ISutProvider)Activator.CreateInstance(type, fixture)!;
        return sutProvider.Create();
    }
}
