using System.ComponentModel.DataAnnotations;
using Nuna.Lib.ActionResultHelper;
using System.Net;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Bilreg.Application.Shared.Helpers;
using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.Shared;
using Bilreg.Domain.Shared.Helpers;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

namespace Bilreg.Api.Configurations;

public class ErrorHandlerMiddleware
{
    private static readonly Meter Meter = new("Bilreg.Api", "1.0");
    private static readonly Counter<long> Errors = Meter.CreateCounter<long>(
        "bilreg.api.errors");
    private static readonly JsonSerializerOptions KmoJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlerMiddleware> _logger;

    public ErrorHandlerMiddleware(RequestDelegate next, ILogger<ErrorHandlerMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await _next(context);
            var succeeded = context.Response.StatusCode < StatusCodes.Status400BadRequest;
            LogAdmissionQueueOperation(
                context,
                succeeded ? "Succeeded" : "Rejected",
                succeeded ? null : $"HTTP_{context.Response.StatusCode}",
                stopwatch.ElapsedMilliseconds);
        }
        catch (Exception error)
        {
            while (true)
            {
                if (error is TargetInvocationException tie && tie.InnerException is not null)
                {
                    error = tie.InnerException;
                }
                else if (error is AggregateException agg && agg.InnerException is not null)
                {
                    error = agg.InnerException;
                }
                else
                {
                    break;
                }
            }

            if (context.Response.HasStarted)
            {
                _logger.LogError(
                    error,
                    "Response has already started; cannot handle exception for {Method} {Path} | {ExceptionType}: {ExceptionMessage}",
                    context.Request.Method,
                    context.Request.Path.Value,
                    error.GetType().FullName,
                    error.Message);
                throw;
            }

            var response = context.Response;
            response.ContentType = "application/json";

            int statusCode;
            string status;
            switch (error)
            {
                case DuplicateLabOrderWarningException:
                    statusCode = (int)HttpStatusCode.Conflict;
                    status = "DUPLICATE_LAB_ORDER_WARNING";
                    break;
                case AdmissionQueueConcurrencyException:
                    statusCode = (int)HttpStatusCode.Conflict;
                    status = "AQ_CONCURRENCY_CONFLICT";
                    break;
                case AdmissionQueueConfigurationException configEx:
                    statusCode = configEx.Code switch
                    {
                        AdmissionQueueConfigurationErrorCodes.WorkstationNotFound => (int)HttpStatusCode.NotFound,
                        AdmissionQueueConfigurationErrorCodes.DisplayNotFound => (int)HttpStatusCode.NotFound,
                        AdmissionQueueConfigurationErrorCodes.KioskNotFound => (int)HttpStatusCode.NotFound,
                        AdmissionQueueConfigurationErrorCodes.WorkstationInactive => (int)HttpStatusCode.Conflict,
                        AdmissionQueueConfigurationErrorCodes.WorkstationLoketConflict => (int)HttpStatusCode.Conflict,
                        AdmissionQueueConfigurationErrorCodes.DisplayInactive => (int)HttpStatusCode.Conflict,
                        AdmissionQueueConfigurationErrorCodes.DisplayMappingRequired => (int)HttpStatusCode.Conflict,
                        AdmissionQueueConfigurationErrorCodes.KioskInactive => (int)HttpStatusCode.Conflict,
                        AdmissionQueueConfigurationErrorCodes.KioskMappingRequired => (int)HttpStatusCode.Conflict,
                        AdmissionQueueConfigurationErrorCodes.Concurrency => (int)HttpStatusCode.Conflict,
                        _ => (int)HttpStatusCode.BadRequest
                    };
                    status = configEx.Code;
                    break;
                case KeyNotFoundException:
                    statusCode = (int)HttpStatusCode.NotFound;
                    status = "AQ_RESOURCE_NOT_FOUND";
                    break;
                case ValidationException:
                case ArgumentException:
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "AQ_INVALID_REQUEST";
                    break;
                case BadHttpRequestException:
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "AQ_INVALID_REQUEST";
                    break;
                case JsonException:
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "AQ_INVALID_REQUEST";
                    break;
                case NotSupportedException notSupportedEx when notSupportedEx.Message.Contains("deserializ", StringComparison.OrdinalIgnoreCase):
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "AQ_INVALID_REQUEST";
                    break;
                case SequenceExhaustedException:
                    statusCode = (int)HttpStatusCode.ServiceUnavailable;
                    status = "AQ_SEQUENCE_EXHAUSTED";
                    break;
                case BusinessValidationException:
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "BIZ_VALIDATION_FAILED";
                    break;
                case FluentValidation.ValidationException:
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "VALIDATION_FAILED";
                    break;
                case PreOpChecklistIncompleteException preOpEx:
                    statusCode = (int)HttpStatusCode.UnprocessableEntity;
                    status = "KMO_PREOP_CHECKLIST_INCOMPLETE";
                    break;
                case ScheduleWarningException warnEx:
                    statusCode = (int)HttpStatusCode.UnprocessableEntity;
                    status = "KMO_SCHEDULE_WARNING";
                    break;
                case ScheduleCollisionException collEx:
                    statusCode = (int)HttpStatusCode.Conflict;
                    status = "KMO_SCHEDULE_COLLISION";
                    break;
                case Bilreg.Domain.PaymentContext.TataRekeningFeature.BillingLockViolationException:
                    statusCode = (int)HttpStatusCode.Conflict;
                    status = "BILLING_LOCKED";
                    break;
                case InvalidOperationException stale when stale.Message.Contains("stale", StringComparison.OrdinalIgnoreCase):
                    statusCode = (int)HttpStatusCode.Conflict;
                    status = "AQ_CONCURRENCY_CONFLICT";
                    break;
                case InvalidOperationException:
                    statusCode = (int)HttpStatusCode.BadRequest;
                    status = "AQ_OPERATION_NOT_ALLOWED";
                    break;
                case UnauthorizedAccessException when context.User?.Identity?.IsAuthenticated == true:
                    statusCode = (int)HttpStatusCode.Forbidden;
                    status = "AQ_FORBIDDEN";
                    break;
                case UnauthorizedAccessException:
                    statusCode = (int)HttpStatusCode.Unauthorized;
                    status = "AQ_UNAUTHENTICATED";
                    break;
                case TooManyResultsException:
                    statusCode = (int)HttpStatusCode.UnprocessableEntity;
                    status = "Too Many Results";
                    break;
                default:
                    statusCode = (int)HttpStatusCode.InternalServerError;
                    status = IsKmoRoute(context.Request.Path) ? "AQ_UNHANDLED_EXCEPTION" : "Internal Server Error";
                    break;
            }

            // Log all exceptions so errors are always traceable in the log sink (Seq, file, etc.)
            // — 500s use LogError (full stack trace) so remote deployments can diagnose without reproduction
            // — expected 4xx use LogWarning (no stack trace) to reduce noise
            if (statusCode == (int)HttpStatusCode.InternalServerError)
                _logger.LogError(
                    error,
                    "UnhandledException {Method} {Path} => HTTP {StatusCode} | {ExceptionType}: {ExceptionMessage}",
                    context.Request.Method,
                    context.Request.Path.Value,
                    statusCode,
                    error.GetType().FullName,
                    error.Message);
            else
                _logger.LogWarning(
                    "HandledException {Method} {Path} => HTTP {StatusCode} [{ErrorCode}] {ExceptionType}: {ExceptionMessage}",
                    context.Request.Method,
                    context.Request.Path.Value,
                    statusCode,
                    status,
                    error.GetType().Name,
                    error.Message);

            response.StatusCode = statusCode;
            Errors.Add(
                1,
                new KeyValuePair<string, object?>("status_code", statusCode),
                new KeyValuePair<string, object?>("error_code", status));
            LogAdmissionQueueOperation(context, "Failed", status, stopwatch.ElapsedMilliseconds);
            if (error is DuplicateLabOrderWarningException duplicateEx)
            {
                var payload = new
                {
                    status = "fail",
                    code = "DUPLICATE_LAB_ORDER_WARNING",
                    message = duplicateEx.Message,
                    data = new
                    {
                        duplicateTestNames = duplicateEx.DuplicateTestNames,
                        previousOrderIds = duplicateEx.PreviousOrderIds
                    }
                };
                var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                var customResult = JsonSerializer.Serialize(payload, jsonOptions);
                await response.WriteAsync(customResult);
                return;
            }

            if (IsKmoRoute(context.Request.Path))
            {
                object? dataPayload = error switch
                {
                    ScheduleWarningException warnEx => new { warnings = warnEx.Warnings, requireOverride = true },
                    _ => null
                };
                var payload = new
                {
                    status = statusCode >= 500 ? "error" : "fail",
                    code = status,
                    message = error.Message,
                    data = dataPayload
                };
                var kmoResult = JsonSerializer.Serialize(payload, KmoJsonOptions);
                await response.WriteAsync(kmoResult);
                return;
            }

            var safeMessage = statusCode == (int)HttpStatusCode.InternalServerError
                ? error.Message
                : error.Message;
            var resultObj = new JSend(statusCode, status, safeMessage);
            var result = JsonSerializer.Serialize(resultObj);
            await response.WriteAsync(result);
        }
    }

    private void LogAdmissionQueueOperation(HttpContext context, string result, string? failureCategory, long durationMs)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/v1/admission-queue", StringComparison.Ordinal)
            && !path.EndsWith("/direct", StringComparison.Ordinal))
            return;

        _logger.LogInformation(
            "AdmissionQueueOperationalEvent {Operation} {Result} {FailureCategory} {DurationMs} {BusinessDate} {ServicePointId} {WorkstationKey} {LoketKey}",
            GetOperationName(path),
            result,
            failureCategory ?? "None",
            durationMs,
            context.Request.Query["businessDate"].ToString() is { Length: > 0 } businessDate ? businessDate : "Unspecified",
            context.Request.Query["servicePointId"].ToString() is { Length: > 0 } servicePointId ? servicePointId : "Unspecified",
            context.Request.Headers["X-Workstation-Key"].ToString() is { Length: > 0 } workstationKey ? workstationKey : "Unspecified",
            context.Request.Headers["X-Loket-Key"].ToString() is { Length: > 0 } loketKey ? loketKey : "Unspecified");
    }

    public static string GetOperationName(string path) => path switch
    {
        "/api/v1/admission-queue/close" => "QueueClose",
        "/api/v1/admission-queue/closing-preview" => "QueueClosingPreview",
        "/api/reg/rajalWalkIn/direct" => "DirectWalkInRegistration",
        "/api/reg/rajalByBooking/direct" => "DirectBookingRegistration",
        _ when path.EndsWith("/call", StringComparison.Ordinal) => "Call",
        _ when path.EndsWith("/recall", StringComparison.Ordinal) => "Recall",
        _ when path.EndsWith("/return-to-waiting", StringComparison.Ordinal) => "ReturnToWaiting",
        _ when path.EndsWith("/start-service", StringComparison.Ordinal) => "StartService",
        _ when path.EndsWith("/cancel-registration", StringComparison.Ordinal) => "CancelRegistration",
        _ when path.EndsWith("/outcomes/established", StringComparison.Ordinal) => "Established",
        _ => "AdmissionQueueOperation"
    };

    private static bool IsKmoRoute(PathString path)
    {
        return path.StartsWithSegments("/api/ScheduleOp", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/PreOpClearance", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/Operation", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api/OrderOp", StringComparison.OrdinalIgnoreCase);
    }
}
