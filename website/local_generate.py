import os
import sys
import zipfile

archipelago = os.environ["ARCHIPELAGO_ROOT"]
support = os.environ["ARCHIPELAGO_SUPPORT"]
players = sys.argv[1]
output = sys.argv[2]
extra = sys.argv[3:]

sys.path.insert(0, archipelago)
os.chdir(archipelago)

stale = os.path.join(archipelago, "worlds", "megabonk")
hidden = os.path.join(archipelago, "worlds", ".megabonk-source-hidden")
moved = False
if os.path.isdir(stale):
    os.rename(stale, hidden)
    moved = True

try:
    import Utils

    Utils.user_path.cached_path = support
    from Generate import main, mystery_argparse
    from Main import main as er_main

    namespace = mystery_argparse(
        ["--player_files_path", players, "--outputpath", output, *extra]
    )
    erargs, seed = main(namespace)
    multiworld = er_main(erargs, seed)
    print(f"SEED {seed}")
    if "--spoiler" in extra and namespace.spoiler:
        name = f"AP_{multiworld.seed_name}_Spoiler.txt"
        spoiler_path = os.path.join(output, name)
        with zipfile.ZipFile(os.path.join(output, f"AP_{multiworld.seed_name}.zip")) as archive:
            with archive.open(name) as src, open(spoiler_path, "wb") as dst:
                dst.write(src.read())
        print(f"SPOILER {spoiler_path}")
finally:
    if moved and os.path.isdir(hidden) and not os.path.isdir(stale):
        os.rename(hidden, stale)