using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

public sealed class WalletOperation
{
    private WalletOperation() { }

    public WalletOperation(Guid actorUserId, WalletOperationType operation, Guid idempotencyKey, byte[] requestHash,
        int fingerprintVersion, Guid resourceId, string outcomeCode, int httpStatus, int receiptVersion,
        DateTime completedAtUtc)
    {
        Id = Guid.NewGuid();
        ActorUserId = actorUserId;
        Operation = operation;
        IdempotencyKey = idempotencyKey;
        RequestHash = requestHash.ToArray();
        FingerprintVersion = fingerprintVersion;
        ResourceId = resourceId;
        OutcomeCode = outcomeCode;
        HttpStatus = httpStatus;
        ReceiptVersion = receiptVersion;
        CompletedAtUtc = completedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid ActorUserId { get; private set; }
    public WalletOperationType Operation { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public byte[] RequestHash { get; private set; } = [];
    public int FingerprintVersion { get; private set; }
    public Guid ResourceId { get; private set; }
    public string OutcomeCode { get; private set; } = null!;
    public int HttpStatus { get; private set; }
    public int ReceiptVersion { get; private set; }
    public DateTime CompletedAtUtc { get; private set; }
}
