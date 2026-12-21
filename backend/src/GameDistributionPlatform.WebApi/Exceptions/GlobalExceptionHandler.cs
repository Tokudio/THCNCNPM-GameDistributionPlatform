using System.Diagnostics;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Ai;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace GameDistributionPlatform.WebApi.Exceptions;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        if (httpContext.Response.HasStarted)
        {
            if (httpContext.RequestAborted.IsCancellationRequested)
            {
                LogAbortedRequestException(httpContext, exception);
                return false;
            }

            _logger.LogWarning("The response has already started, GlobalExceptionHandler will not execute.");
            return false;
        }

        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            LogAbortedRequestException(httpContext, exception);
            return true;
        }

        var (statusCode, title, detail, typeUri) = MapException(exception);

        LogException(httpContext, exception, statusCode);

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
            Type = typeUri
        };

        problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        if (exception is GameAlreadyOwnedException) problemDetails.Extensions["code"] = "game_already_owned";
        if (exception is CheckoutUnavailableException) problemDetails.Extensions["code"] = "checkout_unavailable";
        if (exception is NotFoundException { Code: { } code }) problemDetails.Extensions["code"] = code;
        if (exception is ReviewException review) problemDetails.Extensions["code"] = review.Code;
        if (exception is AiException ai) problemDetails.Extensions["code"] = ai.Code;
        if (exception is WalletException wallet) problemDetails.Extensions["code"] = wallet.Code;

        httpContext.Response.StatusCode = statusCode;

        var written = await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });

        if (!written)
        {
            await httpContext.Response.WriteAsJsonAsync(
                problemDetails,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: cancellationToken);
        }

        return true;
    }

    private void LogAbortedRequestException(HttpContext context, Exception exception)
    {
        if (exception is OperationCanceledException)
        {
            return;
        }

        var (statusCode, _, _, _) = MapException(exception);
        LogException(context, exception, statusCode);
    }

    private void LogException(HttpContext context, Exception exception, int statusCode)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            var causeType = exception is JwtUserLookupException lookup
                ? lookup.FailureType : exception.GetBaseException().GetType().Name;
            _logger.LogError(new EventId(5000, "ApiRequestFailed"),
                "API request failed [{StatusCode}] {ErrorType} ({CauseType}), traceId {TraceId}.",
                statusCode, exception.GetType().Name, causeType, traceId);
            return;
        }

        // Login đã ghi cảnh báo không kèm dữ liệu người dùng tại AuthService.
        if (statusCode != StatusCodes.Status401Unauthorized)
        {
            _logger.LogWarning("API request rejected [{StatusCode}] {ErrorType}, traceId {TraceId}.",
                statusCode, exception.GetType().Name, traceId);
        }
    }

    private static (int StatusCode, string Title, string Detail, string TypeUri) MapException(Exception exception)
    {
        return exception switch
        {
            ReviewException review => (review.Status, ReasonPhrases.GetReasonPhrase(review.Status), review.Message, "about:blank"),
            AiException ai => (ai.Status, ReasonPhrases.GetReasonPhrase(ai.Status), ai.Message, "about:blank"),
            WalletException wallet => (wallet.Status, ReasonPhrases.GetReasonPhrase(wallet.Status), wallet.Message, "about:blank"),
            BadRequestException badRequest => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                badRequest.Message,
                "https://tools.ietf.org/html/rfc9110#section-15.5.1"
            ),
            UnauthorizedException unauthorized => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                unauthorized.Message,
                "https://tools.ietf.org/html/rfc9110#section-15.5.2"
            ),
            ConflictException conflict => (
                StatusCodes.Status409Conflict,
                "Conflict",
                conflict.Message,
                "https://tools.ietf.org/html/rfc9110#section-15.5.10"
            ),
            CheckoutUnavailableException unavailable => (
                StatusCodes.Status403Forbidden,
                "Checkout Unavailable",
                unavailable.Message,
                "https://tools.ietf.org/html/rfc9110#section-15.5.4"
            ),
            NotFoundException notFound => (
                StatusCodes.Status404NotFound,
                "Not Found",
                notFound.Message,
                "https://tools.ietf.org/html/rfc9110#section-15.5.5"
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "An internal server error occurred. Please contact support.",
                "https://tools.ietf.org/html/rfc9110#section-15.6.1"
            )
        };
    }
}
