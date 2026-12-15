<!-- Previous and Next for a list shown a page at a time, with "Page 2 of 3" between them. Hidden when there is only one
     page. Used by the recipe library and the recipes waiting from the feeds. -->
<script>
  /** label: what the pages are of, for screen readers. page: the one shown, from 1. onturn(page): asked for another. */
  let { label, page, pageCount, onturn } = $props();
</script>

{#if pageCount > 1}
  <nav aria-label={label}>
    <button type="button" class="small" disabled={page <= 1} onclick={() => onturn(page - 1)}>Previous</button>
    <span class="muted" aria-live="polite">Page {page} of {pageCount}</span>
    <button type="button" class="small" disabled={page >= pageCount} onclick={() => onturn(page + 1)}>Next</button>
  </nav>
{/if}

<style>
  nav { display: flex; justify-content: center; align-items: center; gap: 1rem; margin-top: 1rem; }
</style>
