using Amazon.SQS;
using Amazon.SQS.Model;
using Shared.Abstractions.Interfaces;

namespace Shared.Providers.SQS;

public class SqsService : ISqsService
{
    private readonly IAmazonSQS _sqsClient;

    public SqsService(IAmazonSQS sqsClient)
    {
        _sqsClient = sqsClient ?? throw new ArgumentNullException(nameof(sqsClient));
    }

    public async Task SendMessageAsync(string queueUrl, string message)
    {
        if (string.IsNullOrWhiteSpace(queueUrl))
            throw new ArgumentException("Queue URL cannot be null or empty", nameof(queueUrl));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Message cannot be null or empty", nameof(message));

        try
        {
            var request = new SendMessageRequest
            {
                QueueUrl = queueUrl,
                MessageBody = message
            };

            await _sqsClient.SendMessageAsync(request);
        }
        catch (QueueDoesNotExistException ex)
        {
            throw new InvalidOperationException($"Queue '{queueUrl}' does not exist", ex);
        }
        catch (AmazonSQSException ex)
        {
            throw new InvalidOperationException($"Failed to send message to queue '{queueUrl}'", ex);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Error sending message to SQS: {ex.Message}", ex);
        }
    }

    public async Task<string> ReceiveMessageAsync(string queueUrl)
    {
        if (string.IsNullOrWhiteSpace(queueUrl))
            throw new ArgumentException("Queue URL cannot be null or empty", nameof(queueUrl));

        try
        {
            var request = new ReceiveMessageRequest
            {
                QueueUrl = queueUrl,
                MaxNumberOfMessages = 1,
                WaitTimeSeconds = 0
            };

            var response = await _sqsClient.ReceiveMessageAsync(request);

            if (response.Messages == null || response.Messages.Count == 0)
            {
                return null!;
            }

            // Delete the message after receiving it
            var message = response.Messages[0];
            await _sqsClient.DeleteMessageAsync(new DeleteMessageRequest
            {
                QueueUrl = queueUrl,
                ReceiptHandle = message.ReceiptHandle
            });

            return message.Body;
        }
        catch (QueueDoesNotExistException ex)
        {
            throw new InvalidOperationException($"Queue '{queueUrl}' does not exist", ex);
        }
        catch (AmazonSQSException ex)
        {
            throw new InvalidOperationException($"Failed to receive message from queue '{queueUrl}'", ex);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Error receiving message from SQS: {ex.Message}", ex);
        }
    }
}