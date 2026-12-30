<!-- The ⋯ menu on a recipe's page: editing it, its photos, AI suggestions and cookbooks (dialogs with their own addresses), importing it
     again from its web page, sharing it as text, printing it, downloading it (RecipeDownloads.svelte) and archiving it. It closes on Escape, on a click elsewhere,
     and once focus leaves it. -->
<script>
  import { app, featureOn, run, loadRecipes, toast, ask } from '../lib/app.svelte.js';
  import { go } from '../lib/addresses.js';
  import { api } from '../lib/api.js';
  import { pendingClick } from '../lib/pending.js';
  import { canShare, share, recipeText } from '../lib/exporting.js';
  import RecipeDownloads from '../components/RecipeDownloads.svelte';
  import Ellipsis from '@lucide/svelte/icons/ellipsis';
  import Pencil from '@lucide/svelte/icons/pencil';
  import Images from '@lucide/svelte/icons/images';
  import Archive from '@lucide/svelte/icons/archive';
  import Share2 from '@lucide/svelte/icons/share-2';
  import Copy from '@lucide/svelte/icons/copy';
  import Printer from '@lucide/svelte/icons/printer';
  import Sparkles from '@lucide/svelte/icons/sparkles';
  import BookMarked from '@lucide/svelte/icons/book-marked';
  import RefreshCw from '@lucide/svelte/icons/refresh-cw';

  /**
   * recipe: the RecipeResponse. link(dialog): the address of one of its dialogs, such as "edit". onchange(recipe): the
   * recipe as saved after it was imported again.
   */
  let { recipe, link, onchange } = $props();

  let open = $state(false);
  let reimporting = $state(false); // the ⋯ button spins while the page is read again, since the menu has closed
  let menu = $state();

  $effect(() => {
    if (!open) return;
    const away = (event) => { if (!menu?.contains(event.target)) open = false; };
    const escape = (event) => { if (event.key === 'Escape') { open = false; menu?.querySelector('button')?.focus(); } };
    document.addEventListener('pointerdown', away);
    document.addEventListener('focusin', away);
    document.addEventListener('keydown', escape);
    return () => {
      document.removeEventListener('pointerdown', away);
      document.removeEventListener('focusin', away);
      document.removeEventListener('keydown', escape);
    };
  });

  // Sharing hands the recipe as text to the phone's share sheet; without one it is copied to paste anywhere.
  function shareRecipe() {
    open = false;
    run(async () => {
      const done = await share(recipe.name, recipeText(recipe));
      if (done === 'copied') toast(`${recipe.name} was copied as text. Paste it wherever you need it.`);
    });
  }

  function print() {
    open = false;
    window.print();
  }

  // Importing again replaces what came from the page, so it asks first. Returns the run() promise for pendingClick.
  async function reimport() {
    open = false;
    const confirmed = await ask({ title: `Import ${recipe.name} again?`,
      message: `ChefBot reads ${recipe.sourceUrl} again and replaces the name, servings, ingredients, and any description, steps, times, yield, author and tags the page gives, with what is there now. Changes you made to those are lost. Course, slow cooker, your notes, cookbooks, favourites, reviews, history and photos you can see stay; a recipe with no photo showing yet gets the page's.`,
      confirmLabel: 'Import again' });
    if (!confirmed) return undefined;
    reimporting = true;
    return run(async () => {
      const { recipe: saved } = await api('POST', `/api/recipes/${recipe.id}/reimport`);
      onchange?.(saved);
      await loadRecipes();
      toast(`${saved.name} was imported again from its page.`);
    }).finally(() => (reimporting = false));
  }

  async function archive() {
    open = false;
    const confirmed = await ask({ title: `Archive ${recipe.name}?`, message: "It won't be planned again, and past plans keep showing it.",
      confirmLabel: 'Archive', danger: true });
    if (!confirmed) return;
    const name = recipe.name;
    run(async () => {
      await api('DELETE', `/api/recipes/${recipe.id}`);
      await loadRecipes();
      await go('/recipes');
      toast(`${name} was archived and won't be planned again.`);
    });
  }
</script>

<div class="menu" bind:this={menu}>
  <button type="button" class="with-icon toggle" aria-label="More actions for {recipe.name}" aria-expanded={open}
          aria-controls="recipe-menu" aria-busy={reimporting || undefined} onclick={() => (open = !open)}><Ellipsis size={18} /></button>
  <div id="recipe-menu" class="menu-panel" hidden={!open}>
    <a class="with-icon" href={link('edit')} onclick={() => (open = false)}><Pencil size={16} />Edit recipe</a>
    <a class="with-icon" href={link('photos')} onclick={() => (open = false)}><Images size={16} />Photos ({recipe.images.length})</a>
    {#if featureOn('cookbooks')}
      <a class="with-icon" href={link('cookbooks')} onclick={() => (open = false)}><BookMarked size={16} />{recipe.cookbooks?.length ? `Cookbooks (${recipe.cookbooks.length})` : 'Add to cookbook'}</a>
    {/if}
    {#if featureOn('aiTools') && (app.aiFeatures.recipeDetails || recipe.hasSuggestion)}
      <a class="with-icon" href={link('improve')} onclick={() => (open = false)}><Sparkles size={16} />Improve with AI</a>
    {/if}
    {#if /^https?:\/\/\S+$/i.test(recipe.sourceUrl ?? '')}
      <button type="button" class="with-icon" onclick={pendingClick(() => reimport())}><RefreshCw size={16} />Import again</button>
    {/if}
    <hr>
    {#if canShare()}
      <button type="button" class="with-icon" onclick={shareRecipe}><Share2 size={16} />Share recipe</button>
    {:else}
      <button type="button" class="with-icon" onclick={shareRecipe}><Copy size={16} />Copy as text</button>
    {/if}
    <button type="button" class="with-icon" onclick={print}><Printer size={16} />Print recipe</button>
    <RecipeDownloads href="/api/recipes/{recipe.id}/export" onpick={() => (open = false)} />
    <hr>
    <button type="button" class="with-icon bad-text" onclick={archive}><Archive size={16} />Archive recipe</button>
  </div>
</div>

<style>
  .menu { position: relative; }
  .toggle { height: 100%; }
  .menu-panel { position: absolute; right: 0; top: calc(100% + .3rem); z-index: 5; min-width: 13rem; padding: .3rem;
    background: var(--panel); border: 1px solid var(--line); border-radius: .5rem; box-shadow: 0 6px 24px rgb(0 0 0 / .18); }
  .menu-panel :is(button, a) { display: flex; width: 100%; border: 0; justify-content: flex-start; font-size: .95rem;
    padding: .4rem .8rem; border-radius: .4rem; color: var(--ink); text-decoration: none; background: none; }
  .menu-panel :is(button, a):hover { background: var(--chip); }
  .menu-panel .bad-text { color: var(--bad); }
  hr { border: 0; border-top: 1px solid var(--line); margin: .3rem .2rem; }
  /* Phones: the menu unfolds in place across the whole action row, pushing the page down rather than covering what is
     below. The row is a grid there (RecipeDetail.svelte), so the panel takes every column of a row of its own. */
  @media (max-width: 40rem) {
    .menu { display: contents; }
    .toggle { min-width: 2.75rem; justify-content: center; }
    .menu-panel { position: static; grid-column: 1 / -1; box-shadow: none; }
    .menu-panel :global(:is(button, a)) { min-height: 2.75rem; padding: .55rem .8rem; align-items: center; }
  }
</style>
