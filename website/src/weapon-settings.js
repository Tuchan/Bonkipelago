export function characterWeaponMode(value) {
  const key = String(value).toLowerCase();
  if (["off", "false", "0", "none", "null", "no", "disabled"].includes(key)) return "off";
  if (key === "all_weapons" || key === "2") return "all_weapons";
  return "vanilla";
}