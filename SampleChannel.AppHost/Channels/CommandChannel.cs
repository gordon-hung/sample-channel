using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;

using SampleChannel.AppHost.Models;

namespace SampleChannel.AppHost.Channels;

/// <summary>
/// A channel with one background consumer that stores the commands one at a time.
/// </summary>
public abstract class CommandChannel(
	ILogger logger,
	IServiceProvider serviceProvider,
	ActivitySource activitySource) : IDisposable, IAsyncDisposable
{
	private readonly Channel<ChannelCommand> _channel = Channel.CreateUnbounded<ChannelCommand>(
		new UnboundedChannelOptions
		{
			SingleReader = true
		});

	private readonly SemaphoreSlim _locker = new(1, 1);
	private readonly CancellationTokenSource _cancellationTokenSource = new();

	private Task? _backgroundTask;
	private bool _disposedValue;

	public event EventHandler? Disposed;

	protected ILogger Logger { get; } = logger;

	~CommandChannel()
	{
		// 請勿變更此程式碼。請將清除程式碼放入 'Dispose(bool disposing)' 方法
		Dispose(disposing: false);
	}

	public async ValueTask PrepareAsync(CancellationToken cancellationToken = default)
	{
		using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cancellationTokenSource.Token);

		if (_backgroundTask is not null)
			return;

		await _locker.WaitAsync(cts.Token).ConfigureAwait(false);

		try
		{
			if (_backgroundTask is not null)
				return;

			OnPreparing();

			_backgroundTask = Task.Run(
				() => ProcessCommandLoopAsync(_cancellationTokenSource.Token),
				_cancellationTokenSource.Token);
		}
		finally
		{
			_ = _locker.Release();
		}
	}

	public async ValueTask PushCommandAsync(ChannelCommand command, CancellationToken cancellationToken = default)
	{
		using var cts = CancellationTokenSource.CreateLinkedTokenSource(
			token1: cancellationToken,
			token2: _cancellationTokenSource.Token);

		await _channel.Writer.WriteAsync(
			item: command,
			cancellationToken: cts.Token).ConfigureAwait(false);
	}

	public ValueTask DisposeAsync()
	{
		Dispose(true);
		GC.SuppressFinalize(this);

		return ValueTask.CompletedTask;
	}

	public void Dispose()
	{
		OnDisposing();

		// 請勿變更此程式碼。請將清除程式碼放入 'Dispose(bool disposing)' 方法
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Runs once, before the background consumer starts.
	/// </summary>
	protected virtual void OnPreparing()
	{
	}

	/// <summary>
	/// Runs at the start of every <see cref="Dispose()"/> call.
	/// </summary>
	protected virtual void OnDisposing()
	{
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!_disposedValue)
		{
			if (disposing)
			{
				Disposed?.Invoke(this, EventArgs.Empty);
				_channel.Writer.Complete();
				_cancellationTokenSource.Cancel();
			}

			_cancellationTokenSource.Dispose();
			_disposedValue = true;
		}
	}

	private async Task ProcessCommandLoopAsync(CancellationToken cancellationToken = default)
	{
		await Task.Yield();

		var reader = _channel.Reader;
		while (await reader
			.WaitToReadAsync(cancellationToken)
			.ConfigureAwait(false))
		{
			if (reader.TryRead(out var command))
			{
				using var activity = activitySource.StartActivity(
					activitySource.Name,
					 ActivityKind.Internal,
					parentContext: default);
				try
				{
					Logger.LogInformation("{logInformation}",
						JsonSerializer.Serialize(new
						{
							LogAt = DateTime.Now.ToString("u"),
							Command = command
						}));

					await Task.Delay(
						TimeSpan.FromSeconds(1),
						cancellationToken)
						.ConfigureAwait(false);

					using (var scope = serviceProvider.CreateScope())
					{
						var channelRepo = scope.ServiceProvider.GetRequiredService<IChannelRepo>();
						await channelRepo.InsertAsync(
							command.Application,
							command.Message,
							command.Sequence,
							command.MessageAt,
							cancellationToken)
							.ConfigureAwait(false);
					}

					Logger.LogInformation("{logInformation}",
						JsonSerializer.Serialize(new
						{
							LogAt = DateTime.Now.ToString("u"),
							Message = "The task is completed."
						}));
				}
				catch (Exception ex)
				{
					Logger.LogError(ex, "{logError}",
						JsonSerializer.Serialize(new
						{
							LogAt = DateTime.Now.ToString("u"),
							Command = command
						}));
				}
			}
		}
	}
}
