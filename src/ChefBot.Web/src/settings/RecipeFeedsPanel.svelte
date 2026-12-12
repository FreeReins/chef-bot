<!-- Settings, Recipe feeds: the RSS and Atom feeds ChefBot reads every day for new recipes. Admins only. A feed is
     read once when it is added, so a wrong address is refused straight away; what the daily checks find waits on the
     Recipes tab (StagedRecipes.svelte). Backups keep this list but not the recipes waiting. -->
<script>
  import { onMount } from 'svelte';
  import { run, toast, ask, onLive } from '../lib/app.svelte.js';
  import { api } from '../lib/api.js';
  import { pending, pendingClick } from '../lib/pending.js';
  import { ago, plural } from '../lib/format.js';
  import Plus from '@lucide/svelte/icons/plus';
  import Trash2 from '@lucide/svelte/icons/trash-2';
  import RefreshCw from '@lucide/svelte/icons/refresh-cw';

  let feeds = $state(null); // RecipeFeedResponse[]
  let url = $state('');

  const fetchFeeds = async () => { feeds = await api('GET', '/api/recipe-feeds'); };
  onMount(() => {
    run(fetchFeeds);
    // A check finished, or a recipe from a feed was added or dismissed.
    return onLive('recipes', async () => { try { await fetchFeeds(); } catch { /* keep what is shown */ } });
  });

  const add = (event) => {
    event.preventDefault();
    return pending(event, () => run(async () => {
      const feed = await api('POST', '/api/recipe-feeds', { url: url.trim() });
      url = '';
      await fetchFeeds();
      toast(`${feed.title ?? feed.url} was added. Its recipes appear on the Recipes tab once they are found.`);
    }));
  };

  async function remove(feed) {
    const confirmed = await ask({ title: `Remove ${feed.title ?? 'this feed'}?`, confirmLabel: 'Remove feed', danger: true,
      message: 'Recipes from it that are still waiting go too. Recipes already added stay in your recipes.' });
    if (!confirmed) return undefined;
    return run(async () => {
      await api('DELETE', `/api/recipe-feeds/${feed.id}`);
      await fetchFeeds();
    });
  }

  const checkNow = () => run(async () => {
    await api('POST', '/api/recipe-feeds/check');
    toast('Checking your feeds. New recipes appear on the Recipes tab as they are found.');
  });
</script>

<h2>Recipe feeds</h2>
<p class="muted">
  ChefBot reads these RSS or Atom feeds every day. Recipes on the pages they link to wait on the Recipes tab for
  someone to add them; pages that aren't recipes are passed over. Backups keep this list, not the recipes waiting.
</p>

<form class="row-actions add" onsubmit={add}>
  <label class="grow">Feed address
    <input type="text" inputmode="url" bind:value={url} required placeholder="https://example.com/feed" autocomplete="off">
  </label>
  <button type="submit" class="primary with-icon"><Plus size={16} />Add feed</button>
</form>

{#if feeds?.length}
  <ul class="feeds">
    {#each feeds as feed (feed.id)}
      <li class="card">
        <div class="about">
          <strong>{feed.title ?? feed.url}</strong>
          {#if feed.title}<span class="muted url">{feed.url}</span>{/if}
          <span class="muted">
            {feed.checkedAt ? `Last checked: ${ago(feed.checkedAt)}` : 'Not checked yet'}{feed.waiting ? ` · ${plural(feed.waiting, 'recipe')} waiting` : ''}
          </span>
          {#if feed.lastResult}<span class="result">{feed.lastResult}</span>{/if}
        </div>
        <button type="button" class="small with-icon" onclick={pendingClick(() => remove(feed))}
                aria-label="Remove {feed.title ?? feed.url}"><Trash2 size={14} />Remove</button>
      </li>
    {/each}
  </ul>
  <button type="button" class="with-icon" onclick={pendingClick(() => checkNow())}><RefreshCw size={16} />Check now</button>
{:else if feeds}
  <p class="card muted">No feeds yet. Many recipe sites have one at /feed or /rss.xml; look for an RSS link at the foot of their pages.</p>
{/if}

<style>
  .add { align-items: end; margin: 1rem 0; }
  .grow { flex: 1 1 18rem; display: grid; gap: .25rem; }
  .feeds { list-style: none; padding: 0; margin: 0 0 1rem; display: grid; gap: .5rem; }
  .feeds li { display: flex; flex-wrap: wrap; align-items: start; justify-content: space-between; gap: .5rem 1rem; }
  .about { display: grid; gap: .15rem; min-width: 0; flex: 1 1 16rem; }
  .url { overflow-wrap: anywhere; font-size: .9em; }
</style>
