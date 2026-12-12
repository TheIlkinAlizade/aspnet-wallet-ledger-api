using Microsoft.AspNetCore.Mvc;

namespace WalletLedger.Api.Idempotency;

[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute() : ServiceFilterAttribute(typeof(IdempotencyFilter));