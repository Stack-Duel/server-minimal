using Mediator;
using NSubstitute;
using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Users.Domain.Events;
using StackDuel.Server.Messaging;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests.Messaging;

public sealed class DomainEventDispatcherTests
{
    [Fact]
    public async Task DispatchAsync_PublishesEachEventInOrderWithCancellationToken()
    {
        var sutProvider = new SutProvider<DomainEventDispatcher>().Create();
        var publisher = sutProvider.GetDependency<IPublisher>();
        IDomainEvent first = new UserCreatedDomainEvent(Guid.NewGuid());
        IDomainEvent second = new UserAccessContextChangedDomainEvent("auth0|user-1");
        var cancellationToken = TestContext.Current.CancellationToken;

        await sutProvider.Sut.DispatchAsync([first, second], cancellationToken);

        await publisher.Received(1).Publish((object)first, cancellationToken);
        await publisher.Received(1).Publish((object)second, cancellationToken);
    }

    [Fact]
    public async Task DispatchAsync_WithNoEvents_DoesNotPublish()
    {
        var sutProvider = new SutProvider<DomainEventDispatcher>().Create();
        var publisher = sutProvider.GetDependency<IPublisher>();

        await sutProvider.Sut.DispatchAsync([], CancellationToken.None);

        Assert.Empty(publisher.ReceivedCalls());
    }
}
