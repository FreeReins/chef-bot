using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.Managers.Contracts.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace ChefBot.Api.Endpoints;

/// <summary>Automatic backups, how long they are kept, and restoring from one. Admins only.</summary>
[Authorize(Policy = Sessions.AdminPolicy)]
public static class BackupEndpoints
{
    /// <summary>The largest backup file that can be uploaded. A big photo library makes backups of a few hundred MB.</summary>
    private const long MaxBackupBytes = 2L * 1024 * 1024 * 1024;

    [WolverineGet("/api/system/backups")]
    public static Task<BackupsResponse> Get([FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.GetBackupsAsync(cancellationToken);

    /// <summary>Saves when backups run and how many are kept.</summary>
    [WolverinePut("/api/system/backups")]
    public static Task<BackupsResponse> Update(
        BackupSettingsRequest request, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.UpdateBackupSettingsAsync(request, cancellationToken);

    /// <summary>
    /// Starts a backup in the background and returns the backups as they are; the new one, and the retention rules,
    /// follow when it is done, announced on the "backups" live topic.
    /// </summary>
    [WolverinePost("/api/system/backups")]
    public static Task<BackupsResponse> RunNow([FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.RunBackupAsync(cancellationToken);

    /// <summary>
    /// Adds a backup file from elsewhere, sent as the raw request body: a <c>chefbot-backup-….json.gz</c> downloaded
    /// from any ChefBot, or the same unpacked to plain JSON. It joins the list, dated when it was made, ready to check
    /// and restore. Answers 400 when it isn't a backup ChefBot can restore, and 409 when it is in the list already.
    /// </summary>
    [WolverinePost("/api/system/backups/import")]
    public static Task<BackupsResponse> Import(HttpContext http, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = MaxBackupBytes;
        }

        return maintenance.ImportBackupAsync(http.Request.Body, cancellationToken);
    }

    /// <summary>Downloads a backup file, to keep a copy somewhere else.</summary>
    [WolverineGet("/api/system/backups/{name}")]
    public static async Task<IResult> Download(string name, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        Results.File(await maintenance.OpenBackupAsync(name, cancellationToken), "application/gzip", name);

    /// <summary>Counts what a backup holds, so it can be checked before restoring it.</summary>
    [WolverineGet("/api/system/backups/{name}/summary")]
    public static Task<BackupSummary> Summary(string name, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.GetBackupSummaryAsync(name, cancellationToken);

    [WolverineDelete("/api/system/backups/{name}")]
    public static Task<BackupsResponse> Delete(string name, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.DeleteBackupAsync(name, cancellationToken);

    /// <summary>Replaces all of ChefBot's data with a backup. Everything saved since that backup is lost.</summary>
    [WolverinePost("/api/system/backups/{name}/restore")]
    public static Task Restore(string name, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.RestoreBackupAsync(name, cancellationToken);
}
