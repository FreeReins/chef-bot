using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace ChefBot.Api.Endpoints;

/// <summary>The optional features the household can turn on and off.</summary>
public static class FeatureEndpoints
{
    /// <summary>Which optional features are on.</summary>
    [WolverineGet("/api/features")]
    public static Task<FeaturesResponse> Get([FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.GetFeaturesAsync(cancellationToken);

    /// <summary>Turns features on or off for the household. Anyone signed in can change them.</summary>
    [WolverinePut("/api/features")]
    public static Task<FeaturesResponse> Save(
        FeaturesRequest request, [FromServices] IMaintenanceManager maintenance, CancellationToken cancellationToken) =>
        maintenance.SaveFeaturesAsync(request, cancellationToken);
}
