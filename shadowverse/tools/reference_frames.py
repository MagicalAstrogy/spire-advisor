"""Run deterministic whole games in the reference engine. Development only."""
import argparse
import os
from collections import Counter
from pathlib import Path
import struct
import sys

import numpy as np
import torch

from export_r3 import reference


@torch.no_grad()
def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("checkpoint", type=Path, help="frozen.pt")
    p.add_argument("--r3-root", required=True, type=Path)
    p.add_argument("--output", required=True, type=Path)
    p.add_argument("--games", default=3, type=int)
    p.add_argument("--seed", default="R3ADVISOR")
    args = p.parse_args()
    os.environ["FORESTCRAFT_POOL_MODE"] = "native-80"
    torch.set_num_threads(1)
    net, version = reference(args.r3_root, args.checkpoint)
    from sts2env.env import Sts2Env
    from sts2rl.downfall import whole_run_request
    from sts2rl.features import Ragged, collate_ragged
    from sts2rl.greedy import merged_argmax, equivalence_classes
    from sts2rl.rotation import COMBINATIONS

    counts, verbs = Counter(), Counter()
    total = merged = 0
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("wb") as f:
        f.write(b"R3P1" + struct.pack("<i", version))
        env = Sts2Env(labels=True, log=sys.stderr)
        try:
            for game in range(args.games):
                group = COMBINATIONS[(game * 103) % len(COMBINATIONS)]
                request = dict(whole_run_request(f"{args.seed}{game}"), archetypes=list(group))
                request.pop("mode")
                obs = env.reset_run(**request, obs_format=30, route_summary=True, loop_cut=True, stall_turns=25)
                while not obs.done and not obs.stuck and obs.steps < 5000:
                    if obs.header[0] != 30 or obs.tok_priv.any() or obs.num_actions < 1:
                        raise ValueError("Expected a public format-30 decision")
                    b = collate_ragged(Ragged.from_obs([obs], np.array([1]))).to("cpu")
                    logits = net.policy_logits(b)[0].float()
                    probs = logits.softmax(-1).numpy()
                    chosen = merged_argmax(obs, probs)
                    classes = np.array(equivalence_classes(obs), dtype="<i4")
                    for a in (obs.header, obs.tok_ints, obs.tok_feats, obs.cand_ints, obs.cand_feats,
                              logits.numpy(), probs, classes):
                        f.write(a.tobytes())
                    f.write(struct.pack("<i", chosen))
                    counts[obs.decision.name] += 1
                    verbs.update(map(int, obs.cand_ints[:, 0]))
                    total += 1
                    merged += int(len(set(classes)) < obs.num_actions)
                    obs = env.step(chosen)
                print(game, group, "floor", obs.floor, "steps", obs.steps, "victory", obs.victory,
                      "stuck", obs.stuck, flush=True)
                if not obs.done or obs.stuck:
                    raise RuntimeError("Incomplete reference game")
        finally:
            env.close()
    print("frames", total, "with duplicates", merged, "kinds", counts, "verbs", verbs)


if __name__ == "__main__":
    main()
