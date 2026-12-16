using RabbitMQ.Client;

namespace FitTrack.Contracts.Messaging;

// Publisher and consumer must declare the queue with identical arguments, so both use this class.
public static class EmailQueueTopology
{
    private const string DeadLetterExchangeSuffix = ".dlx";
    private const string DeadLetterQueueSuffix = ".dead";

    public static string DeadLetterQueue(string queue) => queue + DeadLetterQueueSuffix;

    public static async Task DeclareAsync(IChannel channel, string queue, CancellationToken cancellationToken)
    {
        var deadLetterExchange = queue + DeadLetterExchangeSuffix;
        var deadLetterQueue = DeadLetterQueue(queue);

        await channel.ExchangeDeclareAsync(
            deadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            deadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            deadLetterQueue, deadLetterExchange, deadLetterQueue, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = deadLetterExchange,
                ["x-dead-letter-routing-key"] = deadLetterQueue,
            },
            cancellationToken: cancellationToken);
    }
}
