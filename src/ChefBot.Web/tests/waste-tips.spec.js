// The food waste tips (src/lib/wasteTips.js): which foods get one, where they show, and the switch that turns them off.
import { test, expect, open } from './fixtures.js';
import * as data from './data.js';
import { clearUpTips, pantryTips, trimmingTips } from '../src/lib/wasteTips.js';

const item = (name, freshness = 'ExpiringSoon') => ({ name, freshness });
const recipe = (names, extra = {}) => ({
  course: 'Main', ingredients: names, ingredientDetails: names.map((name) => ({ text: name, name })), ...extra,
});
const titles = (tips) => tips.map((tip) => tip.title);
const noPlan = { 'GET /api/plans': [], 'GET /api/pantry': data.pantryToUseSoon() };

test('a pantry item gets tips only while it should be used soon', () => {
  expect(titles(pantryTips(item('cilantro')))).toEqual(['Keep it longer', 'Freeze it']);
  expect(pantryTips(item('cilantro', 'Fresh'))).toEqual([]);
  // Never past its date: ChefBot must not suggest eating expired food.
  for (const name of ['chicken thigh', 'milk', 'cilantro']) expect(pantryTips(item(name, 'Expired'))).toEqual([]);
});

test('foods match in the plural, and only the fresh food matches', () => {
  for (const name of ['Bananas', 'strawberries', 'peaches', 'potatoes', 'chicken thighs', 'cherries']) {
    expect(pantryTips(item(name)), name).not.toEqual([]);
  }
  for (const name of ['dried parsley', 'chicken broth', 'banana chips', 'coconut milk', 'salmon']) {
    expect(pantryTips(item(name)), name).toEqual([]);
  }
});

test('no food is given the same tip title twice', () => {
  for (const name of ['bread', 'strawberry', 'banana', 'basil', 'mint', 'carrot']) {
    const found = titles(pantryTips(item(name)));
    expect(new Set(found).size, name).toBe(found.length);
  }
});

test('a recipe names its own trimmings, and bones only when it has them', () => {
  expect(titles(trimmingTips(recipe(['carrot', 'celery', 'onion', 'cremini', 'mushroom']))))
    .toEqual(['Carrot tops', 'Celery leaves', 'Carrot, celery, onion and mushroom ends']);
  expect(titles(trimmingTips(recipe(['2 lb bone-in chicken thighs'])))).toEqual(['Bones']);
  expect(titles(trimmingTips(recipe(['1 whole chicken, about 4 lb'])))).toEqual(['Bones']);
  for (const line of ['2 lb boneless skinless chicken thighs', '2 lb boneless chicken wings', '1 whole chicken breast']) {
    expect(trimmingTips(recipe([line])), line).toEqual([]);
  }
});

test('the end of cooking mentions leftovers for a meal, not for a drink', () => {
  expect(titles(clearUpTips(recipe(['rice'])))).toEqual(['Leftovers', 'Compost']);
  expect(clearUpTips(recipe(['lemon'], { course: 'Drink' }))).toEqual([]);
});

test('tips start folded away in the pantry, and expired food has none', async ({ page, api }) => {
  api.set({ ...noPlan });
  await open(page, '/pantry');
  const soon = page.locator('#use-soon');
  await expect(soon.getByText('cream', { exact: true })).toBeVisible();
  await expect(soon.getByText('Ways to use up cream')).toHaveCount(0);
  await expect(page.getByText('Blanch for 2 minutes')).toBeHidden();
  await soon.getByText('Ways to use up spinach').click();
  await expect(page.getByText('Blanch for 2 minutes')).toBeVisible();
});

test('turning the tips off hides them everywhere', async ({ page, api }) => {
  let sent;
  api.set({ ...noPlan, 'PUT /api/features': (request) => { sent = request.postDataJSON(); return sent; } });
  await open(page, '/settings/features');
  await page.getByRole('checkbox', { name: /^Food waste tips/ }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Saved' })).toBeVisible();
  expect(sent).toEqual({ foodWasteTips: false });

  await page.getByRole('link', { name: 'Pantry' }).click();
  await expect(page.locator('#use-soon')).toBeVisible();
  await expect(page.getByText(/^Ways to use up/)).toHaveCount(0);

  api.set({ 'GET /api/features': { foodWasteTips: false } });
  await open(page, `/recipes/${data.ids.stew}`);
  await expect(page.getByRole('region', { name: /^Ingredients/ })).toContainText('carrots');
  await expect(page.getByText(/^Use the trimmings/)).toHaveCount(0);
  await open(page, `/recipes/${data.ids.stew}/cook`);
  await page.getByRole('combobox', { name: 'Go to' }).selectOption('Done');
  await expect(page.getByRole('heading', { name: "That's every step" })).toBeVisible();
  await expect(page.getByText('Before you clear up')).toHaveCount(0);
});

test('cooking mode ends with what to do with leftovers and scraps', async ({ page }) => {
  await open(page, `/recipes/${data.ids.stew}/cook`);
  await page.getByRole('combobox', { name: 'Go to' }).selectOption('Done');
  await expect(page.getByRole('region', { name: 'Before you clear up' })).toContainText('Into the fridge within 2 hours');
});
