// The food waste tips: short ideas for using food up, keeping it longer and clearing up after cooking. Every tip was
// checked against the page named for it in docs/using/wasting-less-food.md, which lists them all with their sources.
// Change the two together, and never add a tip without a source: some of this is food safety advice.
//
// Foods are matched by the name ChefBot knows them by (config/ingredients.json), so "dried parsley" or "carrot juice"
// never gets the tip for the fresh food. A food with no tip shows nothing.

const HERBS_IN_WATER = ['cilantro', 'fresh coriander', 'parsley', 'mint'];
const SOFT_HERBS = [...HERBS_IN_WATER, 'basil', 'dill'];
const PEPPERS = ['bell pepper', 'red bell pepper', 'green bell pepper', 'yellow bell pepper', 'orange bell pepper',
  'red pepper', 'green pepper', 'yellow pepper', 'orange pepper', 'sweet pepper'];
const HARD_CHEESE = ['cheese', 'cheddar', 'parmesan', 'monterey jack', 'swiss cheese', 'provolone'];
const MEAT = ['chicken', 'chicken breast', 'chicken thigh', 'whole chicken', 'chicken drumstick', 'chicken wing', 'chicken tender',
  'beef', 'ground beef', 'chuck roast', 'stew meat', 'steak', 'brisket',
  'pork', 'pork shoulder', 'pork loin', 'pork chop', 'pork tenderloin', 'ground pork', 'turkey', 'ground turkey', 'turkey breast'];

/** For food in the pantry that should be used soon. */
const PANTRY_TIPS = [
  { foods: HERBS_IN_WATER, title: 'Keep it longer', text: 'Stand the stems in a glass of water in the fridge, loosely covered.' },
  { foods: ['basil'], title: 'Keep it longer', text: 'Keep it out of the fridge, with its stems in a little water, away from direct sun.' },
  { foods: SOFT_HERBS, title: 'Freeze it', text: 'Wash, pat dry, wrap and freeze. Use it in cooked dishes: it goes limp when it thaws.' },
  { foods: ['spinach', 'chard', 'swiss chard', 'rainbow chard'], title: 'Freeze it', text: 'Blanch for 2 minutes, cool, drain and pack.' },
  { foods: PEPPERS, title: 'Freeze it', text: 'Slice and freeze raw on a tray, then pack.' },
  { foods: ['banana'], title: 'Freeze it', text: 'Peel, mash and freeze ripe ones.' },
  { foods: ['lemon'], title: 'Freeze the juice', text: 'Scrub the fruit, then freeze the juice in an ice cube tray.' },
  { foods: ['milk'], title: 'Freeze it', text: 'It may change a little, so cook with it once it thaws.' },
  { foods: HARD_CHEESE, title: 'Freeze it', text: 'Hard cheese turns crumbly in the freezer, so cook with it once it thaws.' },
  { foods: ['yogurt', 'greek yogurt', 'sour cream'], title: 'Freeze it for cooking', text: 'Freezing spoils the smooth texture, but it still works in cooking.' },
  { foods: ['bread'], title: 'Use it stale', text: 'Turn stale bread into croutons or French toast.' },
  { foods: ['bread', 'peach', 'plum', 'strawberry', ...MEAT], title: 'Freeze it now', text: "Won't get to it in time? Freeze it today, with a label and date." },
  { foods: ['apple', 'banana', 'pear', 'avocado'], title: 'Store it apart', text: 'It gives off a gas that makes other produce spoil faster.' },
  { foods: ['strawberry', 'blackberry', 'blueberry', 'raspberry', 'cherry', 'grape'], title: 'Keep it longer', text: 'Wash them just before you eat them, not before.' },
  { foods: ['carrot', 'celery', 'onion', 'leek', 'mushroom'], title: 'Save the trimmings', text: 'Freeze clean ends and peels for broth.' },
  { foods: ['potato'], title: 'Check them first', text: "Throw out any that have turned green or sprouted. Cooking doesn't make them safe." },
];

/** For what is left over once a recipe's ingredients are trimmed. */
const TRIMMING_TIPS = [
  { foods: ['carrot'], title: 'Carrot tops', text: 'Chop the leaves finely and use them like parsley. Leave out the thick stems.' },
  { foods: ['beet'], title: 'Beet greens', text: 'Cook them as you would chard or kale. Young, tender ones can go in a salad.' },
  { foods: ['radish'], title: 'Radish greens', text: 'Cook them as you would chard or kale. Young, tender ones can go in a salad.' },
  { foods: ['turnip'], title: 'Turnip greens', text: 'Cook them as you would chard or kale. Young, tender ones can go in a salad.' },
  { foods: ['broccoli'], title: 'Broccoli stem and leaves', text: 'Keep them: you can eat them too.' },
  { foods: ['celery'], title: 'Celery leaves', text: 'Add them to soup, salad or a stir-fry, right at the end.' },
  { foods: ['leek'], title: 'Leek tops', text: 'Use the green part in soup or a stir-fry.' },
  { foods: ['asparagus'], title: 'Asparagus ends', text: 'Save them for soup or stock.' },
  { foods: ['rhubarb'], title: 'Rhubarb leaves', text: 'Never eat them: they are poisonous. They can be composted.' },
];

/** Vegetables whose ends and peels make good broth, as the tip names them. */
const BROTH = [
  ['onion', 'onion'], ['shallot', 'shallot'], ['carrot', 'carrot'], ['celery', 'celery'], ['garlic', 'garlic'], ['leek', 'leek'],
  ['mushroom', 'mushroom'], ['cremini', 'mushroom'], ['portobello', 'mushroom'], ['shiitake', 'mushroom'],
];
/** Cuts that come with bones, unless the line says boneless. "Whole chicken breast" is a cut, not a whole bird. */
const BONES = /\b(bone-in|whole (chicken|turkey)(?! (breast|thigh|leg|tender|cutlet))|chicken drumsticks?|chicken wings?)\b/i;
const leavesBones = (line) => BONES.test(line) && !/\bboneless\b/i.test(line);
/** Meals whose leftovers belong in the fridge; a cookie or a drink may not. */
const LEFTOVER_COURSES = ['Main', 'Breakfast'];

/** Lower case and singular, so "Carrots" and "carrot" are the same food. */
function plain(name) {
  const text = name.trim().toLowerCase();
  if (text.endsWith('ies')) return `${text.slice(0, -3)}y`;
  if (text.endsWith('oes')) return text.slice(0, -2);
  if (text.endsWith('ches') || text.endsWith('shes')) return text.endsWith('peaches') ? text.slice(0, -2) : text;
  return text.endsWith('s') && !text.endsWith('ss') && !text.endsWith('us') ? text.slice(0, -1) : text;
}

const matching = (tips, names) => tips.filter((tip) => tip.foods.some((food) => names.has(food)));
const namesOf = (recipe) => new Set((recipe.ingredientDetails ?? []).map((line) => plain(line.name)));

/** "Onion, carrot and celery" from ["onion", "carrot", "celery"]. */
function listed(words) {
  const text = words.length > 1 ? `${words.slice(0, -1).join(', ')} and ${words.at(-1)}` : words[0];
  return text[0].toUpperCase() + text.slice(1);
}

/** What in the recipe can be saved for broth, once each and in the recipe's order: ["onion", "carrot"]. */
function brothScraps(recipe) {
  const known = new Map(BROTH);
  return [...new Set([...namesOf(recipe)].filter((name) => known.has(name)).map((name) => known.get(name)))];
}

/**
 * Tips for a pantry item: only while it should be used soon. Once it has expired there are none, so ChefBot never
 * suggests eating food past its date.
 */
export const pantryTips = (item) => (item.freshness === 'ExpiringSoon' ? matching(PANTRY_TIPS, new Set([plain(item.name)])) : []);

/** Tips for a recipe's trimmings: tops, leaves and stems worth keeping, then what to save for broth. */
export function trimmingTips(recipe) {
  const tips = matching(TRIMMING_TIPS, namesOf(recipe));
  const scraps = brothScraps(recipe);
  if (scraps.length) tips.push({ title: `${listed(scraps)} ends`, text: 'Freeze clean ends and peels for broth.' });
  if (recipe.ingredients.some(leavesBones)) {
    tips.push({ title: 'Bones', text: 'Make stock from them within 2 days, or freeze them for later.' });
  }
  return tips;
}

/** Tips for the end of cooking: the leftovers, what to save and what to compost. None for a drink or a snack with no scraps. */
export function clearUpTips(recipe) {
  const scraps = brothScraps(recipe);
  const leftovers = LEFTOVER_COURSES.includes(recipe.course);
  if (!leftovers && !scraps.length) return [];
  return [
    ...(leftovers ? [{ title: 'Leftovers', text: 'Into the fridge within 2 hours. Eat within 3 to 4 days, or freeze.' }] : []),
    ...(scraps.length ? [{ title: 'Save for broth', text: `${listed(scraps)} ends. They freeze well.` }] : []),
    { title: 'Compost', text: 'Other fruit and vegetable scraps. At home, leave out meat, dairy and fat.' },
  ];
}
