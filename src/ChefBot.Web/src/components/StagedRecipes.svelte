<!-- The recipes the recipe feeds found (Settings, Recipe feeds), shown above the library until someone adds each one
     or dismisses it. Nothing here is in the library yet. Hidden when nothing is waiting. Photos come only once a
     recipe is added, since the page shows no pictures from other sites. -->
<script>
  import { onMount } from 'svelte';
  import { run, toast, onLive } from '../lib/app.svelte.js';
  import { api } from '../lib/api.js';
  import { go } from '../lib/addresses.js';
  import { pendingClick } from '../lib/pending.js';
  import { duration, plural } from '../lib/format.js';
  import Rss from '@lucide/svelte/icons/rss';
  import Plus from '@lucide/svelte/icons/plus';
  import X from '@lucide/svelte/icons/x';
  import ExternalLink from '@lucide/svelte/icons/external-link';

  /** How many show before "Show all". */
  const FIRST = 3;

  let staged = $state([]); // StagedRecipeResponse[]
  let showAll = $state(false);

  const fetchStaged = async () => { staged = await api('GET', '/api/recipes/staged'); };
  onMount(() => {
    run(fetchStaged);
    // A feed found more, or someone added or dismissed one on another device.
    return onLive('recipes', async () => { try { await fetchStaged(); } catch { /* keep what is shown */ } });
  });

  const shown = $derived(showAll ? staged : staged.slice(0, FIRST));
  const site = (url) => { try { return new URL(url).host.replace(/^www\./, ''); } catch { return url; } };

  const add = (recipe) => run(async () => {
    const added = await api('POST', `/api/recipes/staged/${recipe.id}/add`);
    staged = staged.filter((other) => other.id !== recipe.id);
    toast(`${added.name} was added to your recipes.`, 'note', { label: 'Open', run: () => go(`/recipes/${added.id}`) });
  });

  const dismiss = (recipe) => run(async () => {
    await api('DELETE', `/api/recipes/staged/${recipe.id}`);
    staged = staged.filter((other) => other.id !== recipe.id);
  });
</script>

{#if staged.length}
  <section class="card staged" aria-labelledby="staged-title">
    <h3 id="staged-title"><Rss size={18} />New from your feeds ({staged.length})</h3>
    <p class="muted">Recipes your feeds found. Add the ones you want to your recipes; dismissed ones aren't offered again.</p>
    <ul>
      {#each shown as recipe (recipe.id)}
        <li>
          <div class="about">
            <a class="name" href={recipe.sourceUrl} target="_blank" rel="noopener noreferrer">
              {recipe.name}<ExternalLink size={14} aria-hidden="true" /><span class="sr-only">(opens the recipe's page)</span>
            </a>
            <span class="muted meta">
              {site(recipe.sourceUrl)}{recipe.feedName && recipe.feedName !== recipe.sourceUrl ? ` · ${recipe.feedName}` : ''}{recipe.totalMinutes ? ` · ${duration(recipe.totalMinutes)}` : ''}{` · ${plural(recipe.ingredients.length, 'ingredient')}`}
            </span>
            {#if recipe.description?.trim()}<p class="muted blurb">{recipe.description}</p>{/if}
          </div>
          <div class="row-actions">
            <button type="button" class="small primary with-icon" onclick={pendingClick(() => add(recipe))}
                    aria-label="Add {recipe.name} to your recipes"><Plus size={14} />Add</button>
            <button type="button" class="small with-icon" onclick={pendingClick(() => dismiss(recipe))}
                    aria-label="Dismiss {recipe.name}"><X size={14} />Dismiss</button>
          </div>
        </li>
      {/each}
    </ul>
    {#if staged.length > FIRST}
      <button type="button" class="small more" aria-expanded={showAll} onclick={() => (showAll = !showAll)}>
        {showAll ? 'Show fewer' : `Show all ${staged.length}`}
      </button>
    {/if}
  </section>
{/if}

<style>
  .staged { margin-bottom: 1rem; }
  h3 { display: flex; align-items: center; gap: .4rem; margin: 0 0 .25rem; }
  ul { list-style: none; margin: .5rem 0 0; padding: 0; display: grid; gap: .5rem; }
  li { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .5rem 1rem; padding: .5rem 0; border-top: 1px solid var(--line); }
  .about { flex: 1 1 18rem; min-width: 0; }
  .name { font-weight: 600; display: inline-flex; align-items: center; gap: .3rem; }
  .meta { display: block; font-size: .9em; }
  .more { margin-top: .5rem; }
  .blurb { margin: .25rem 0 0; display: -webkit-box; -webkit-line-clamp: 2; line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
</style>
