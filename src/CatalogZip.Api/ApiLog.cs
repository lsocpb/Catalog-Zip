namespace CatalogZip.Api;

internal static partial class ApiLog
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Request {RequestId} failed with INTERNAL_ERROR")]
    internal static partial void RequestFailed(ILogger logger, string requestId);
    [LoggerMessage(Level = LogLevel.Error, Message = "Export {JobId} failed with INTERNAL_ERROR")]
    internal static partial void ExportFailed(ILogger logger, string jobId);
    [LoggerMessage(Level = LogLevel.Information, Message = "Export {JobId} finished: {Outcome}, processed {Processed}, succeeded {Succeeded}")]
    internal static partial void ExportFinished(ILogger logger, string jobId, Core.Export.ExportOutcome outcome, int processed, int succeeded);
}
