using HTC.OrderIntakeAPI.Models.Core;
using HTC.OrderIntakeAPI.Models.MiddleLayer;
using HTC.OrderIntakeAPI.Services;
using MediatR;

namespace HTC.OrderIntakeAPI.Operations;

public sealed record ProcessOrderMessageCommand(OrderMessage Message)
    : IRequest<ProcessMessageResult>;

public sealed class ProcessOrderMessageHandler(IOrderIntakeProcessor processor)
    : IRequestHandler<ProcessOrderMessageCommand, ProcessMessageResult>
{
    public Task<ProcessMessageResult> Handle(
        ProcessOrderMessageCommand request,
        CancellationToken cancellationToken) =>
        processor.ProcessAsync(request.Message, cancellationToken);
}
