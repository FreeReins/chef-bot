using ChefBot.Contracts.Messages;

namespace ChefBot.Core.Tests.Operations;

/// <summary>The optional features a household can turn off, under Settings, Features.</summary>
public sealed class FeatureTests
{
    [Test]
    public async Task FeaturesAreOnUntilSomeoneTurnsThemOff()
    {
        var core = new TestCore();

        await Assert.That((await core.MaintenanceManager().GetFeaturesAsync(default)).FoodWasteTips).IsTrue();

        var saved = await core.MaintenanceManager().SaveFeaturesAsync(new FeaturesRequest(FoodWasteTips: false), default);

        await Assert.That(saved.FoodWasteTips).IsFalse();
        await Assert.That((await core.MaintenanceManager().GetFeaturesAsync(default)).FoodWasteTips).IsFalse();
    }

    [Test]
    public async Task AFeatureLeftOutOfTheRequestStaysAsItIs()
    {
        var core = new TestCore();
        core.Settings.Features.FoodWasteTips = false;

        var saved = await core.MaintenanceManager().SaveFeaturesAsync(new FeaturesRequest(), default);

        await Assert.That(saved.FoodWasteTips).IsFalse();
    }
}
