using Testcontainers.Kafka;

namespace LinkTracker.Tests.Infrastructure;

public class KafkaFixture : IAsyncLifetime
{
    private static readonly Lock SyncRoot = new();
    private static KafkaContainer? _sharedContainer;
    private static Task? _sharedStartTask;
    private static int _shutdownHookRegistered;

    public string BootstrapServers
    {
        get
        {
            lock (SyncRoot)
            {
                return _sharedContainer?.GetBootstrapAddress()
                       ?? throw new InvalidOperationException("Kafka container don`t initialized yet");
            }
        }
    }

    public async Task InitializeAsync()
    {
        Task startTask;

        lock (SyncRoot)
        {
            if (_sharedContainer is null)
            {
                _sharedContainer = new KafkaBuilder("confluentinc/cp-kafka:7.8.0")
                    .WithKRaft()
                    .Build();
                _sharedStartTask = _sharedContainer.StartAsync();
                RegisterShutdownHook();
            }

            startTask = _sharedStartTask!;
        }

        await startTask;
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    private static void RegisterShutdownHook()
    {
        lock (SyncRoot)
        {
            if (_shutdownHookRegistered == 1)
            {
                return;
            }

            _shutdownHookRegistered = 1;

            AppDomain.CurrentDomain.ProcessExit += static (_, _) => DisposeSharedContainer();
        }
    }

    private static void DisposeSharedContainer()
    {
        KafkaContainer? containerToDispose;

        lock (SyncRoot)
        {
            containerToDispose = _sharedContainer;
            _sharedContainer = null;
            _sharedStartTask = null;
        }

        if (containerToDispose is null)
        {
            return;
        }

        containerToDispose.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
