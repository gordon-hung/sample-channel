using SampleChannel.AppHost.Models;

namespace SampleChannel.AppHost;

public interface IMultipleDispatcher
{
	ValueTask PushCommandAsync(ChannelCommand command, CancellationToken cancellationToken = default);

	void ExtendExpiry(string application);
}
