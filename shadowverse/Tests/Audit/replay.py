"""Replay the Python golden frames in a disposable copy of Sts2Headless, testing the live adapter.

Requires the matching R3 sources, a prepared offline headless game folder (with res/),
.NET 9 and numpy. Never run by the game mod.
"""
import argparse
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET


HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1]


def instrument(engine, dest, game, refs):
    source = engine / "Sts2Headless"
    shutil.copytree(source, dest, ignore=shutil.ignore_patterns("bin", "obj"))
    shutil.copyfile(engine / "Directory.Build.props", dest.parent / "Directory.Build.props")
    (dest.parent / "game_version.txt").write_text("v0.115.0\n")
    proj = dest / "Sts2Headless.csproj"
    tree = ET.parse(proj)
    root = tree.getroot()
    root.find("./ItemGroup/Reference[@Include='sts2']/HintPath").text = str(refs / "sts2.publicized.dll")
    props = ET.SubElement(root, "PropertyGroup")
    ET.SubElement(props, "DefineConstants").text = "$(DefineConstants);FORESTCRAFT"
    refs_group = ET.SubElement(root, "ItemGroup")
    mod = ET.parse(PROJECT / "SpireAdvisorForestcraft.csproj")
    for element in mod.findall("./ItemGroup/*"):
        if element.tag not in ("Compile", "EmbeddedResource"):
            continue
        attrs = dict(element.attrib)
        attrs["Include"] = ";".join(str(PROJECT / p) for p in attrs["Include"].split(";"))
        ET.SubElement(refs_group, element.tag, attrs)
    ET.SubElement(refs_group, "Compile", Include=str(HERE / "OverlayProbe.cs"))
    tree.write(proj, encoding="utf-8")

    def insert(file, needle, replacement):
        path = dest / file
        text = path.read_text(encoding="utf-8-sig")
        if text.count(needle) != 1:
            raise ValueError(f"Unexpected R3 source in {file}")
        path.write_text(text.replace(needle, replacement), encoding="utf-8")

    # RitsuLib 0.6.23 also references generated Godot native dispatch methods.
    # Harmony cannot rewrite their native argument signatures on Windows. There
    # are no Godot native callbacks in this headless host. Only change the copy.
    stubber = dest / "UiCallStubber.cs"
    if os.name == "nt" and "InvokeGodotClassMethod" not in stubber.read_text(encoding="utf-8-sig"):
        marker = "            if (Exclude.Contains(m)"
        insert("UiCallStubber.cs", marker,
               '            if (m.Name is "InvokeGodotClassMethod" or "GetGodotClassPropertyValue" or '
               '"SetGodotClassPropertyValue" or "HasGodotClassMethod" or "HasGodotClassSignal") continue;\n'
               + marker)

    # Both profiles start with the Beelzebub quest. Only Forestcraft's
    # evaluation requires a three-act route. In a Rune run v36 can choose
    # ENTER_SANDBOX, which replaces that route. Each reset sets this flag anew.
    opening = "KingRoute.CheckOpening(state);"
    insert("HeadlessRun.cs", opening, opening +
           "\n        if (player.Character is shadowversebydmod.Scripts.Characters.RunecraftCharacterBase)" +
           "\n            RunSession.RequireDownfallRoute = false;")

    original = "var obs = Observation.Build(run, decision, labels, frameBuffers);"
    insert("Server.cs", original, original + "\n                    OverlayProbe.Verify(run, decision, obs);")
    insert("Bootstrap.cs", "ModShim.InstallAfterMods();", "ModShim.InstallAfterMods();\n        OverlayProbe.Install();")
    insert("Engine/RunSession.cs", "var t = Pump.Instance.Start(d.Choices[index].Run);",
           "var t = Pump.Instance.Start(OverlayProbe.Action(this,d,index));")
    subprocess.run(["dotnet", "build", str(proj), "-c", "Release", f"-p:Sts2GameDir={game}", "-v:q"], check=True)
    return dest / "bin/Release/net9.0/Sts2Headless.dll"


def compare(fixture, games, seed, log):
    from sts2env.env import Sts2Env
    from sts2rl.downfall import whole_run_request
    from sts2rl.rotation import COMBINATIONS

    frames = 0
    with fixture.open("rb") as f:
        if f.read(4) != b"R3P1":
            raise ValueError("Bad parity fixture")
        print("Policy version", struct.unpack("<i", f.read(4))[0])
        env = Sts2Env(labels=True, log=log)
        try:
            for game in range(games):
                req = dict(whole_run_request(f"{seed}{game}"), archetypes=list(COMBINATIONS[(game * 103) % len(COMBINATIONS)]))
                req.pop("mode")
                obs = env.reset_run(**req, obs_format=30, route_summary=True, loop_cut=True, stall_turns=25)
                while not obs.done and not obs.stuck:
                    for key in ("header", "tok_ints", "tok_feats", "cand_ints", "cand_feats"):
                        array = getattr(obs, key)
                        if array.tobytes() != f.read(array.nbytes):
                            raise AssertionError(f"Game history diverged at frame {frames + 1}, {key}")
                    f.seek(obs.num_actions * 12, 1)
                    best, = struct.unpack("<i", f.read(4))
                    obs = env.step(best)
                    frames += 1
                if not obs.done or obs.stuck:
                    raise AssertionError(f"Replay stuck in game {game}")
                print(f"game {game}, {frames} frames, floor {obs.floor}, victory {obs.victory}", flush=True)
        finally:
            env.close()
    return frames


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("fixture", type=Path)
    p.add_argument("--r3-root", required=True, type=Path)
    p.add_argument("--engine-dir", type=Path, help="override the engine/ directory below the R3 checkout")
    p.add_argument("--game-dir", required=True, type=Path)
    p.add_argument("--refs", type=Path, default=PROJECT / "obj/game-refs")
    p.add_argument("--games", type=int, default=3)
    p.add_argument("--seed", default="R3ADVISOR")
    p.add_argument("--no-dispatch", action="store_true")
    args = p.parse_args()
    os.environ["FORESTCRAFT_POOL_MODE"] = "native-80"
    game = args.game_dir.resolve()
    engine = (args.engine_dir or args.r3_root / "engine").resolve()
    if not (game / "res").is_dir() or not (game / "sts2.dll").is_file():
        p.error("--game-dir must point to a prepared headless game folder")
    sys.path.insert(0, str(args.r3_root.resolve() / "python"))
    work = HERE / "obj"
    work.mkdir(exist_ok=True)
    logfile = work / "replay.log"
    with tempfile.TemporaryDirectory(dir=work) as tmp:
        scratch = Path(tmp).resolve()
        dll = instrument(engine, scratch / "Sts2Headless", game, args.refs.resolve())
        os.environ.update(STS2_DLL=str(dll), STS2_GAME_DIR=str(game), STS2_USER_DIR=str(scratch / "profile"),
                          STS2_VOCAB=str(engine / "catalog/vocab.txt"),
                          STS2_NO_DOWNSIDE_RELICS=str(engine / "catalog/no_downside_relics.txt"),
                          STS2_ENGINE="csharp", R3_VALIDATE_DISPATCH=str(int(not args.no_dispatch)))
        with logfile.open("wb") as log:
            frames = compare(args.fixture, args.games, args.seed, log)
        lines = [s for s in logfile.read_text(encoding="utf-8", errors="replace").splitlines()
                 if s.startswith("[adapter] total ")]
        if not lines or not frames:
            raise AssertionError(f"No adapter results. See {logfile}")
        print(lines[-1])
        match = re.search(r"frames=(\d+) bad=(\d+) live=(\d+) different=(\d+)", lines[-1])
        if match is None or tuple(map(int, match.groups())) != (frames, 0, frames, 0):
            raise AssertionError(f"Adapter mismatch. See {logfile}")


if __name__ == "__main__":
    main()
