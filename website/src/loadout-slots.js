function count(option) {
  return document.querySelector(`run-start-count[option="${option}"]`);
}

function keepMax(startOption, maxOption) {
  const start = count(startOption);
  const cap = count(maxOption);
  const raise = () => {
    if (start.value > cap.value) cap.setValue(start.value);
  };
  const lower = () => {
    if (cap.value < start.value) start.setValue(cap.value);
  };
  start.addEventListener("click", raise);
  start.addEventListener("focusout", raise);
  cap.addEventListener("click", lower);
  cap.addEventListener("focusout", lower);
}

keepMax("starting_weapon_slots", "max_weapon_slots");
keepMax("starting_tome_slots", "max_tome_slots");