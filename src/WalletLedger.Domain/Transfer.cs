namespace WalletLedger.Domain;

public sealed class Transfer
{
    public const int MaxReasonLength = 200;
    public const int MaxNoteLength = 500;

    private Transfer()
    {
        Currency = null!;
    }

    private Transfer(
        Guid sourceAccountId,
        Guid destinationAccountId,
        Money amount,
        Guid ledgerTransactionId,
        DateTimeOffset createdAt,
        TransferStatus status,
        string? flagReason)
    {
        Id = Guid.CreateVersion7();
        SourceAccountId = sourceAccountId;
        DestinationAccountId = destinationAccountId;
        AmountMinorUnits = amount.MinorUnits;
        Currency = amount.Currency;
        LedgerTransactionId = ledgerTransactionId;
        CreatedAt = createdAt;
        Status = status;
        FlagReason = flagReason;
    }

    public Guid Id { get; private set; }
    public Guid SourceAccountId { get; private set; }
    public Guid DestinationAccountId { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public Currency Currency { get; private set; }
    public Guid LedgerTransactionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public TransferStatus Status { get; private set; }
    public string? FlagReason { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public string? ReviewNote { get; private set; }
    public Guid? SettlementLedgerTransactionId { get; private set; }
    public Money Amount => Money.Of(AmountMinorUnits, Currency);
    public bool IsPendingReview => Status == TransferStatus.PendingReview;

    public static Transfer Create(
        Account source,
        Account destination,
        Money amount,
        Guid ledgerTransactionId,
        DateTimeOffset createdAt)
    {
        EnsureValid(source, destination, amount);

        return new Transfer(
            source.Id, destination.Id, amount, ledgerTransactionId, createdAt, TransferStatus.Completed, null);
    }

    public static Transfer CreateFlagged(
        Account source,
        Account destination,
        Money amount,
        Guid holdLedgerTransactionId,
        string flagReason,
        DateTimeOffset createdAt)
    {
        EnsureValid(source, destination, amount);
        var reason = NormalizeReason(flagReason);

        return new Transfer(
            source.Id, destination.Id, amount, holdLedgerTransactionId, createdAt, TransferStatus.PendingReview, reason);
    }

    public void Approve(
        Guid reviewerUserId, string? note, Guid settlementLedgerTransactionId, DateTimeOffset reviewedAt) =>
        Decide(TransferStatus.Completed, reviewerUserId, note, settlementLedgerTransactionId, reviewedAt);

    public void Reject(
        Guid reviewerUserId, string? note, Guid settlementLedgerTransactionId, DateTimeOffset reviewedAt) =>
        Decide(TransferStatus.Rejected, reviewerUserId, note, settlementLedgerTransactionId, reviewedAt);

    private void Decide(
        TransferStatus outcome,
        Guid reviewerUserId,
        string? note,
        Guid settlementLedgerTransactionId,
        DateTimeOffset reviewedAt)
    {
        EnsurePendingReview();
        var normalizedNote = NormalizeNote(note);

        Status = outcome;
        ReviewedByUserId = reviewerUserId;
        ReviewedAt = reviewedAt;
        ReviewNote = normalizedNote;
        SettlementLedgerTransactionId = settlementLedgerTransactionId;
    }

    private void EnsurePendingReview()
    {
        if (!IsPendingReview)
        {
            throw new InvalidTransferException("Only a transfer pending review can be decided.");
        }
    }

    private static void EnsureValid(Account source, Account destination, Money amount)
    {
        EnsureDifferentAccounts(source, destination);
        EnsurePositive(amount);
        EnsureCurrenciesMatch(source, destination, amount);
    }

    private static void EnsureDifferentAccounts(Account source, Account destination)
    {
        if (source.Id == destination.Id)
        {
            throw new InvalidTransferException("Source and destination accounts must differ.");
        }
    }

    private static void EnsurePositive(Money amount)
    {
        if (!amount.IsPositive)
        {
            throw new InvalidAmountException("Transfer amount must be positive.");
        }
    }

    private static void EnsureCurrenciesMatch(Account source, Account destination, Money amount)
    {
        if (amount.Currency != source.Currency)
        {
            throw new CurrencyMismatchException(source.Currency, amount.Currency);
        }

        if (amount.Currency != destination.Currency)
        {
            throw new CurrencyMismatchException(destination.Currency, amount.Currency);
        }
    }

    private static string NormalizeReason(string reason)
    {
        var trimmed = reason?.Trim();

        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxReasonLength)
        {
            throw new InvalidTransferException($"A flag reason of 1 to {MaxReasonLength} characters is required.");
        }

        return trimmed;
    }

    private static string? NormalizeNote(string? note)
    {
        var trimmed = note?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= MaxNoteLength
            ? trimmed
            : throw new InvalidTransferException($"A review note can have at most {MaxNoteLength} characters.");
    }
}