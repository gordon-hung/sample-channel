using System.Diagnostics;

namespace SampleChannel.AppHost.Channels;

/// <summary>
/// One channel for every request. It lives as long as the app.
/// </summary>
public class SingleChannel(
	ILogger<SingleChannel> logger,
	IServiceProvider serviceProvider) : CommandChannel(logger, serviceProvider, _ActivitySource)
{
	private static readonly ActivitySource _ActivitySource = new(name: typeof(SingleChannel).FullName!);
}
