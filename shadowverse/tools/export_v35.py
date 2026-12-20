"""Offline export of the RunePolicy v35 actor and its public lookup tables."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import struct
import sys

import numpy as np
import torch

HERE = Path(__file__).resolve().parents[1]
VOCAB_HASH = "0435a74e768fed7bb7f426f4a841decad22ac800daf2d89846ed496b6c36bfc7"
STRATEGY = "ba66a9beb38f4aa3867588ec6bca6bdeae9429658585bf36052738354d9c45b1"
CATALOG = "f80d858d5686064079a3352117275727cee07cb1f2da2c7440eaad7762c48d0d"
COLUMNS = [6,7,8,9,10,11,12,13,18,19,20,23,24,25,26,27,28,29,30,31,32,33]


def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def write_file(path, metadata, tensors):
    header, body = {"__metadata__": metadata}, bytearray()
    for name, data in sorted(tensors.items()):
        arr = np.ascontiguousarray(data, dtype="<f4")
        if not np.isfinite(arr).all() or not arr.size:
            raise ValueError(name)
        offset = len(body)
        body.extend(arr.tobytes())
        header[name] = dict(dtype="F32", shape=list(arr.shape), data_offsets=[offset,len(body)])
    buf = json.dumps(header, separators=(",", ":")).encode()
    buf += b" " * (-len(buf) % 8)
    path.parent.mkdir(exist_ok=True, parents=True)
    tmp = path.with_suffix(".tmp")
    tmp.write_bytes(struct.pack("<Q", len(buf)) + buf + body)
    tmp.replace(path)
    print(f"{path}  {len(tensors)} tensors  {path.stat().st_size} bytes  {digest(path)}")


@torch.inference_mode()
def export(root, checkpoint, output):
    sys.path.insert(0, str(root / "runecraft"))
    from runtime import VOCAB, CHARACTER
    from policy import RunePolicy
    import effect_book
    import strategy
    torch.set_num_threads(1)
    chk = torch.load(checkpoint, map_location="cpu", weights_only=True)
    config = chk["extra"]["identity"]
    version = int(chk["counters"]["version"])
    if not (config["architecture"] == "rune-v35" and config["wire"] == 30 and version > 0
            and config["character_settings"]["character"] == CHARACTER
            and digest(VOCAB) == config["vocab"] == VOCAB_HASH
            and config["strategy"] == STRATEGY and effect_book.signature() == CATALOG):
        raise ValueError("Unexpected v35 host, vocabulary, effect book or strategy")
    words = VOCAB.read_text(encoding="utf-8").splitlines()
    model = RunePolicy(len(words), profile="v35")
    model.load_state_dict(chk["model"], strict=True)
    model.eval()
    if model.public_columns.tolist() != COLUMNS or len(effect_book.COL) != 189 or effect_book.WIDTH != 192:
        raise ValueError("Changed public observation schema")
    # The displayed action ranking consumes no training-only critic or auxiliary predictions.
    data = {name: t.numpy() for name, t in model.named_parameters()
            if not name.startswith(("value_head.", "aux_head.")) and ".summary." not in name}
    data["descriptors"] = strategy.descriptors()
    data["traits"] = model.card_features.numpy()
    data["families"] = model.panel.lookup.numpy()
    # Omit empty/duplicate printed rules. Index 0 always denotes the empty row.
    book = model.effects.book.numpy()
    idx = np.full(len(book), 0, dtype=np.int32)
    unique = [book[0]]
    offsets = {book[0].tobytes():0}
    for i, row in enumerate(book):
        k = offsets.setdefault(row.tobytes(), len(unique))
        if k == len(unique):
            unique.append(row)
        idx[i] = k
    data.update(book=np.stack(unique), book_index=idx, active=model.effects.active.numpy())
    print("rows", len(unique), "super", words.index("CARDMOD:SUPER_EVOLVED"))
    metadata = dict(schema="runecraft-spirenet-v35-v1", character=CHARACTER, obs_format="30",
                    mode="run", weights="model", game="v0.114.0", version=str(version),
                    strategy=STRATEGY, catalog_sha256=CATALOG, vocab_sha256=VOCAB_HASH,
                    checkpoint_sha256=digest(checkpoint))
    write_file(output, metadata, data)


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("checkpoint", type=Path)
    p.add_argument("--root", required=True, type=Path, help="spire-runecuraft checkout with host/out/rune-current")
    p.add_argument("--output", type=Path, default=HERE.parent/"models"/"runecraft-v35.safetensors")
    args = p.parse_args()
    export(args.root.resolve(), args.checkpoint, args.output)
