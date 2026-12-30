// What a recipe's page does that axe can't see: scaling its amounts, adding it to the plan, and its cookbooks.
import { test, expect, open, library } from './fixtures.js';
import { recipeText } from '../src/lib/exporting.js';
import { gatherLines } from '../src/lib/sections.js';
import * as data from './data.js';

const tacos = `/recipes/${data.ids.tacos}`;

test('scaling a recipe changes its amounts and keeps the choice in the address', async ({ page }) => {
  await open(page, tacos);
  const ingredients = page.getByRole('region', { name: /^Ingredients/ });
  await expect(ingredients).toContainText('1/2 head cabbage');

  await ingredients.getByRole('button', { name: /^2×\W+8 servings$/ }).click();
  await expect(ingredients).toContainText('1200 g fish fillets');
  await expect(ingredients).toContainText('1 head cabbage');
  await expect(ingredients).toContainText('16 tortillas');
  await expect(page).toHaveURL(/\?serves=8$/);

  await ingredients.getByRole('button', { name: 'One serving fewer' }).click();
  await expect(ingredients).toContainText('5¼ limes');
  await page.reload();
  await expect(page.getByRole('spinbutton', { name: 'Servings' })).toHaveValue('7');

  await ingredients.getByRole('button', { name: 'Back to 4' }).click();
  await expect(ingredients).toContainText('3 limes');
  await expect(page).toHaveURL(new RegExp(`${tacos}$`));
});

test('adding a recipe to the plan sends the week, day, meal and servings chosen', async ({ page, api }) => {
  const week = data.planOn(data.nextSunday());
  let sent;
  api.set({
    'GET /api/plans': [data.summary(week)],
    'GET /api/plans/*': week,
    'POST /api/plans/meals': (request) => { sent = request.postDataJSON(); return week; },
  });
  await open(page, `${tacos}?serves=6`);
  await page.getByRole('link', { name: 'Add to plan' }).click();
  const dialog = page.getByRole('dialog', { name: 'Add Slaw Fish Tacos to the plan' });
  await dialog.getByRole('button', { name: /^Next week/ }).click();
  await dialog.getByRole('button', { name: /Beef and Barley Stew planned$/ }).click();
  await dialog.getByRole('radio', { name: 'Add alongside it' }).check();
  await dialog.getByRole('button', { name: /^Add to monday dinner/i }).click();

  await expect(dialog).toBeHidden();
  await expect(page.getByText(/Added Slaw Fish Tacos to Monday dinner for 6/)).toBeVisible();
  expect(sent).toEqual({
    recipeId: data.ids.tacos, weekStart: week.weekStart, date: week.meals[2].date, slot: 'Dinner', servings: 6, replaces: null,
  });
});

test('replacing a meal from a recipe page names the meal it replaces', async ({ page, api }) => {
  const week = data.planOn(data.nextSunday());
  let sent;
  api.set({
    'GET /api/plans': [data.summary(week)],
    'GET /api/plans/*': week,
    'POST /api/plans/meals': (request) => { sent = request.postDataJSON(); return week; },
  });
  await open(page, `${tacos}/plan`);
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: /^Next week/ }).click();
  await dialog.getByRole('button', { name: /Beef and Barley Stew planned$/ }).click();
  await dialog.getByRole('radio', { name: 'For the household (2)' }).check();
  await dialog.getByRole('button', { name: 'Replace Beef and Barley Stew' }).click();

  await expect(dialog).toBeHidden();
  expect(sent).toMatchObject({ servings: null, replaces: week.meals[2].id });
});

test('the first cookbook is made from a recipe, and ticking cookbooks puts it in or takes it out', async ({ page, api }) => {
  const made = { id: data.ids.weeknight, name: 'Weeknight', description: null, recipes: 0 };
  const sent = [];
  api.set({
    'POST /api/cookbooks': (request) => { sent.push(['made', request.postDataJSON().name]); return made; },
    'POST /api/cookbooks/*/recipes': (request) => { sent.push(['added', request.postDataJSON().recipeIds]); return { ...made, recipes: 1 }; },
    'DELETE /api/cookbooks/*/recipes/*': () => { sent.push(['removed']); return made; },
  });
  await open(page, tacos);
  await page.getByRole('button', { name: 'More actions for Slaw Fish Tacos' }).click();
  await page.getByRole('link', { name: 'Add to cookbook' }).click();
  const dialog = page.getByRole('dialog', { name: 'Cookbooks for Slaw Fish Tacos' });
  await expect(dialog).toContainText('Make the first one here');

  // Once it exists, the cookbook list answers with it.
  api.set({ ...library(data.recipes(), [made]) });
  await dialog.getByRole('textbox', { name: 'New cookbook' }).fill('Weeknight');
  await dialog.getByRole('button', { name: 'Make and add' }).click();
  const box = dialog.getByRole('checkbox', { name: 'Weeknight' });
  await expect(box).toBeChecked();
  await box.uncheck();
  await expect(box).not.toBeChecked();

  expect(sent).toEqual([['made', 'Weeknight'], ['added', [data.ids.tacos]], ['removed']]);
});

test('a recipe in parts shows each part under its heading, keeps them when edited and gathers the same food once', async ({ page, api }) => {
  const line = (text, quantity, unit, name, section) => ({ text, quantity, unit, name, note: null, section });
  const cookies = {
    ...data.recipes().find((recipe) => recipe.id === data.ids.tacos),
    name: 'Candy Cane Cookies', servings: 16, instructions: ['Mix and bake the cookies.', 'Stir the glaze and spread it.'],
    stepDetails: [
      { text: 'Mix and bake the cookies.', timers: [], headStart: null, ingredients: [0, 1], section: 'Cookies' },
      { text: 'Stir the glaze and spread it.', timers: [], headStart: null, ingredients: [2, 3], section: 'Glaze' },
    ],
    ingredients: ['1 cup flour', '1/4 tsp. peppermint extract', '3 cups powdered sugar', '1/4 tsp. peppermint extract'],
    ingredientDetails: [
      line('1 cup flour', 1, 'cup', 'flour', 'Cookies'),
      line('1/4 tsp. peppermint extract', 0.25, 'tsp', 'peppermint extract', 'Cookies'),
      line('3 cups powdered sugar', 3, 'cup', 'powdered sugar', 'Glaze'),
      line('1/4 tsp. peppermint extract', 0.25, 'tsp', 'peppermint extract', 'Glaze'),
    ],
  };
  api.set({ ...library([cookies]) });

  await open(page, tacos);
  const ingredients = page.getByRole('region', { name: /^Ingredients/ });
  await expect(ingredients.getByRole('heading', { name: 'Cookies' })).toBeVisible();
  await expect(ingredients.getByRole('heading', { name: 'Glaze' })).toBeVisible();
  const steps = page.getByRole('region', { name: 'Steps' });
  await expect(steps.getByRole('heading', { name: 'Glaze' })).toBeVisible();
  await expect(steps.getByRole('list').nth(1)).toHaveAttribute('start', '2');

  await open(page, `${tacos}/edit`);
  await expect(page.getByRole('textbox', { name: 'Ingredients, one per line' })).toHaveValue(
    'Cookies:\n1 cup flour\n1/4 tsp. peppermint extract\nGlaze:\n3 cups powdered sugar\n1/4 tsp. peppermint extract');
  await expect(page.getByRole('textbox', { name: 'Steps, one per line' })).toHaveValue(
    'Cookies:\nMix and bake the cookies.\nGlaze:\nStir the glaze and spread it.');

  await open(page, `${tacos}/cook`);
  await expect(page.getByText('½ tsp. peppermint extract')).toBeVisible();
  await expect(page.getByText('¼ tsp for Cookies · ¼ tsp for Glaze')).toBeVisible();
  await expect(page.getByText('0 of 3 set out')).toBeVisible();
  await page.getByRole('button', { name: 'Next' }).click();
  await page.getByRole('button', { name: 'Next' }).click();
  await expect(page.getByText('Step 2 of 2 · Glaze')).toBeVisible();
});

test('a recipe in parts is shared as text with each part under its heading', () => {
  const text = recipeText({
    name: 'Cookies', servings: 16, ingredients: ['1 cup flour', '3 cups sugar'], ingredientDetails: [{ section: 'Cookies' }, { section: 'Glaze' }],
    instructions: ['Bake.', 'Stir.'], stepDetails: [{ section: 'Cookies' }, { section: 'Glaze' }],
  });
  expect(text).toContain('Ingredients\nCookies:\n- 1 cup flour\nGlaze:\n- 3 cups sugar');
  expect(text).toContain('Steps\nCookies:\n1. Bake.\nGlaze:\n2. Stir.');
});

test('the gather list never adds up lines that hold a second amount', () => {
  const gathered = (line) => gatherLines({
    servings: 4, ingredients: [line, line],
    ingredientDetails: ['Dough', 'Glaze'].map((section) => ({ quantity: 1, unit: 'cup', name: 'sugar', section })),
  }, 4).map((entry) => entry.text);
  for (const line of ['1 cup plus 2 Tbsp. sugar', '1 cup (200 g) sugar', '1 cup plus a spoonful of sugar']) {
    expect(gathered(line), line).toEqual([line, line]);
  }
  expect(gathered('1 cup sugar, plus more for dusting')).toEqual(['2 cup sugar, plus more for dusting']);
});
