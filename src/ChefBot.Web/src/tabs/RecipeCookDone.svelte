<!-- The last page of cooking mode (RecipeCook.svelte): asks how the recipe was, a review in one tap, shows its notes, and
     says what to do with the leftovers and scraps. -->
<script>
  import { app, featureOn } from '../lib/app.svelte.js';
  import { clearUpTips } from '../lib/wasteTips.js';
  import QuickReview from '../components/QuickReview.svelte';
  import WasteTips from '../components/WasteTips.svelte';
  import Check from '@lucide/svelte/icons/check';

  /** recipe: the RecipeResponse just cooked. onreviewed(answer): told its reviews and rating after a review. */
  let { recipe, onreviewed = null } = $props();
</script>

<div class="done">
  <Check size={48} />
  <h3>That's every step</h3>
  <p class="lead">Enjoy {recipe.name}.</p>
  {#if !app.offline && featureOn('reviewAfterCooking')}<QuickReview {recipe} onsaved={onreviewed} />{/if}
  {#if recipe.notes}<p class="muted notes">{recipe.notes}</p>{/if}
  <WasteTips tips={clearUpTips(recipe)} heading="Before you clear up" />
</div>

<style>
  .done { display: grid; justify-items: center; text-align: center; gap: .5rem; padding-top: 2rem; color: var(--good); }
  h3 { font-size: 1.5rem; margin: 0 0 .25rem; color: var(--ink); }
  .lead { font-size: 1.05rem; margin: 0 0 1rem; color: var(--ink); }
  .notes { max-width: 36rem; white-space: pre-line; }
</style>
