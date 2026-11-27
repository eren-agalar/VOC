namespace VOC.Core.Models;

public sealed record EpgEntry(DateTimeOffset Start, DateTimeOffset End, string Title, string? Description);
