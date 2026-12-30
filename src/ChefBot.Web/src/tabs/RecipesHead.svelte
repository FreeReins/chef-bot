<!-- The top of the Recipes tab: how many recipes there are, "Add recipe", a button for what the recipe feeds found while
     any wait (StagedRecipes.svelte), and a ⋯ menu for the rest: the samples, and every recipe in one file. -->
<script>
  import { featureOn, isAdmin } from '../lib/app.svelte.js';
  import OverflowMenu from '../components/OverflowMenu.svelte';
  import RecipeDownloads from '../components/RecipeDownloads.svelte';
  import StagedRecipes from '../components/StagedRecipes.svelte';
  import BookOpenText from '@lucide/svelte/icons/book-open-text';
  import Plus from '@lucide/svelte/icons/plus';

  /** librarySize: how many recipes the library holds, whatever is searched for. */
  let { librarySize } = $props();

  let addLink = $state(); // "Add recipe", focused when the feeds dialog empties
</script>

<div class="head">
  <h2>Recipes <span class="total"><span class="sr-only">(</span>{librarySize}<span class="sr-only">)</span></span></h2>
  <div class="head-actions">
    {#if featureOn('recipeFeeds')}<StagedRecipes onemptied={() => addLink?.focus()} />{/if}
    <a class="button primary with-icon" href="/recipes/new/link" bind:this={addLink}><Plus size={18} />Add recipe</a>
    {#if isAdmin() || librarySize > 0}
      <OverflowMenu id="recipes-more" label="More for recipes" boxed>
        {#snippet children(close)}
          {#if isAdmin()}<a class="menu-link" href="/recipes/samples"><BookOpenText size={16} />Browse sample recipes</a>{/if}
          {#if librarySize > 0}
            <!-- Every recipe in one file: a PDF, Markdown, text, or the schema.org file other recipe apps import. -->
            <div class="downloads" role="group" aria-labelledby="download-all">
              <p id="download-all" class="muted">All recipes in one file</p>
              <RecipeDownloads href="/api/recipes/export" onpick={close} />
            </div>
          {/if}
        {/snippet}
      </OverflowMenu>
    {/if}
  </div>
</div>

<style>
  /* The heading and its buttons on one line. On a phone the feeds button, when there is one, takes a line of its own. */
  .head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .6rem 1rem; margin: 1.25rem 0 .9rem; }
  .head-actions { display: flex; flex-wrap: wrap; align-items: center; gap: .5rem; }
  .total { margin-left: .15rem; color: var(--muted); font-size: 1rem; font-weight: 400; }
  .menu-link { display: flex; align-items: center; gap: .35rem; padding: .4rem .8rem; border-radius: .4rem; color: var(--ink);
    text-decoration: none; font-size: .95rem; }
  .menu-link:hover { background: var(--chip); }
  .downloads { display: grid; }
  .downloads p { padding: .4rem .8rem .2rem; font-size: .8rem; }
  .menu-link + .downloads { margin-top: .3rem; padding-top: .3rem; border-top: 1px solid var(--line); }
  .head h2 { margin: 0; font-size: 1.35rem; }
  @media (max-width: 40rem) {
    .head-actions { display: contents; }
    .head h2 { flex: 1; }
    .head :global(.feeds) { order: 1; width: 100%; justify-content: center; }
  }
</style>
