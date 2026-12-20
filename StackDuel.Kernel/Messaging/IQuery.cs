namespace StackDuel.Kernel.Messaging;

public interface IQuery<out TResponse> : Mediator.IQuery<TResponse>;
