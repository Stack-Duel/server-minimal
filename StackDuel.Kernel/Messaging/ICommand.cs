namespace StackDuel.Kernel.Messaging;

public interface ICommand<out TResponse> : Mediator.ICommand<TResponse>;
