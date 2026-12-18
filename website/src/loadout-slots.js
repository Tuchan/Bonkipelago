import { bounds } from "./random-ranges.js";

function count(option) {
  return document.querySelector(`run-start-count[option="${option}"]`);
}

function keepMax(startOption, maxOption) {
  const start = count(startOption);
  const cap = count(maxOption);
  const warning = document.createElement("p");
  warning.className = "starting-warning";
  start.closest(".run-start-settings").append(warning);
  const validate = () => {
    const [lowest] = bounds(startOption, start.value, 1, 7);
    const [, highest] = bounds(maxOption, cap.value, 1, 7);
    warning.hidden = lowest <= highest;
    warning.textContent = `${start.label} cannot exceed every possible value of ${cap.label}.`;
  };
  document.addEventListener("settings-applied", validate);
  for (const control of [start, cap]) control.addEventListener("range-change", validate);
  validate();
  const raise = () => {
    if (start.value > cap.value) cap.setValue(start.value);
    validate();
  };
  const lower = () => {
    if (cap.value < start.value) start.setValue(cap.value);
    validate();
  };
  start.addEventListener("click", raise);
  start.addEventListener("focusout", raise);
  cap.addEventListener("click", lower);
  cap.addEventListener("focusout", lower);
}

keepMax("starting_weapon_slots", "max_weapon_slots");
keepMax("starting_tome_slots", "max_tome_slots");