namespace HTC.OrderIntakeAPI.Services;

public interface IErrorLogWriter
{
    Task WriteAsync(
        Exception exception,
        HttpContext context,
        CancellationToken cancellationToken);
}
