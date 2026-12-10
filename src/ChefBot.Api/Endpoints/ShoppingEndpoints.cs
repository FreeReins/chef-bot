using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace ChefBot.Api.Endpoints;

/// <summary>
/// The items put on the shopping list by hand, and sending the list to to-do apps. Hand-added items need no plan,
/// and buying one puts it in the pantry. Each change to them returns the whole hand-added list.
/// </summary>
public static class ShoppingEndpoints
{
    /// <summary>What was put on the shopping list by hand, each with the store it is bought at.</summary>
    [WolverineGet("/api/shopping/items")]
    public static Task<IReadOnlyList<ManualShoppingItemResponse>> List([FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.ListManualItemsAsync(cancellationToken);

    /// <summary>Adds something to buy: <c>{"name": "milk", "quantity": 2, "unit": "l"}</c>. Amount and unit are optional.</summary>
    [WolverinePost("/api/shopping/items")]
    public static Task<IReadOnlyList<ManualShoppingItemResponse>> Add(
        NewShoppingItem request, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.AddManualItemAsync(request, cancellationToken);

    /// <summary>Takes an item off the list without buying it.</summary>
    [WolverineDelete("/api/shopping/items/{itemId}")]
    public static Task<IReadOnlyList<ManualShoppingItemResponse>> Remove(Guid itemId, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.RemoveManualItemAsync(itemId, cancellationToken);

    /// <summary>Marks one item as bought and puts it in the pantry. Send <c>{}</c> for today and the estimated expiration.</summary>
    [WolverinePost("/api/shopping/items/{itemId}/purchase")]
    public static Task<IReadOnlyList<ManualShoppingItemResponse>> Purchase(
        PurchaseDetails request, Guid itemId, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.PurchaseManualItemAsync(itemId, request, cancellationToken);

    /// <summary>Marks every hand-added item as bought.</summary>
    [WolverinePost("/api/shopping/items/purchase-all")]
    public static Task<IReadOnlyList<ManualShoppingItemResponse>> PurchaseAll(
        PurchaseAllRequest request, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.PurchaseAllManualItemsAsync(request, cancellationToken);

    /// <summary>
    /// Buys this item's ingredient at another store from now on: <c>{"store": "Costco"}</c>, or <c>{"store": ""}</c> for
    /// no particular store. Open plans' shopping lists follow.
    /// </summary>
    [WolverinePost("/api/shopping/items/{itemId}/store")]
    public static Task<IReadOnlyList<ManualShoppingItemResponse>> SetStore(
        ShoppingStoreRequest request, Guid itemId, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.SetManualItemStoreAsync(itemId, request, cancellationToken);

    /// <summary>The to-do apps the shopping list can be sent to. Their tokens are never included, only <c>hasToken</c>.</summary>
    [WolverineGet("/api/shopping/targets")]
    public static Task<IReadOnlyList<ShoppingTargetResponse>> Targets([FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.GetShoppingTargetsAsync(cancellationToken);

    /// <summary>Replaces the to-do apps. A target sent without a <c>token</c> keeps its saved one. Admins only.</summary>
    [WolverinePut("/api/shopping/targets")]
    [Authorize(Policy = Sessions.AdminPolicy)]
    public static Task<IReadOnlyList<ShoppingTargetResponse>> SaveTargets(
        SaveShoppingTargetsRequest request, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.SaveShoppingTargetsAsync(request, cancellationToken);

    /// <summary>Adds one test item to a to-do app, to check its settings. Admins only.</summary>
    [WolverinePost("/api/shopping/targets/{targetId}/test")]
    [Authorize(Policy = Sessions.AdminPolicy)]
    public static Task<SendShoppingListResult> TestTarget(Guid targetId, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.SendTestShoppingItemAsync(targetId, cancellationToken);

    /// <summary>
    /// Adds what is left to buy to a to-do app: <c>{"targetId": "...", "planId": "..."}</c>. Without a plan only the
    /// hand-added items go. Nothing is ticked off in ChefBot.
    /// </summary>
    [WolverinePost("/api/shopping/send")]
    public static Task<SendShoppingListResult> Send(
        SendShoppingListRequest request, [FromServices] IShoppingManager shopping, CancellationToken cancellationToken) =>
        shopping.SendShoppingListAsync(request, cancellationToken);
}
