from Fill import distribute_items_restrictive, balance_multiworld_progression
from test.general import setup_multiworld
from worlds.AutoWorld import call_all, AutoWorldRegister
from worlds.generic.Rules import locality_rules
from .. import MegabonkWorld
from ..catalog.quests import normalizeQuests
from ..placement.simulation import simulate, validateWorld


def profile(index):
    quests = normalizeQuests([
        dict(scope='character', kind='kill', enemy='Skeleton', count=1),
        *[dict(scope='character',kind='kill',enemy=enemy,count=1) for enemy in ('Goblin','Ghoul','Slime','Bee','Bush','ArmoredSkeleton','Golem')],
        dict(scope='character', kind='open_chest', count=1),
        dict(scope='character', kind='break_pot', count=1),
        dict(scope='character', kind='charge_shrine', count=1),
        dict(scope='character', kind='run_level', level=10),
        dict(scope='character', kind='character_level', level=2),
        dict(scope='character', kind='complete_tier', tiers=['Forest 1']),
    ])
    result = dict(quests=quests,randomize_character_weapons=('off','vanilla','all_weapons')[(index//3)%3],
                  chest_locations=(1,12,24,100)[index%4],
                  shop_locations=(0,6,12)[index%3],map_gate=('items','characters','progress','items_progress')[index%4])
    if index%5 == 0:
        result.update(starting_weapon_slots=1,max_weapon_slots=1,starting_tome_slots=1,max_tome_slots=1)
    elif index%5 == 1:
        result.update(starting_weapon_slots=1,max_weapon_slots=4,starting_tome_slots=1,max_tome_slots=4)
    if index%7 == 0:
        result.update(starting_character_count=21)
    if index%8 == 1:
        result.update(archipelago_chests=0,chest_upgrade_steps=1)
    if index%8 == 2:
        result.update(goal_characters='off',goal_track='separate',goal_checks=50,goal_items=50)
    if index%8 == 3:
        result.update(goal_characters='off',goal_stage_mode='per_tier',goal_graveyard_wins=2)
    if index%8 == 4:
        result.update(goal_characters='specific',goal_character_list=['Ninja'],goal_level_mode='per_character',goal_levels={'Ninja':5})
    if index%8 == 5:
        result.update(goal_characters='off',goal_track='progress',goal_progress=75)
    if index%8 == 6:
        result.update(goal_characters='off',goal_win_mode='per_character',goal_wins={'Fox':2})
    if index%8 == 7:
        result.update(quests=normalizeQuests([dict(q,progression='exclude') for q in quests]),accessibility='minimal')
    if index%11 == 0 and index%8 != 7:
        result["chest_locations"] = 0
    return result


def generate_case(index, scenario='solo', overrides=None):
    options = profile(index)
    if overrides:
        options.update(overrides)
    seed = 10000 + index
    worlds = [MegabonkWorld]
    settings = [options]
    if scenario == 'megabonk':
        worlds.append(MegabonkWorld)
        settings.append(profile(index+1))
    elif scenario == 'celeste':
        # A missing companion is a failed release prerequisite, never a silent fallback.
        worlds.append(AutoWorldRegister.world_types['Celeste (Open World)'])
        settings.append({})
    if len(worlds)>1 and index%4 == 1:
        settings[0] = settings[0] | dict(local_items=['Starting Slot - Weapon'], non_local_items=['Character - Ninja'])
    mw = setup_multiworld(worlds, seed=seed, options=settings)
    if len(worlds)>1:
        locality_rules(mw)
    distribute_items_restrictive(mw)
    call_all(mw,'post_fill')
    if len(worlds)>1:
        balance_multiworld_progression(mw)
    call_all(mw,'finalize_multiworld')
    result = simulate(mw)
    identities = [id(loc.item) for loc in mw.get_filled_locations()]
    if len(identities) != len(set(identities)): raise AssertionError('Duplicate item object placement')
    for w in mw.worlds.values():
        if isinstance(w,MegabonkWorld): validateWorld(w,result)
    if mw.get_unfilled_locations(): raise AssertionError('Unfilled locations')
    for loc in mw.get_filled_locations():
        if loc.item.location is not loc: raise AssertionError('Invalid item back-reference')
    return mw