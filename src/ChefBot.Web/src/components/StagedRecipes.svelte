<!-- The recipes the recipe feeds found (Settings, Recipe feeds), waiting until someone adds each one or dismisses it.
     A button beside "Add recipe" says how many are waiting and opens them in a dialog, so the library doesn't move.
     They show a few at a time, so the dialog stays short however many a feed finds. Nothing here is in the library yet. Hidden when nothing is waiting. Photos come only once a recipe is added,
     since the page shows no pictures from other sites. -->
<script>
  import { onMount, tick } from 'svelte';
  import { run, toast, onLive } from '../lib/app.svelte.js';
  import { api } from '../lib/api.js';
  import { go } from '../lib/addresses.js';
  import { pendingClick } from '../lib/pending.js';
  import { duration, plural } from '../lib/format.js';
  import Modal from './Modal.svelte';
  import Pager from './Pager.svelte';
  import Rss from '@lucide/svelte/icons/rss';
  import Plus from '@lucide/svelte/icons/plus';
  import X from '@lucide/svelte/icons/x';
  import ExternalLink from '@lucide/svelte/icons/external-link';

  /** onemptied(): the last one was decided here and the dialog closed, so focus can go somewhere that stays. */
  let { onemptied = () => {} } = $props();

  /** How many the dialog shows at once. */
  const PAGE_SIZE = 5;

  let staged = $state([]); // StagedRecipeResponse[]
  let turnedTo = $state(1); // the page asked for; it may be past the end once recipes are decided
  const pageCount = $derived(Math.max(1, Math.ceil(staged.length / PAGE_SIZE)));
  const page = $derived(Math.min(turnedTo, pageCount));
  const shown = $derived(staged.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE));
  let top = $state(); // the dialog's first line, scrolled to when the page turns
  let open = $state(false);
  // What the last Add or Dismiss did, said inside the dialog: toasts sit under a modal dialog, out of reach.
  let outcome = $state(null); // { text, failed, recipeId }

  const fetchStaged = async () => { staged = await api('GET', '/api/recipes/staged'); };
  onMount(() => {
    run(fetchStaged);
    // A feed found more, or someone added or dismissed one on another device.
    return onLive('recipes', async () => { try { await fetchStaged(); } catch { /* keep what is shown */ } });
  });

  // The dialog closes once none are left, such as when someone decided the last ones on another device.
  $effect(() => { if (!staged.length) open = false; });

  function show() {
    outcome = null;
    turnedTo = 1;
    open = true;
  }

  function turnTo(next) {
    outcome = null;
    turnedTo = next;
    top?.scrollIntoView({ block: 'end' });
  }

  /** Runs an Add or Dismiss, showing its failure in the dialog. Offline and signed-out are left to run(). */
  const decide = (work) => run(async () => {
    outcome = null;
    try {
      await work();
    } catch (error) {
      if (error.offline || error.status === 401) throw error;
      outcome = { text: error.message, failed: true };
    }
  });

  /** Takes a decided recipe off the list. Returns true when it was the last, and closes the dialog. */
  function decided(recipe) {
    staged = staged.filter((other) => other.id !== recipe.id);
    if (staged.length) return false;
    open = false;
    tick().then(onemptied);
    return true;
  }

  const site = (url) => { try { return new URL(url).host.replace(/^www\./, ''); } catch { return url; } };

  const add = (recipe) => decide(async () => {
    const added = await api('POST', `/api/recipes/staged/${recipe.id}/add`);
    const text = `${added.name} was added to your recipes.`;
    if (decided(recipe)) toast(text, 'note', { label: 'Open', run: () => go(`/recipes/${added.id}`) });
    else outcome = { text, recipeId: added.id };
  });

  const dismiss = (recipe) => decide(async () => {
    await api('DELETE', `/api/recipes/staged/${recipe.id}`);
    decided(recipe);
  });
</script>

{#if staged.length}
  <button type="button" class="feeds" aria-haspopup="dialog" onclick={show}>
    <Rss size={18} />From your feeds<span class="count" aria-hidden="true">{staged.length}</span><span class="sr-only">, {staged.length} waiting</span>
  </button>
{/if}

{#if open}
  <Modal title="New from your feeds" wide onclose={() => (open = false)}>
    <p class="muted intro" bind:this={top}>Recipes your feeds found. Add the ones you want to your recipes; dismissed ones aren't offered again.</p>
    <p class="outcome" class:failed={outcome?.failed} role="status">
      {#if outcome}{outcome.text}{#if outcome.recipeId}{' '}<a href="/recipes/{outcome.recipeId}" onclick={() => (open = false)}>Open it</a>{/if}{/if}
    </p>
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
    <Pager label="Pages of recipes from your feeds" {page} {pageCount} onturn={turnTo} />
  </Modal>
{/if}

<style>
  .feeds { display: inline-flex; align-items: center; gap: .35rem; }
  .count { min-width: 1.3rem; padding: 0 .35rem; border-radius: 999px; background: var(--accent); color: var(--accent-ink);
    font-size: .8rem; font-weight: 600; text-align: center; }
  .intro { margin: 0; }
  .outcome { margin: .5rem 0 0; }
  .outcome:empty { margin: 0; }
  .outcome.failed { color: var(--bad); }
  ul { list-style: none; margin: .5rem 0 0; padding: 0; display: grid; gap: .5rem; }
  li { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .5rem 1rem; padding: .5rem 0; border-top: 1px solid var(--line); }
  .about { flex: 1 1 18rem; min-width: 0; }
  .name { font-weight: 600; display: inline-flex; align-items: center; gap: .3rem; }
  .meta { display: block; font-size: .9em; }
  .blurb { margin: .25rem 0 0; display: -webkit-box; -webkit-line-clamp: 2; line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
</style>
