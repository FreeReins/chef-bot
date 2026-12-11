using ChefBot.Planning.Engines.Contracts;

namespace ChefBot.Planning.Extensions;

internal static class PantryLineExtensions
{
    extension(PantryLine line)
    {
        /// <summary>True when a planned meal is going to use the item.</summary>
        public bool UsedByPlan => line.UsedFor.Count > 0;
    }
}
