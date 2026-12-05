using Microsoft.AspNetCore.Mvc.Filters;

namespace WalletLedger.Api.Idempotency;

[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute() : ServiceFilterAttribute(typeof(IdempotencyFilter));