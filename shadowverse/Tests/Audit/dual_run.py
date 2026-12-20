"""Run three isolated solo games in one v0.115.0 test process with the actual packaged weights."""
import argparse
import os
from pathlib import Path
import sys
import tempfile

from replay import HERE, PROJECT, instrument


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--r3-root", type=Path, required=True)
    ap.add_argument("--game-dir", type=Path, required=True, help="Prepared isolated v0.115.0 engine files")
    ap.add_argument("--package", type=Path, default=PROJECT.parent/"dist/SpireAdvisorForestcraft")
    args = ap.parse_args()
    os.environ["FORESTCRAFT_POOL_MODE"] = "native-80"
    root, game = args.r3_root.resolve(), args.game_dir.resolve()
    if not (game/"res").is_dir() or not (args.package/"models.json").is_file():
        ap.error("A prepared test game and a dual-model build are required")
    sys.path.insert(0, str(root/"python"))
    work = HERE/"obj"
    work.mkdir(parents=True, exist_ok=True)
    log = work/"dual-run.log"
    with tempfile.TemporaryDirectory(dir=work) as tmp:
        sandbox = Path(tmp).resolve()
        engine = root/"engine"
        dll = instrument(engine, sandbox/"Sts2Headless", game, PROJECT/"obj/game-refs")
        answer = sandbox/"answer.txt"
        os.environ.update(STS2_DLL=str(dll), STS2_GAME_DIR=str(game), STS2_USER_DIR=str(sandbox/"profile"),
                          STS2_ENGINE="csharp", STS2_VOCAB=str(engine/"catalog/vocab.txt"),
                          STS2_NO_DOWNSIDE_RELICS=str(engine/"catalog/no_downside_relics.txt"),
                          R3_VALIDATE_DISPATCH="1", ADVISOR_TEST_PACKAGE=str(args.package.resolve()),
                          ADVISOR_TEST_ANSWER=str(answer))
        from sts2env.env import Sts2Env
        from sts2rl.downfall import whole_run_request
        serial = 0
        with log.open("wb") as stream, Sts2Env(labels=True, log=stream) as env:
            for j, key in enumerate(("spirenet-v36", "alphadefect-r3", "spirenet-v36")):
                request = whole_run_request(f"SHADOWADVISOR115{j}")
                request.pop("mode")
                if key == "spirenet-v36":
                    request.update(character="SHADOWVERSEBYDMOD_CHARACTER_RUNECRAFT_CHARACTER",
                                   archetypes=["spellboost", "condemned", "eld_crystal", "mysterian"],
                                   auto_relics=False, auto_gold=False)
                obs = env.reset_run(**request, obs_format=30, route_summary=True, loop_cut=True, stall_turns=25)
                while not obs.done and not obs.stuck and obs.steps < 5000:
                    serial += 1
                    frame, backend, pick = answer.read_text().split()
                    if int(frame) != serial or backend != key or not 0 <= int(pick) < obs.num_actions:
                        raise AssertionError(f"Stale answer {frame}, {backend}, {pick} at {serial}")
                    obs = env.step(int(pick))
                print(key, obs.steps, obs.floor, obs.done, obs.victory, flush=True)
                if not obs.done or obs.stuck:
                    raise AssertionError(f"Incomplete game. See {log}")
        print(f"{serial} decisions, Rune → Forest → Rune, log {log}")


if __name__ == "__main__":
    main()
