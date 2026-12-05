using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using WalletLedger.Api.Authentication;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Idempotency;

namespace WalletLedger.Api.Idempotency;

public sealed partial class IdempotencyFilter(
    IIdempotencyService idempotency,
    IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> jsonOptions) : IAsyncActionFilter
{
    public const string KeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var key = ReadKey(context.HttpContext.Request);
        var userId = context.HttpContext.User.GetUserId();
        var requestHash = CreateFingerprint(context);
        var cancellationToken = context.HttpContext.RequestAborted;

        await using var scope = await idempotency.BeginAsync(userId, key, requestHash, cancellationToken);

        if (scope.Replay is not null)
        {
            context.HttpContext.Response.Headers[ReplayedHeader] = "true";
            context.Result = ToJsonContent(scope.Replay.StatusCode, scope.Replay.Body);
            return;
        }

        var executed = await next();

        if (executed.Exception is null && IsSuccess(executed.Result, out var success))
        {
            await StoreAndReplaceResultAsync(scope, executed, success, cancellationToken);
        }
    }

    private async Task StoreAndReplaceResultAsync(
        IIdempotencyScope scope,
        ActionExecutedContext executed,
        ObjectResult success,
        CancellationToken cancellationToken)
    {
        var statusCode = success.StatusCode!.Value;
        var body = JsonSerializer.Serialize(
            success.Value, success.Value!.GetType(), jsonOptions.Value.JsonSerializerOptions);

        await scope.CompleteAsync(statusCode, body, cancellationToken);
        executed.Result = ToJsonContent(statusCode, body);
    }

    private static bool IsSuccess(IActionResult? result, out ObjectResult success)
    {
        if (result is ObjectResult { StatusCode: >= 200 and < 300, Value: not null } objectResult)
        {
            success = objectResult;
            return true;
        }

        success = null!;
        return false;
    }

    private string CreateFingerprint(ActionExecutingContext context)
    {
        var request = context.HttpContext.Request;
        var arguments = new SortedDictionary<string, object?>(StringComparer.Ordinal);

        foreach (var (name, value) in context.ActionArguments)
        {
            if (value is not CancellationToken)
            {
                arguments[name] = value;
            }
        }

        return RequestFingerprint.Create(
            request.Method.ToUpperInvariant(),
            (request.Path.Value ?? string.Empty).ToLowerInvariant(),
            JsonSerializer.Serialize(arguments, jsonOptions.Value.JsonSerializerOptions));
    }

    private static string ReadKey(HttpRequest request)
    {
        var values = request.Headers[KeyHeader];

        if (values.Count != 1 || !KeyPattern().IsMatch(values[0] ?? string.Empty))
        {
            throw new RequestValidationException(
                [$"The {KeyHeader} header is required: 16 to 128 characters from A-Z, a-z, 0-9, '.', '_', ':' and '-'."]);
        }

        return values[0]!;
    }

    private static ContentResult ToJsonContent(int statusCode, string body) =>
        new() { StatusCode = statusCode, Content = body, ContentType = "application/json" };

    [GeneratedRegex(@"^[A-Za-z0-9._:\-]{16,128}\z")]
    private static partial Regex KeyPattern();
}