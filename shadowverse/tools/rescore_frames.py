"""Re-evaluate a saved format-30 trajectory on a newer compatible Forestcraft policy."""
import argparse
from pathlib import Path
import struct

import numpy as np
import torch

from export_r3 import reference


@torch.no_grad()
def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("checkpoint", type=Path)
    parser.add_argument("fixture", type=Path, help="R3P1 input with the same token IDs and observation layout")
    parser.add_argument("--r3-root", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--fp64", action="store_true", help="Diagnose FP32 rounding on the same observations")
    args = parser.parse_args()
    if args.output.resolve() in (args.fixture.resolve(), args.checkpoint.resolve()):
        parser.error("Use a separate output file")
    torch.set_num_threads(1)
    net, version = reference(args.r3_root, args.checkpoint)
    if args.fp64:
        net.double()
        torch.backends.mha.set_fastpath_enabled(False)
    from sts2env.protocol import Obs
    from sts2rl.features import Ragged, collate_ragged
    from sts2rl.greedy import equivalence_classes, merged_argmax

    args.output.parent.mkdir(parents=True, exist_ok=True)
    count = 0
    with args.fixture.open("rb") as src, args.output.open("wb") as out:
        if src.read(4) != b"R3P1" or len(src.read(4)) != 4:
            raise ValueError("Invalid trajectory")
        out.write(struct.pack("<4si", b"R3P1", version))
        while header := src.read(136):
            h = np.frombuffer(header, "<i4").copy()
            if len(h) != 34 or h[0] != 30 or not 0 < h[2] <= 16384 or not 0 < h[3] <= 4096:
                raise ValueError(f"Invalid decision {count}")
            t, m = int(h[2]), int(h[3])

            def read(n, width, dtype):
                return np.frombuffer(src.read(n * width * 4), dtype=dtype).reshape(n, width).copy()

            obs = Obs(h, read(t, 5, "<i4"), read(t, 30, "<f4"), np.zeros((t, 2), np.float32),
                      read(m, 5, "<i4"), read(m, 20, "<f4"))
            old = src.read(m * 12 + 4)
            classes = np.array(equivalence_classes(obs), dtype="<i4")
            if len(old) != m * 12 + 4 or old[m * 8:-4] != classes.tobytes():
                raise ValueError(f"Truncated or incompatible decision {count}")
            batch = collate_ragged(Ragged.from_obs([obs], np.array([1]))).to("cpu")
            if args.fp64:
                for key, value in batch.items():
                    if isinstance(value, torch.Tensor) and value.is_floating_point():
                        batch[key] = value.double()
            raw = net.policy_logits(batch)[0]
            probs = raw.softmax(-1).float().numpy()
            chosen = merged_argmax(obs, probs)
            for array in (h, obs.tok_ints, obs.tok_feats, obs.cand_ints, obs.cand_feats,
                          raw.float().numpy(), probs, classes):
                out.write(array.tobytes())
            out.write(struct.pack("<i", chosen))
            count += 1
    print(version, count, "frames", "FP64" if args.fp64 else "FP32")


if __name__ == "__main__":
    main()
