// Recipes whose ingredients and steps come in parts, such as a cookie dough and its glaze. Each ingredient's and
// step's detail names its section; the page shows the parts under their headings, the recipe form writes each heading
// as a line ending in a colon ("Glaze:"), and cooking mode gathers the same food from every part as one amount.
import { niceAmount, niceNumber, scaledLines } from './scaling.js';

/** Another amount in what follows a line's first: any number, or "plus a splash" but not "plus more". */
const MORE_AMOUNTS = /[\d½⅓⅔¼¾⅕⅖⅗⅘⅙⅚⅛⅜⅝⅞]|\bplus\b(?!\s+(?:more|extra)\b)/i;

/** The recipe's ingredient details when they line up with its lines, else none. */
const detailsOf = (recipe) =>
  (recipe.ingredientDetails?.length === recipe.ingredients.length ? recipe.ingredientDetails : []);

/** The recipe's step details when they line up with its steps, else none. */
const stepDetailsOf = (recipe) =>
  (recipe.stepDetails && recipe.stepDetails.length === recipe.instructions?.length ? recipe.stepDetails : []);

/**
 * `items` (one per ingredient line of `recipe`) in runs by section: [{ section, items: [{ item, index }] }]. A recipe
 * without sections is one run whose section is null.
 */
export const inSections = (recipe, items) => runs(detailsOf(recipe), items);

/** The recipe's steps in runs by section, as `inSections` gives its ingredients. */
export const stepSections = (recipe) => runs(stepDetailsOf(recipe), recipe.instructions ?? []);

/** Lines as the recipe form shows them, each section's heading ("Glaze:") before its first line. */
const withHeadings = (sections) => sections
  .flatMap((run) => [...(run.section ? [`${run.section}:`] : []), ...run.items.map(({ item }) => item)])
  .join('\n');

/** `items` in runs that share a section, by the details at the same positions. */
function runs(details, items) {
  const found = [];
  items.forEach((item, index) => {
    const section = details[index]?.section ?? null;
    if (!found.length || found[found.length - 1].section !== section) found.push({ section, items: [] });
    found[found.length - 1].items.push({ item, index });
  });
  return found;
}

/** The ingredient lines as the recipe form shows them, with their sections' headings. */
export const ingredientText = (recipe) => (recipe ? withHeadings(inSections(recipe, recipe.ingredients)) : '');

/** The steps as the recipe form shows them, with their sections' headings. */
export const stepText = (recipe) => (recipe ? withHeadings(stepSections(recipe)) : '');

/**
 * What to set out before cooking `recipe` for `serves`: one entry per line, { text, parts }, except that lines written
 * the same apart from their amount, such as "¼ tsp. peppermint extract" in both a dough and its glaze, become one
 * line with the amounts added up. `parts` then says how it splits ("¼ tsp for Cookies") when the lines are in
 * sections. Lines worded differently ("butter, melted" and "butter, for greasing") and lines without a single amount
 * ChefBot read stay apart, and so do lines with another amount further on ("1 cup plus 2 Tbsp. sugar", "1 cup (120 g)
 * flour"), which adding up the first would leave wrong.
 */
export function gatherLines(recipe, serves) {
  const lines = scaledLines(recipe, serves);
  const details = detailsOf(recipe);
  const factor = serves / (recipe.servings || serves || 1);
  const entries = [];
  const byWording = new Map();
  lines.forEach((line, index) => {
    const detail = details[index];
    const single = detail?.quantity > 0 && line.scaled && line.amount && !/[-–]|to/.test(line.amount) && !MORE_AMOUNTS.test(line.rest);
    const key = single ? `${(detail.unit ?? '').toLowerCase()}|${line.rest.trim().replace(/\s+/g, ' ').toLowerCase()}` : null;
    const entry = key && byWording.get(key);
    if (entry) {
      entry.lines.push({ line, detail });
      return;
    }
    const fresh = { lines: [{ line, detail }] };
    entries.push(fresh);
    if (key) byWording.set(key, fresh);
  });
  return entries.map(({ lines: parts }) => {
    if (parts.length === 1) return { text: parts[0].line.text, parts: [] };
    const { line, detail } = parts[0];
    const total = parts.reduce((sum, part) => sum + part.detail.quantity, 0);
    const sectioned = parts.every((part) => part.detail.section);
    return {
      text: `${niceNumber(total * factor, detail.unit)}${line.rest}`,
      parts: sectioned ? parts.map((part) => `${niceAmount(part.detail.quantity * factor, part.detail.unit)} for ${part.detail.section}`) : [],
    };
  });
}
