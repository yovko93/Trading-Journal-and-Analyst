using TradingCoach.Domain.Common;
using TradingCoach.Domain.Enums;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Domain.Entities;

public sealed class TradeScreenshot
{
    private TradeScreenshot()
    {
    }

    public TradeScreenshot(
        Guid tradeId,
        ScreenshotType screenshotType,
        string storagePath,
        string? originalFileName,
        string? contentType,
        long? fileSize,
        string? description,
        DateTimeOffset createdAt)
    {
        if (fileSize < 0)
        {
            throw new DomainValidationException("FileSize cannot be negative.");
        }

        Id = Guid.NewGuid();
        TradeId = Guard.NotEmpty(tradeId, nameof(tradeId));
        ScreenshotType = Guard.Defined(screenshotType, nameof(screenshotType));
        StoragePath = Guard.Required(storagePath, nameof(storagePath));
        OriginalFileName = Guard.Optional(originalFileName);
        ContentType = Guard.Optional(contentType);
        FileSize = fileSize;
        Description = Guard.Optional(description);
        CreatedAt = Guard.Utc(createdAt);
    }

    public Guid Id { get; private set; }

    public Guid TradeId { get; private set; }

    public Trade? Trade { get; private set; }

    public ScreenshotType ScreenshotType { get; private set; }

    public string StoragePath { get; private set; } = string.Empty;

    public string? OriginalFileName { get; private set; }

    public string? ContentType { get; private set; }

    public long? FileSize { get; private set; }

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
