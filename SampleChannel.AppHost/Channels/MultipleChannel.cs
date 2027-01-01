using System.Diagnostics;

using Microsoft.Extensions.Options;

namespace SampleChannel.AppHost.Channels;

/// <summary>
/// One channel per key. It counts down every second and disposes itself when the expiry is not extended in time.
/// </summary>
internal class MultipleChannel(
	ILogger<MultipleChannel> logger,
	IOptions<ChannelSettingsOptions> options,
	IServiceProvider serviceProvider,
	string key) : CommandChannel(logger, serviceProvider, _ActivitySource)
{
	private static readonly ActivitySource _ActivitySource = new(name: typeof(MultipleChannel).FullName!);

	private int _expiry = options.Value.Expiry;
	private Timer? _timer;

	public string Key { get; } = key;

	public void ExtendExpiry()
	{
		_ = Interlocked.Exchange(ref _expiry, options.Value.Expiry);
	}

	protected override void OnPreparing()
	{
		_timer = new Timer(_ =>
		{
			_ = Interlocked.Decrement(ref _expiry);

			Logger.LogInformation("Key:{key} 倒數時間:{expiry}", Key, _expiry);

			if (_expiry <= 0)
				Dispose();
		}, null, 0, 1000);
	}

	protected override void OnDisposing()
	{
		Logger.LogInformation("Key:{key} 已經被釋放", Key);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_timer?.Dispose();
			_timer = null;
		}

		base.Dispose(disposing);
	}
}
