namespace WalletLedger.Domain.Tests;

public class TransferReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reviewer = Guid.NewGuid();

    private static Account NewAccount() => Account.OpenForUser(Guid.NewGuid(), Currency.Usd);

    private static Money Usd(long minorUnits) => Money.Of(minorUnits, Currency.Usd);

    private static Transfer NewFlagged() =>
        Transfer.CreateFlagged(NewAccount(), NewAccount(), Usd(5_000), Guid.NewGuid(), "TooManyTransfers", Now);

    [Fact]
    public void CreateFlagged_StartsPendingWithReasonAndNoReview()
    {
        var transfer = NewFlagged();

        Assert.Equal(TransferStatus.PendingReview, transfer.Status);
        Assert.True(transfer.IsPendingReview);
        Assert.Equal("TooManyTransfers", transfer.FlagReason);
        Assert.Null(transfer.ReviewedAt);
        Assert.Null(transfer.ReviewedByUserId);
        Assert.Null(transfer.SettlementLedgerTransactionId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateFlagged_BlankReason_Throws(string reason)
    {
        Assert.Throws<InvalidTransferException>(() => Transfer.CreateFlagged(
            NewAccount(), NewAccount(), Usd(5_000), Guid.NewGuid(), reason, Now));
    }

    [Fact]
    public void CreateFlagged_SameAccount_Throws()
    {
        var account = NewAccount();

        Assert.Throws<InvalidTransferException>(() => Transfer.CreateFlagged(
            account, account, Usd(5_000), Guid.NewGuid(), "TooManyTransfers", Now));
    }

    [Fact]
    public void CreateFlagged_NonPositiveAmount_Throws()
    {
        Assert.Throws<InvalidAmountException>(() => Transfer.CreateFlagged(
            NewAccount(), NewAccount(), Money.Zero(Currency.Usd), Guid.NewGuid(), "TooManyTransfers", Now));
    }

    [Fact]
    public void Create_Normal_HasNoFlagOrReviewData()
    {
        var transfer = Transfer.Create(NewAccount(), NewAccount(), Usd(5_000), Guid.NewGuid(), Now);

        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Null(transfer.FlagReason);
        Assert.Null(transfer.ReviewedAt);
        Assert.Null(transfer.SettlementLedgerTransactionId);
    }

    [Fact]
    public void Approve_PendingTransfer_CompletesAndRecordsDecision()
    {
        var transfer = NewFlagged();
        var settlementId = Guid.NewGuid();

        transfer.Approve(Reviewer, "Looks fine", settlementId, Now.AddHours(1));

        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Equal(Reviewer, transfer.ReviewedByUserId);
        Assert.Equal(Now.AddHours(1), transfer.ReviewedAt);
        Assert.Equal("Looks fine", transfer.ReviewNote);
        Assert.Equal(settlementId, transfer.SettlementLedgerTransactionId);
    }

    [Fact]
    public void Reject_PendingTransfer_RejectsAndRecordsDecision()
    {
        var transfer = NewFlagged();
        var settlementId = Guid.NewGuid();

        transfer.Reject(Reviewer, "Suspicious pattern", settlementId, Now.AddHours(1));

        Assert.Equal(TransferStatus.Rejected, transfer.Status);
        Assert.Equal(Reviewer, transfer.ReviewedByUserId);
        Assert.Equal("Suspicious pattern", transfer.ReviewNote);
        Assert.Equal(settlementId, transfer.SettlementLedgerTransactionId);
    }

    [Fact]
    public void Approve_AlreadyApproved_Throws()
    {
        var transfer = NewFlagged();
        transfer.Approve(Reviewer, null, Guid.NewGuid(), Now);

        Assert.Throws<InvalidTransferException>(
            () => transfer.Approve(Reviewer, null, Guid.NewGuid(), Now.AddMinutes(1)));
    }

    [Fact]
    public void Reject_AfterApproval_ThrowsAndKeepsApproval()
    {
        var transfer = NewFlagged();
        transfer.Approve(Reviewer, null, Guid.NewGuid(), Now);

        Assert.Throws<InvalidTransferException>(
            () => transfer.Reject(Reviewer, null, Guid.NewGuid(), Now.AddMinutes(1)));
        Assert.Equal(TransferStatus.Completed, transfer.Status);
    }

    [Fact]
    public void Approve_AfterRejection_Throws()
    {
        var transfer = NewFlagged();
        transfer.Reject(Reviewer, null, Guid.NewGuid(), Now);

        Assert.Throws<InvalidTransferException>(
            () => transfer.Approve(Reviewer, null, Guid.NewGuid(), Now.AddMinutes(1)));
        Assert.Equal(TransferStatus.Rejected, transfer.Status);
    }

    [Fact]
    public void Approve_NormalCompletedTransfer_Throws()
    {
        var transfer = Transfer.Create(NewAccount(), NewAccount(), Usd(5_000), Guid.NewGuid(), Now);

        Assert.Throws<InvalidTransferException>(
            () => transfer.Approve(Reviewer, null, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Approve_NoteTooLong_ThrowsAndLeavesTransferPending()
    {
        var transfer = NewFlagged();
        var note = new string('x', Transfer.MaxNoteLength + 1);

        Assert.Throws<InvalidTransferException>(
            () => transfer.Approve(Reviewer, note, Guid.NewGuid(), Now));

        Assert.True(transfer.IsPendingReview);
        Assert.Null(transfer.ReviewedAt);
        Assert.Null(transfer.SettlementLedgerTransactionId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Approve_BlankNote_StoresNull(string? note)
    {
        var transfer = NewFlagged();

        transfer.Approve(Reviewer, note, Guid.NewGuid(), Now);

        Assert.Null(transfer.ReviewNote);
    }

    [Fact]
    public void Approve_TrimsNote()
    {
        var transfer = NewFlagged();

        transfer.Approve(Reviewer, "  ok  ", Guid.NewGuid(), Now);

        Assert.Equal("ok", transfer.ReviewNote);
    }
}