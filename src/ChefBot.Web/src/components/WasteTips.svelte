<!-- Food waste tips (lib/wasteTips.js), kept quiet: one line that opens to show them, or with `heading` a short list
     that is always open. Shows nothing when there are no tips, or when the household turned them off under Settings,
     Features. -->
<script>
  import { app } from '../lib/app.svelte.js';
  import HelpLink from './HelpLink.svelte';
  import Sprout from '@lucide/svelte/icons/sprout';
  import ChevronDown from '@lucide/svelte/icons/chevron-down';

  /** tips: { title, text }[]. label: the line that opens them. heading: a title to show them under instead, always open. */
  let { tips, label = '', heading = '' } = $props();

  const shown = $derived(app.features?.foodWasteTips ? tips : []);
</script>

{#snippet list()}
  <ul class="plain">
    {#each shown as tip (tip.title)}<li><strong>{tip.title}:</strong> {tip.text}</li>{/each}
  </ul>
  <!-- The guide is served by ChefBot, so it can't be opened offline. -->
  {#if !app.offline}<p class="guide"><HelpLink page="using/wasting-less-food">Guide: Wasting less food</HelpLink></p>{/if}
{/snippet}

{#if shown.length}
  {#if heading}
    <section class="tips open no-print" aria-labelledby="waste-tips-title">
      <h4 id="waste-tips-title"><Sprout size={18} aria-hidden="true" />{heading}</h4>
      {@render list()}
    </section>
  {:else}
    <details class="tips no-print">
      <summary><Sprout size={16} aria-hidden="true" />{label}<ChevronDown class="chevron" size={14} aria-hidden="true" /></summary>
      <div class="body">{@render list()}</div>
    </details>
  {/if}
{/if}

<style>
  .tips { font-size: .9rem; }
  summary { display: inline-flex; align-items: center; gap: .35rem; min-height: 1.5rem; border-radius: .3rem; color: var(--accent);
    cursor: pointer; list-style: none; }
  summary::-webkit-details-marker { display: none; }
  summary:hover { text-decoration: underline; }
  summary:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
  summary :global(svg) { flex: none; }
  details[open] summary :global(.chevron) { transform: rotate(180deg); }
  @media (prefers-reduced-motion: no-preference) { summary :global(.chevron) { transition: transform .15s; } }
  @media (pointer: coarse) { summary { min-height: 2.75rem; } }
  .body { margin-top: .35rem; padding: .4rem .8rem .5rem; border-radius: .4rem; background: var(--bg); }
  .tips ul.plain li { padding: .3rem 0; border: 0; }
  .guide { margin: .3rem 0 0; font-size: .85rem; }
  .open { width: 100%; max-width: 36rem; margin-top: 1rem; padding-top: 1rem; border-top: 1px solid var(--line); font-size: 1rem;
    text-align: left; color: var(--ink); }
  h4 { display: flex; align-items: center; gap: .4rem; margin: 0 0 .25rem; font-size: 1.05rem; }
  h4 :global(svg) { flex: none; color: var(--accent); }
</style>
