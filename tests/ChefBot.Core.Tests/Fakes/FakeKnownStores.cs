using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

internal sealed class FakeKnownStores : IKnownStoreAccess
{
    public List<KnownStore> Rows { get; } =
    [
        new() { Name = "Costco", Kind = GroceryStoreKind.WarehouseClub, Items = ["chicken", "egg"] },
        new() { Name = "Farmers market", Kind = GroceryStoreKind.FarmersMarket, SeasonalProduce = true, Months = [5, 6, 7, 8, 9, 10] },
    ];

    public IReadOnlyList<KnownStore> All() => Rows;
}
