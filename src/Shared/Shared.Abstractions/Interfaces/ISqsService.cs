namespace Shared.Abstractions.Interfaces;

public interface ISqsService
{
    Task SendMessageAsync(string queueUrl, string message);
    Task<string> ReceiveMessageAsync(string queueUrl);
}