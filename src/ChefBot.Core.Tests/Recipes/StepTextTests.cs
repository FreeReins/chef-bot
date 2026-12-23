using ChefBot.Recipes.Engines.Transformation;

namespace ChefBot.Core.Tests.Recipes;

public class StepTextTests
{
    [Test]
    public async Task Joins_a_sentence_carried_onto_the_next_line()
    {
        var steps = "Bake cookies, rotating halfway\nthrough, 10–12 minutes. Remove from oven.".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["Bake cookies, rotating halfway through, 10–12 minutes. Remove from oven."]);
    }

    [Test]
    public async Task Joins_a_line_after_a_comma()
    {
        var steps = "Beat the sugar, butter,\nSalt and pepper until fluffy.".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["Beat the sugar, butter, Salt and pepper until fluffy."]);
    }

    [Test]
    public async Task Keeps_an_aside_with_its_step()
    {
        var steps = "Let cool.\nDo Ahead: Cookies can be baked 3 days ahead.\n\nNote: Use milk chocolate.".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["Let cool. Do Ahead: Cookies can be baked 3 days ahead. Note: Use milk chocolate."]);
    }

    [Test]
    public async Task Splits_sentences_on_their_own_lines()
    {
        var steps = "Toast the bread.\r\nButter it.".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["Toast the bread.", "Butter it."]);
    }

    [Test]
    public async Task Splits_numbered_and_bulleted_lines()
    {
        var steps = "1. Mix the flour,\n2. add eggs\n- 2 tbsp butter\nstep 3 bake".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["1. Mix the flour,", "2. add eggs", "- 2 tbsp butter", "step 3 bake"]);
    }

    [Test]
    public async Task Splits_a_heading_from_the_line_under_it()
    {
        var steps = "Make the sauce\nMelt the butter.".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["Make the sauce", "Melt the butter."]);
    }

    [Test]
    public async Task Splits_paragraphs_even_mid_sentence()
    {
        var steps = "Whisk until smooth\n\nthen serve.".StepLines().ToList();

        await Assert.That(steps).IsEquivalentTo(["Whisk until smooth", "then serve."]);
    }
}
