using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.Utilities;

namespace ChefBot.Core.Engines;

/// <content>Checks on the pantry and things added to the shopping list.</content>
internal sealed partial class ValidationEngine
{
    public static void PantryItemName(string? name)
    {
        Rule.Require(!string.IsNullOrWhiteSpace(name), "A pantry item needs a name.");
    }

    /// <summary>Something typed in for the shopping list: it needs a name, and an amount above zero if it has one.</summary>
    public static void ShoppingRequest(NewShoppingItem request)
    {
        Rule.Require(!string.IsNullOrWhiteSpace(request.Name), "Type what to buy, for example \"milk\".");

        Rule.Require(request.Quantity is not (<= 0m), "An amount must be more than zero. Leave it empty if it doesn't matter.");
    }

    public static void Stock(decimal? quantity, DateOnly purchasedOn, DateOnly? expiresOn)
    {
        Rule.Require(quantity is not (<= 0m), "A quantity must be more than zero.");

        Rule.Require(expiresOn is null || expiresOn >= purchasedOn, "The expiration date can't be before the purchase date.");
    }

    public static void QuantityLeft(decimal? quantity)
    {
        Rule.Require(quantity is not (< 0m), "A quantity can't be negative.");
    }
}
