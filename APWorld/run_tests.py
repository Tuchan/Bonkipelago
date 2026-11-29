"""Run the checkout's world tests without changing the installed world or player YAML."""
import argparse
import importlib.util
from pathlib import Path
import sys
import tempfile
import unittest

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("archipelago_root", type=Path)
parser.add_argument("--tests", nargs="+", help="Test module names, for targeted checks")
parser.add_argument("--extended", action="store_true", help="Run 300 additional solo/Megabonk/Celeste seeds")
parser.add_argument("--logic-report-dir", type=Path, help="Explicitly export spoiler-bearing JSON reports")
args = parser.parse_args()
sys.path.insert(0, str(args.archipelago_root.resolve()))
import Utils

with tempfile.TemporaryDirectory(prefix="megabonk-tests-") as support:
    Utils.user_path.cached_path = support
    import worlds
    from worlds.AutoWorld import AutoWorldRegister

    AutoWorldRegister.world_types.pop("Megabonk", None)
    for name in list(sys.modules):
        if name == "worlds.megabonk" or name.startswith("worlds.megabonk."):
            del sys.modules[name]
    source = Path(__file__).resolve().parent / "megabonk"
    spec = importlib.util.spec_from_file_location(
        "worlds.megabonk", source / "__init__.py", submodule_search_locations=[str(source)])
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    worlds.megabonk = module
    names = args.tests or [path.stem for path in sorted((source / "test").glob("test_*.py"))]
    suite = unittest.defaultTestLoader.loadTestsFromNames([f"worlds.megabonk.test.{name}" for name in names])
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    if not result.wasSuccessful():
        sys.exit(1)
    if args.extended:
        from worlds.megabonk.test.generation_cases import generate_case
        from worlds.megabonk.diagnostics import build_report
        import json
        output = args.logic_report_dir
        if output:
            output.mkdir(parents=True, exist_ok=True)
        for scenario in ("solo", "megabonk", "celeste"):
            for index in range(100):
                multiworld = generate_case(index, scenario)
                if output:
                    for player, world in multiworld.worlds.items():
                        if isinstance(world, module.MegabonkWorld):
                            (output / f"{scenario}-{index}-{player}.json").write_text(json.dumps(build_report(world), indent=2))
                if index % 10 == 9:
                    print(f"Extended {scenario}: {index + 1}/100 passed", flush=True)
        print("Extended generation: 300/300 passed", flush=True)
    sys.exit(0)