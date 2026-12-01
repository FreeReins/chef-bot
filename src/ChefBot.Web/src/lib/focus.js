// Puts the cursor in the first box to type in, so a dialog or panel can be filled in without reaching for the mouse.
// Choices (selects, checkboxes, radios), file pickers and buttons are passed over: tabbing to them is no slower.

const TYPEABLE = 'textarea, input:not([type="checkbox"], [type="radio"], [type="file"], [type="hidden"], '
  + '[type="button"], [type="submit"], [type="reset"], [type="image"], [type="range"], [type="color"])';

/** Focuses the first enabled text field inside `container`; returns whether it found one. */
export function focusFirstField(container) {
  const field = [...(container?.querySelectorAll(TYPEABLE) ?? [])].find((element) => !element.disabled && !element.readOnly);
  field?.focus();
  return Boolean(field);
}
