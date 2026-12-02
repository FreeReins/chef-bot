using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Core.Planning.Engines;
using ChefBot.Core.Planning.Mapping;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Core.Managers;

/// <inheritdoc cref="IPantryManager"/>
internal sealed class PantryManager(
    IPantryAccess pantry,
    IAdvancedSettingsAccess advancedSettings,
    IMessageAccess messages,
    IngredientEngine ingredientEngine,
    ShoppingValidationEngine shoppingValidation,
    IngredientCatalog catalog,
    TimeProvider clock) : IPantryManager
{
    public async Task<IReadOnlyList<PantryItemResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today();
        var expiringSoonDays = await ExpiringSoonDaysAsync(cancellationToken);
        var items = await pantry.ListAsync(cancellationToken);
        return items
            .OrderBy(item => item.ExpiresOn ?? DateOnly.MaxValue)
            .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.ToResponse(today, expiringSoonDays, catalog))
            .ToList();
    }

    public async Task<PantryItemResponse> AddAsync(NewPantryItem request, CancellationToken cancellationToken)
    {
        ShoppingValidationEngine.PantryItemName(request.Name);
        var purchasedOn = request.PurchasedOn ?? clock.Today();
        ShoppingValidationEngine.Stock(request.Quantity, purchasedOn, request.ExpiresOn);

        var item = ingredientEngine.ToPantryItem(request.Name, request.Quantity, request.Unit, purchasedOn, request.ExpiresOn);
        await pantry.SaveAsync(item, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PantryChanged());
        return item.ToResponse(clock.Today(), await ExpiringSoonDaysAsync(cancellationToken), catalog);
    }

    public async Task<PantryItemResponse> UpdateAsync(Guid id, UpdatePantryItemRequest request, CancellationToken cancellationToken)
    {
        var item = await shoppingValidation.PantryItemAsync(id, cancellationToken);
        ShoppingValidationEngine.QuantityLeft(request.Quantity);

        item.Quantity = request.Quantity ?? item.Quantity;
        item.ExpiresOn = request.ExpiresOn ?? item.ExpiresOn;
        await pantry.SaveAsync(item, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PantryChanged());
        return item.ToResponse(clock.Today(), await ExpiringSoonDaysAsync(cancellationToken), catalog);
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await shoppingValidation.PantryItemAsync(id, cancellationToken);
        await pantry.RemoveAsync(item.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PantryChanged());
    }

    private async Task<int> ExpiringSoonDaysAsync(CancellationToken cancellationToken) =>
        (await advancedSettings.GetAdvancedAsync(cancellationToken)).ExpiringSoonDays;
}
