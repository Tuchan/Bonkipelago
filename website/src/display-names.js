import gameData from "../../shared/game_data.json";

export function characterLabel(id) {
  return gameData.names.characters[id];
}

export function itemLabel(id) {
  return gameData.names.items[id];
}

export function weaponLabel(id) {
  return gameData.names.weapons[id];
}

export function enemyName(id) {
  return gameData.names.enemies[id];
}