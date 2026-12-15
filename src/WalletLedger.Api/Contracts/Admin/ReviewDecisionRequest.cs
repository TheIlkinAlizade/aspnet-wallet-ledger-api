using System.ComponentModel.DataAnnotations;
using WalletLedger.Domain;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record ReviewDecisionRequest
{
    [MaxLength(Transfer.MaxNoteLength)]
    public string? Note { get; init; }
}