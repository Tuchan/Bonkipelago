import gameData from "../../shared/game_data.json" with { type: "json" };
import { preview } from "./chest-price.js";
import { stageCountKey, tierFilter } from "./goal-options.js";
import { STARTING_ITEM_RARITIES } from "./item-names.js";
import { bounds } from "./random-ranges.js";
import { tiers } from "./tiers.js";

const list = new Intl.ListFormat("en");
const join = names => list.format(names);
const alternatives = new Intl.ListFormat("en", { type: "disjunction" });
const character = id => gameData.names.characters[id] ?? id;
const enabled = value => value === true || value === "true";
const quantity = (n, name) => `${n} ${name}${n === 1 ? "" : name.endsWith("s") ? "es" : "s"}`;
const wins = n => quantity(n, "win");
const chars = n => quantity(n, "character");
const span = ([low, high]) => low === high ? low : `${low}-${high}`;

function values(s) {
  return (key, fixed = s[key], max = Infinity, min = 0) =>
    span(bounds(key, fixed ?? 0, min, max, s.ranges ?? {}));
}

function onTiers(selected) {
  if (selected.length === tiers.length) return "on any tier";
  return `on ${alternatives.format(selected)}`;
}

function characterTargets(s, prefix, counts, rank = false) {
  const number = values(s);
  const groups = new Map();
  for (const id of s.enabled_characters) {
    const target = number(`${prefix}.${id}`, counts?.[id], 999);
    if (!target) continue;
    if (!groups.has(target)) groups.set(target, []);
    groups.get(target).push(character(id));
  }
  return [...groups].map(([n, names]) => {
    const all = names.length === s.enabled_characters.length && names.length > 1;
    const who = all ? "every enabled character" : join(names);
    if (rank) return `Reach rank ${n} with ${who}.`;
    return `Get ${wins(n)}${!all && names.length > 1 ? " each" : ""} with ${who}.`;
  }).join(" ");
}

function characterGoal(s, kind) {
  const mode = s[`goal_${kind}_mode`];
  if (!mode || mode === "off") return "";
  const number = values(s);
  const rank = kind === "level";
  const selected = tierFilter(s.goal_win_tier);
  if (!rank && !selected.length) return "";
  const target = mode === "each_character" ? number(`goal_character_${kind}s`) : number(`goal_${kind}_target`);
  let text;
  if (mode === "per_character") {
    text = characterTargets(s, `goal_${kind}s`, s[`goal_${kind}s`], rank);
  } else {
    if (!target) return "";
    const count = number(`goal_${kind}_size`, undefined, s.enabled_characters.length, 1);
    const goal = rank ? `Reach rank ${target}` : `Get ${wins(target)}`;
    if (mode === "each_character") text = `${goal} with every enabled character.`;
    else {
      const who = mode === "random_group" ? `The generator picks ${chars(count)} at random when you export.`
        : `Choose any ${chars(count)} as you play.`;
      text = `${who} ${goal} with ${count === 1 ? "that character" : "each one"}.`;
    }
  }
  if (!text) return "";
  if (rank) return text + " Your saved rank counts across runs.";
  if (selected.length === tiers.length) return text + " Wins on any tier count.";
  return text + ` Only wins ${onTiers(selected)} count.`;
}

export function goalRows(s) {
  const rows = [];
  const number = values(s);
  const total = s.enabled_characters.length;
  const unlock = "goal-unlock-goals";
  const specific = "goal-character-goals";
  let text;
  switch (s.goal_characters) {
    case "all":
      text = total === 1 ? `Unlock ${character(s.enabled_characters[0])}.` : `Unlock all ${chars(total)}.`;
      break;
    case "percent": {
      const percent = bounds("goal_character_percent", s.goal_character_percent, 1, 100, s.ranges ?? {});
      const count = span(percent.map(n => Math.ceil(n * total / 100)));
      text = `Unlock ${span(percent)}% of the roster (${count} of ${total}).`;
      break;
    }
    case "amount":
      text = `Unlock any ${number("goal_character_amount", undefined, total, 1)} of the ${chars(total)}.`;
      break;
    case "specific": {
      const names = s.goal_character_list.filter(id => s.enabled_characters.includes(id));
      if (names.length) text = `Unlock ${join(names.map(character))}.`;
      break;
    }
  }
  if (text) rows.push({ label: "Unlock Characters", icon: "finish/CageKey", target: unlock, text: text + " Starting characters count." });
  if (s.goal_track === "separate") {
    rows.push({ label: "Checks and Items", icon: "finish/allQuests", target: unlock,
      text: `Complete ${number("goal_checks")}% of your checks and receive ${number("goal_items")}% of your items. Meet both targets.` });
  } else if (s.goal_track === "progress") {
    rows.push({ label: "Combined Progress", icon: "tomes/Xp", target: unlock,
      text: `Reach ${number("goal_progress")}% progress, the average of your checks completed and items received.` });
  }
  const stage = s.goal_stage_mode;
  const selected = tierFilter(s.goal_stage_tier);
  if (stage !== "off" && selected.length) {
    const n = number("goal_stage_wins");
    let instruction;
    if (stage === "total" && n) {
      instruction = `Get ${wins(n)} in total ${onTiers(selected)}.`;
    } else if (stage === "overall" && n) {
      const where = selected.length === tiers.length ? `on each of the ${tiers.length} tiers`
        : selected.length === 1 ? `on ${selected[0]}` : `on each of these tiers - ${join(selected)}`;
      instruction = `Get ${wins(n)} ${where}.`;
    } else if (stage === "per_tier") {
      const targets = selected.flatMap(tier => {
        const count = number(stageCountKey(tier));
        return count ? [`${wins(count)} on ${tier}`] : [];
      });
      if (targets.length) instruction = `Get ${join(targets)}.`;
    }
    if (instruction) {
      if (enabled(s.goal_stage_unique)) instruction += stage === "total"
        ? " Each character can count only once across all selected tiers."
        : " Each character can count once per tier.";
      rows.push({ label: "Stage Wins", icon: "finish/Challenges1", target: "goal-world-goals", text: instruction, wins: true });
    }
  }
  const win = characterGoal(s, "win");
  if (win) rows.push({ label: "Character Wins", icon: "finish/HatCrown", target: specific, text: win, wins: true });
  if (s.goal_tier_mode === "on") {
    for (const tier of tiers) {
      const targets = characterTargets(s, `goal_tier_wins.${tier}`, s.goal_tier_wins[tier]);
      if (targets) rows.push({ label: tier, icon: "finish/HatCrown", target: specific, text: targets, wins: true });
    }
  }
  const rank = characterGoal(s, "level");
  if (rank) rows.push({ label: "Character Ranks", icon: "finish/Star", target: specific, text: rank });
  return rows;
}

export function completionRow(s) {
  const mode = s.character_completion;
  if (!mode || mode === "off") return null;
  const number = values(s);
  const targets = [];
  if (mode !== "chests") targets.push(`${number("character_completion_quests")}% of their assigned quests`);
  if (mode !== "quests") targets.push(`${number("character_completion_chests")}% of their Archipelago chest checks`);
  return {
    label: "Character Completion (optional)", target: "intro-character-completion", icon: "finish/Star",
    text: `You can complete a character by finishing ${join(targets)}. Each target rounds up.`,
    note: "Rooms with automatic release send that character's remaining checks for you. Otherwise, choose Finish in Unlocks. You can keep playing that character.",
  };
}

function questLine(q, roster, action) {
  const limits = Object.entries(q.ranges ?? {}).filter(([key]) => key !== "characterCount");
  const description = end => action({ ...q, ...Object.fromEntries(limits.map(([key, pair]) => [key, pair[end]])) });
  const first = description(0);
  const last = limits.length ? description(1) : first;
  let text = first === last ? first : `${first} - ${last}`;
  if (!text) return "Choose a quest target.";
  if (q.scope === "character") {
    const pool = (q.characters ?? roster).filter(id => roster.includes(id));
    const count = q.ranges?.characterCount ? span(q.ranges.characterCount) : q.character_count ?? pool.length;
    const who = pool.length === roster.length ? "all enabled characters" : join(pool.map(character));
    text += count === pool.length ? ` · ${who}` : ` · ${count} drawn from ${who}`;
  }
  if (q.progression === "exclude") text += " · No progression items";
  if (q.combat_logic === "expert") text += " · Expert combat";
  return text;
}

function priceList(prices) {
  const steps = [];
  for (const price of prices) {
    const last = steps.at(-1);
    if (last?.price === price) last.count++;
    else steps.push({ price, count: 1 });
  }
  if (steps.length === 1) return steps[0].price ? `Each costs ${steps[0].price} silver.` : "All checks are free.";
  return "Silver per chest, in order: " + steps.map(({ price, count }) =>
    count === 1 ? price : `${price} for ${count} chests`).join(" > ") + ".";
}

export function locationRows(s, questAction) {
  const rows = [];
  const number = values(s);
  const checks = number("chest_locations");
  const spawns = number("archipelago_chests");
  const steps = number("chest_upgrade_steps");
  const chest = { label: "Archipelago Chests", target: "archipelago-chests", icon: "finish/ArchipelagoChest" };
  if (checks) {
    const limit = s.ranges?.chest_locations?.[1] ?? s.chest_locations;
    const { prices, error } = preview(s.chest_silver_prices, s.chest_silver_formula, limit);
    const sends = checks === 1 ? "The first chest each character opens sends a check."
      : `Each character can send ${checks} checks across runs, one per chest.`;
    rows.push({ ...chest,
      text: `${spawns} spawn per map${steps ? " before upgrades" : ""}. ${sends} After the last check, chests give regular items.`,
      note: error ? "Check the silver price formula." : priceList(prices) });
  } else if (spawns) {
    rows.push({ ...chest, text: `${spawns} spawn per map and give regular items.` });
  }
  if (steps) {
    const extra = number("chest_upgrade_chests");
    const discount = number("chest_upgrade_discount");
    const changes = [];
    if (extra) changes.push(`add ${quantity(extra, "chest")} per map from the next stage`);
    if (discount) changes.push(`cut silver prices by ${discount}%`);
    if (changes.length) rows.push({ label: "Chest Upgrades", target: "archipelago-chests-upgrades", icon: "finish/psd_Chest",
      text: `Collect up to ${quantity(steps, "upgrade")}. Each one lets you ${join(changes)}.` });
  }
  const shop = number("shop_locations");
  if (shop) {
    const names = { off: "Only check numbers are shown.", slot: "You can see who gets each item.",
      both: "You can see each item and who gets it." };
    const requires = enabled(s.shop_character_requirements) ? " Unlock more characters to access later checks." : " All are available from the start.";
    const variance = number("shop_price_variance");
    const price = `${number("shop_price_progression")} for progression, ${number("shop_price_useful")} for useful items and ${number("shop_price_filler")} for filler${s.traps.length ? " and traps" : ""}`;
    rows.push({ label: "Shop Checks", target: "shop-shop-checks", icon: "fillers/silver",
      text: `Buy ${quantity(shop, "one-time check")} with silver.${requires} ${names[s.shop_names]} Base prices are ${price}.`
        + (variance ? ` Each can vary by up to ${variance} silver.` : "") });
  }
  for (const scope of ["global", "character"]) {
    const quests = s.quests.filter(q => q.scope === scope);
    if (!quests.length) continue;
    const global = scope === "global";
    rows.push({ label: global ? "Global Quests" : "Character Quests", target: global ? "quests-global" : "quests-per-character",
      icon: global ? "finish/allQuests" : "finish/icon_question",
      text: global ? "Complete each objective once across your roster to send a check."
        : "Each assigned character can send a separate check for the same objective.",
      objectives: quests.map(q => questLine(q, s.enabled_characters, questAction)) });
  }
  return rows;
}

function startingPool(rows, label, target, pool, count, noun, prioritize = false) {
  if (!count) return;
  const fixed = count === pool.length;
  const kind = noun + "s";
  let text = fixed ? `Start with ${count === 1 ? gameData.names[kind][pool[0]] : `all ${count} ${kind} shown`} unlocked.`
    : `Start with ${count} of these ${quantity(pool.length, noun)} unlocked at random.`;
  if (!pool.length) text = `Choose the starting ${kind} in Start.`;
  else if (noun === "item") text += " Unlocked items can appear during runs.";
  if (!fixed && prioritize) text += " Characters without individual win targets get priority.";
  rows.push({ label, target, text, collection: { kind, ids: pool } });
}

function startRows(s, rows, number) {
  const roster = s.enabled_characters;
  if (roster.length !== gameData.characters.length) {
    rows.push({ label: "Character Pool", target: "intro-character-pool", collection: { kind: "characters", ids: roster },
      text: roster.length ? `Only the ${chars(roster.length)} shown can be unlocked in this world.` : "No characters are enabled." });
  }
  startingPool(rows, "Starting Characters", "start-starting-characters", s.starting_characters,
    number("starting_character_count", undefined, roster.length), "character",
    s.goal_tier_mode === "on" || ["per_character", "random_group"].includes(s.goal_win_mode));
  if (s.starting_item_mode === "rarity") {
    for (const rarity of STARTING_ITEM_RARITIES) {
      const id = rarity.toLowerCase();
      startingPool(rows, `${rarity} items`, "start-starting-items", s.starting_items.filter(item => gameData.items[item] === id),
        number(`starting_item_${id}`), "item");
    }
  } else {
    startingPool(rows, "Starting Items", "start-starting-items", s.starting_items,
      number("starting_item_count"), "item");
  }
  const forced = Object.entries(s.forced_items).map(([name, count]) => `${number(`forced.${name}`, count)} X ${name}`);
  if (forced.length) rows.push({ label: "Guaranteed Items", icon: "items/Backpack", target: "archipelago-settings-start-items",
    text: `You receive these at the start of the game. ${forced.join(", ")}.` });
  const slots = ["weapon", "tome"].map(kind => {
    const start = number(`starting_${kind}_slots`);
    const max = number(`max_${kind}_slots`);
    return typeof start === "number" && start === max ? quantity(start, `${kind} slot`) : `${quantity(start, `${kind} slot`)} (up to ${max})`;
  });
  const upgrades = ["weapon", "tome"].some(kind =>
    (s.ranges?.[`starting_${kind}_slots`]?.[0] ?? s[`starting_${kind}_slots`]) <
    (s.ranges?.[`max_${kind}_slots`]?.[1] ?? s[`max_${kind}_slots`]));
  rows.push({ label: "Equipment Slots", icon: "tomes/Quantity", target: "start-weapon-and-tome-slots",
    text: `Start each run with ${join(slots)}.` + (upgrades ? " Each slot upgrade adds one space." : "") });
  if (s.randomize_character_weapons !== "off") rows.push({ label: "Starting Weapons", icon: "finish/Weapons", target: "start-character-weapons",
    text: s.randomize_character_weapons === "all_weapons" ? "Each character gets a new starter drawn from all weapons, with no repeats."
      : "Characters swap their usual starting weapons. No one keeps their own or shares a weapon." });
}

function mapRows(s, rows, number) {
  const gates = s.map_gate === "all" ? ["items", "progress", "characters"] : s.map_gate.split("_");
  const items = gates.includes("items");
  const progressive = s.map_progression === "progressive_tiers";
  const rules = [];
  if (progressive) rules.push("Start on Forest 1. Each Forest item opens the next tier.");
  const simple = progressive && items && gates.length === 1;
  if (simple) rules.push("Desert and Graveyard start locked. Their items open one tier at a time.");
  for (const name of simple ? [] : ["Desert", "Graveyard"]) {
    const prefix = `map_${name.toLowerCase()}`;
    const requirements = [];
    if (items) requirements.push(progressive ? `the first ${name} tier item` : `the ${name} map item`);
    const progress = number(prefix + "_progress");
    const count = number(prefix + "_characters");
    if (gates.includes("progress") && progress) requirements.push(`${progress}% of distinct progression items`);
    if (gates.includes("characters") && count) requirements.push(`${quantity(count, "unlocked character")}`);
    rules.push(requirements.length ? `${name} requires ${join(requirements)}.` : `${name} is open from the start.`);
  }
  if (items && progressive && gates.length > 1) rules.push("Further Desert items open its next tiers.");
  if (!progressive) rules.push("Beat the previous tier to open the next one.");
  rows.push({ label: "Maps", icon: "finish/ForestIconBig", target: "maps", text: rules.join(" ") });
  if (s.fogged_map !== "off") rows.push({ label: "Fog", icon: "traps/map_fog", target: "start-fogged-map",
    text: `Your starting view is ${number("fog_vision")}. ` + (s.fogged_map === "progressive"
      ? `Collect ${number("fog_steps")} Progressive Fog items to reveal the world and map in steps.`
      : "Find the fog unlock to reveal the world and map.") });
}

function runRows(s, rows, number) {
  if (!enabled(s.item_stack_caps)) rows.push({ label: "Item Stack Caps", icon: "items/OverpoweredLamp", target: "run-item-stack-caps",
    text: "Item stack limits are removed. You can keep collecting copies of the same item during a run." });
  if (enabled(s.run_start_items)) {
    const once = s.run_start_item_timing === "once_per_run";
    const extras = STARTING_ITEM_RARITIES.flatMap(rarity => {
      const n = number("run_start_" + rarity.toLowerCase());
      return n ? [`${n} ${rarity}`] : [];
    });
    const text = `At the start of each ${once ? "run" : "tier"}, every upgrade you've collected grants a random unlocked item of its rarity. `
      + (once ? "New upgrades take effect next run." : "New upgrades also grant an item immediately.")
      + " The pool has one upgrade per rarity" + (extras.length ? `, plus ${join(extras)}.` : ".");
    rows.push({ label: "Run Start Items", icon: "items/Clover", target: "run-run-start-items", text });
  }
  const powers = Object.keys(gameData.powerups).filter(id => s.powerups[id]);
  if (powers.length) rows.push({ label: "Powerups", icon: "powerups/rage", target: "run-powerups",
    text: `${join(powers.map(id => gameData.powerups[id].name))} ${powers.length === 1 ? "needs its own unlock before it can drop" : "each need their own unlock before they can drop"}.`,
    collection: { kind: "powerups", ids: powers } });
  const locks = [];
  if (s.shrine_randomization !== "off") locks.push("shrines");
  for (const [key, name] of Object.entries({
    moai_unlock: "Moai", balance_shrine: "the Balance Shrine", succ_shrine: "the Shrine of Succ",
    tumbleweed_unlock: "tumbleweeds", crypt_unlock: "the Graveyard crypt",
  })) {
    if (enabled(s[key])) locks.push(name);
  }
  const separate = [];
  for (const [key, name, split] of [
    ["shady_guys", "Shady Guys", "each Shady Guy hat color"],
    ["microwave", "microwaves", "each microwave rarity"],
    ["pots", "pots", "normal and silver pots"],
    ["chests", "regular chests", "each non-Archipelago chest type"],
    ["difficulty_shrines", "Greed, Challenge and Boss Curse shrines together", "Greed, Challenge and Boss Curse shrines"],
  ]) {
    if (s[key] === "unlock") locks.push(name);
    else if (s[key] !== "off") separate.push(split);
  }
  const rules = [];
  if (locks.length) rules.push(`Find the corresponding unlock to use ${join(locks)}.`);
  if (separate.length) rules.push(`Separate unlocks are required for ${join(separate)}.`);
  if (s.shrine_randomization === "charge_and_stats") rules.push("Shrines only offer unlocked stats. Unlock at least one before charging a shrine.");
  if (rules.length) rows.push({ label: "World Unlocks", icon: "finish/CageKey", target: "run-unlocks", text: rules.join(" ") });
  const limits = ["Refresh", "Skip", "Banish"].flatMap(label => {
    const n = number(`shop_${label.toLowerCase()}_max`);
    return n === 6 ? [] : [`${n} ${label}`];
  });
  if (limits.length) rows.push({ label: "Shop Upgrades", icon: "items/Wrench", target: "shop-refresh-skip-and-banish",
    text: `You can collect up to ${join(limits)} upgrades. Each adds one use per run.` });
}

function trapEffect(trap, number) {
  const n = key => number(`trap.${trap.id}.${key}`, trap[key]);
  const duration = () => quantity(n("duration"), "second");
  switch (trap.id) {
    case "lose_money": return `Lose ${n("percent")}% of your gold.`;
    case "slow_player": return `Move at ${n("speed")}% speed for ${duration()}.`;
    case "swarm_spawn": return `Face a swarm for ${duration()}.`;
    case "enemy_speedup": return `Enemies move at ${n("speed")}% speed for ${duration()}.`;
    case "random_warp": return `Warp ${quantity(n("distance"), "unit")} in a random direction.`;
    case "disable_jump": return `You cannot jump for ${duration()}.`;
    case "tornado_spawn": return `Spawn ${n("multiplier")} X 25 tornadoes.`;
    case "greed_shrine": return `Raise difficulty by ${quantity(n("steps"), "Greed Shrine step")}.`;
    case "miniboss_spawn": return `Face ${quantity(n("minibosses"), "miniboss")} with ${n("multiplier")}X health and damage.`;
    case "remove_item": return `Lose ${quantity(n("items"), "item")} from your current run.`;
    case "map_fog": return `Fog limits your view to ${n("vision")} for ${duration()}.`;
    case "boss_curse": return `Gain ${quantity(n("curses"), "Boss Curse")}.`;
    case "chest_price_increase": return "Raise the gold price of regular chests by one step.";
  }
}

function currency(s, id, number) {
  const key = "reward_" + id;
  if (s[key + "_mode"] === "chest_price") {
    const reference = id === "gold" ? "normal" : "Archipelago";
    return `${number(key + "_percent")}% of the ${reference} chest price during a run`;
  }
  const variance = number(key + "_variance");
  return `${number(key + "_amount")}${variance ? ` ± ${variance}` : ""} ${id}${id === "silver" ? " immediately" : ""}`;
}

function rewardRows(s, rows, number) {
  const rewards = [];
  for (const [id, label] of Object.entries({ chest: "free chest", moai: "free Moai", shrine: "free shrine", gold: "gold", silver: "silver" })) {
    const n = number("reward_" + id);
    if (!n) continue;
    const value = ["gold", "silver"].includes(id) ? ` (${currency(s, id, number)})` : "";
    rewards.push(`${n} X ${label}${value}`);
  }
  const inPool = [];
  const unlocked = [];
  for (const name of ["skins", "hats"]) (enabled(s[name + "_in_pool"]) ? inPool : unlocked).push(name);
  const cosmetics = [];
  if (inPool.length) cosmetics.push(`You can receive ${join(inPool)} as filler. ` + (inPool.includes("skins")
    ? "Collect every skin in the pool to unlock the rest. If none fit, all skins start unlocked." : ""));
  if (unlocked.length) {
    cosmetics.push(`You start with all ${join(unlocked)} unlocked. Their places go to ` + (rewards.length
      ? "extra rewards in the proportions below." : "an even mix of gold, silver, free chests, shrines and Moai."));
  }
  rows.push({ label: "Cosmetics", icon: "finish/HatFrogBlue", target: "filler", text: cosmetics.join(" ") });
  if (rewards.length) rows.push({ label: "Extra Rewards", icon: "gold", target: "filler-extra-rewards",
    text: `The pool includes ${join(rewards)}.` });
  if (s.traps.length) {
    rows.push({ label: "Traps", target: "traps", text: "These traps are in your item pool. When a check sends you one, its effect applies during a run.",
      traps: s.traps.map(trap => ({ id: trap.id, count: number(`trap.${trap.id}.count`, trap.count), effect: trapEffect(trap, number) })) });
  }
}

export function playRows(s) {
  const rows = [];
  const number = values(s);
  startRows(s, rows, number);
  mapRows(s, rows, number);
  runRows(s, rows, number);
  rewardRows(s, rows, number);
  if (s.death_link_deaths) {
    const deaths = number("death_link_deaths");
    const rules = [deaths === 1 ? "Every death sends a Death Link." : `Send a Death Link after every ${deaths} deaths.`,
      "A Death Link kills the other linked players. Receiving one kills you."];
    if (deaths !== 1) rules.push(enabled(s.death_link_reset_on_receive) ? "Incoming deaths reset your count." : "Incoming deaths keep your count.");
    rules.push(enabled(s.death_link_forced_death) ? "Final swarm deaths count." : "Final swarm deaths do not count.");
    if (s.death_link_message.trim()) rules.push(`Message "${s.death_link_message.trim()}"`);
    rows.push({ label: "Death Link", icon: "items/DemonicSoul", target: "death-link", text: rules.join(" ") });
  }
  const placement = [];
  if (s.reward_preference !== "both" && s.quests.length && number("chest_locations")) {
    placement.push(`Important items favor ${s.reward_preference} when placement rules allow.`);
  }
  const balance = number("progression_balancing");
  if (balance !== 50) placement.push(balance
    ? `Progression balancing is ${balance} out of 99. Higher values move important items earlier.`
    : "Progression balancing is off. Important items stay where they were placed.");
  if (s.accessibility === "minimal") placement.push("Only reaching the goal is guaranteed. Some checks may be out of reach.");
  if (placement.length) rows.push({ label: "Placement", icon: "weapons/Dice", target: "archipelago-settings-placement", text: placement.join(" ") });
  return rows;
}
