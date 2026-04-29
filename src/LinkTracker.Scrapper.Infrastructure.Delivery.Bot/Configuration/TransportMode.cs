namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Configuration;

/// <summary>
/// Способ доставки обновлений в сервис бота.
/// </summary>
public enum TransportMode
{
    /// <summary>
    /// Синхронная отправка по HTTP.
    /// </summary>
    Http,

    /// <summary>
    /// Синхронная отправка по gRPC.
    /// </summary>
    Grpc,

    /// <summary>
    /// In-Memory заглушка.
    /// </summary>
    Stub,

    /// <summary>
    /// Асинхронная отправка без аутбокса.
    /// </summary>
    DirectKafka,

    /// <summary>
    /// Асинхронная отправка через outbox.
    /// </summary>
    OutboxKafka,

}
