using System.ComponentModel.DataAnnotations;

namespace SampleChannel.AppHost.ViewModels;

public record MessageRequest
{
    [Required]
    public string Message { get; init; } = default!;
}
