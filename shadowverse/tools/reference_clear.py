"""Reference R59 public clear probability on existing C40 decision fixtures."""
import argparse
from pathlib import Path
import struct

import numpy as np
import torch
from export_r3 import clear_reference


@torch.no_grad()
def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("checkpoint", type=Path)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("--r3-root", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    torch.set_num_threads(1)
    net, head, version = clear_reference(args.r3_root, args.checkpoint)
    from sts2env.protocol import Obs
    from sts2rl.features import Ragged, collate_ragged

    results = []
    with args.fixture.open("rb") as stream:
        if stream.read(4) != b"R3P1":
            raise ValueError("Invalid trajectory")
        policy_version, = struct.unpack("<i", stream.read(4))
        while header := stream.read(4 * 34):
            h = np.frombuffer(header, dtype="<i4").copy()
            t, a = int(h[2]), int(h[3])

            def read(n, width, dtype):
                return np.frombuffer(stream.read(n * width * 4), dtype=dtype).reshape(n, width).copy()

            obs = Obs(h, read(t, 5, "<i4"), read(t, 30, "<f4"), np.zeros((t, 2), np.float32),
                      read(a, 5, "<i4"), read(a, 20, "<f4"))
            if len(stream.read(a * 12 + 4)) != a * 12 + 4:
                raise ValueError("Truncated fixture")
            if not obs.in_combat and 2 <= int(obs.decision) <= 11 and a > 1:
                batch = collate_ragged(Ragged.from_obs([obs], np.array([1]))).to("cpu")
                g = net.forward_all(batch)[3]["g"].float()
                p = head(torch.nn.functional.layer_norm(g, (256,))).sigmoid().item()
                results.append(p)
            else:
                results.append(-1.)  # no combat or forced-action labels in R59
    with args.output.open("wb") as f:
        f.write(struct.pack("<4siii", b"CLR1", version, policy_version, len(results)))
        f.write(np.array(results, dtype="<f4").tobytes())
    valid = [p for p in results if p >= 0]
    print(version, len(valid), "of", len(results), "range", min(valid), max(valid))


if __name__ == "__main__":
    main()
