"""Offline conversion of a Forestcraft whole-run C40 checkpoint to data-only FP32 safetensors."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import sys
import tempfile

import torch

CHARACTER = "SHADOWVERSEBYDMOD_CHARACTER_FORESTCRAFT_CHARACTER"
VOCAB_SHA = "3a7c9d5c3d464014fe0e5ab2971f07988b02598d3a817765b3fe70dc0db46850"
SCHEMA = "forestcraft-c40-policy-v1"
REVISION = "a6c03f04af8ed84218730258c0f10d844c9b0e069175975b31f467773a7fbae1"
READER_SHA = "2af8a7d10aad31f364b2ff48d84b019a1aaf5d5748d5475cc70d7620c157a488"
CONFIG_SHA = "bcf95a8e2c7ccd89a45770ec4fb80fb7d153a1a16b9d222c6486d714eed2bd9a"
ENCOUNTER_TABLES = ("boss_emb", "boss2_emb", "hist_n_emb", "hist_e_emb", "enc_next", "enc_bag", "enc_seen")


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def architecture(root):
    sys.path.insert(0, str(root.resolve() / "python"))
    from sts2rl.model import ModelConfig, PolicyValueNet
    from sts2rl.catalog import Catalog

    if sha(root / "engine/catalog/vocab.txt") != VOCAB_SHA or Catalog().vocab_size != 7519:
        raise ValueError("Need the original v0.115.0 R3 catalog and vocab.txt")
    # Frozen candidates contain a bare, already averaged state_dict. Version and
    # source provenance live in the evaluation metadata alongside it.
    if sha(root / "python/sts2rl/model.py") != READER_SHA:
        raise ValueError("Expected the C40 evaluation model.py")
    if (sha(root / "python/sts2rl/content.py") != "e21d7830e163fe561e677570bd88f7d066a4d3bc6ed704dd6c20f90ca1608f26"
            or sha(root / "python/sts2rl/enchant_effects.json") != "5613e0ed3ad8c3ff4d961f4f447c7d286610ca2057cdc0d4d13c549f968a6b95"):
        raise ValueError("Expected C40 content.py and enchant_effects.json")
    config_path = root / "forestcraft_downfall_config.json"
    if sha(root / "engine/catalog/v0.115.0/catalog.json") != "b1e0328c04065f8e2b61d2d90296c99e8891a00b923e8b5bae21e925572cec14":
        raise ValueError("Expected the C40 entity catalog")
    if sha(config_path) != CONFIG_SHA:
        raise ValueError("Expected the v0.115.0 Forestcraft evaluation config")
    config = json.loads(config_path.read_bytes())
    cfg = ModelConfig(**config["model"])
    if ((cfg.d, cfg.heads, cfg.layers, cfg.ff_mult, cfg.vocab_size, cfg.n_kinds, cfg.n_zones,
         cfg.n_actions, cfg.n_modes, cfg.n_decisions) != (256, 8, 4, 2, 8192, 16, 19, 32, 4, 16)
            or cfg.recycle or cfg.future_head or cfg.macro_attend
            or not all((cfg.obs_v16, cfg.obs_v17, cfg.obs_v18, cfg.obs_v19, cfg.obs_v26, cfg.obs_v27,
                        cfg.obs_v29, cfg.content_enchant, cfg.content_upgrade))):
        raise ValueError("Architecture differs from the managed R3 implementation")
    return PolicyValueNet(cfg).eval()


def reference(root, checkpoint):
    """Match evaluate_forestcraft.py:model_from for the C40 frozen EMA."""
    net = architecture(root)
    manifest = json.loads(checkpoint.with_name("freeze.json").read_bytes())
    version = int(manifest["version"])
    if (manifest.get("sha256") != sha(checkpoint) or manifest.get("kind") != "ema"
            or manifest.get("pull") != 0 or version != manifest["anchor"] + manifest["request"]["updates"]
            or manifest["request"]["updates"] < 63750
            or manifest["request"]["rule"] != "forestcraft-rotation-tiers-v1"):
        raise ValueError("Expected the matching C40 EMA freeze.json and frozen.pt")
    state = torch.load(checkpoint, map_location="cpu", mmap=True, weights_only=True)
    if len(state) != manifest["counts"]["state"] or not all(isinstance(t, torch.Tensor) for t in state.values()):
        raise ValueError("Expected a frozen evaluation state_dict")
    net.load_state_dict(state, strict=True)
    if not all(torch.isfinite(p).all() for p in net.parameters()):
        raise ValueError("Nonfinite policy")
    return net, version


def clear_reference(root, checkpoint):
    """Use the learner's own public encoder and run_auxiliary.clear together."""
    net = architecture(root)
    ck = torch.load(checkpoint, map_location="cpu", mmap=True, weights_only=True)
    aux = ck["run_auxiliary"]
    settings = aux["settings"]
    if (ck["config"]["character"] != CHARACTER or ck["catalog_version"] != "v0.115.0"
            or ck["obs_format"] != 30 or ck["vocab_n"] != 7519
            or ck["boss_stage"]["kind"] != "downfall_run" or tuple(ck["content_names"]) != net.content_names
            or not ck["config"]["rotation_native80"] or not ck["config"]["route_summary"]
            or ck["version"] < 261185 or ck["version"] != aux["version"] or ck["rotation_effective"] != aux["effective"]
            or aux["clear"]["steps"] <= 0 or aux["counts"]["clear_groups"] != aux["clear"]["steps"]
            or settings["schema"] != "native80-public-clear-next-hand-2"
            or settings["dim"] != 256 or settings["vocab"] != VOCAB_SHA or settings["clear"][1:3] != (64, 1)):
        raise ValueError("Incompatible R59 learner or missing trained clear head")
    net.load_state_dict(ck["state"], strict=True)
    head = torch.nn.Sequential(torch.nn.Linear(256, 64), torch.nn.GELU(), torch.nn.Linear(64, 1)).eval()
    head.load_state_dict(aux["clear"]["weights"], strict=True)
    return net, head, int(ck["version"])


@torch.no_grad()
def export(root, checkpoint, output, *, clear=False):
    if clear:
        net, head, version = clear_reference(root, checkpoint)
    else:
        net, version = reference(root, checkpoint)
    # Static content projection is independent of the game. No optimizer or privileged heads.
    omit = ("priv_", "value_", "phi_", "fut_", "orc_", "content_proj.", "hl_beta")
    if clear:
        omit += ("act_emb.", "cand_", "none_ref")
    arrays = {k: v for k, v in net.state_dict().items() if not k.startswith(omit)}
    arrays["content"] = net._content()
    if not clear:
        # _selection35 shares the final content columns with the static projection.
        arrays["selection35.weight"] = net.content_proj.weight[:, -18:].contiguous()
    # Four upgrade/super-evolution combinations per card, including the
    # marker shared by cards without special rules. Store each row once.
    rules, lookup = torch.unique(net.rule_table31, dim=0, return_inverse=True)
    arrays["rule_facts"] = rules
    arrays["rule_indices"] = lookup.reshape(net.cfg.vocab_size, 4).float()
    # Seven almost empty encounter tables share a set of row IDs. Retain all nonzero rows
    # and a dedicated zero fallback. No quantization, no dependence on card names.
    tables = [arrays.pop(k + ".weight") for k in ENCOUNTER_TABLES]
    ids = torch.stack([t.any(dim=1) for t in tables]).any(dim=0).nonzero().flatten()
    idx = torch.cat((torch.zeros(1, dtype=torch.long), ids))
    if idx.unique().numel() != idx.numel():
        raise ValueError("Expected zero encounter padding")
    arrays["encounters"] = torch.stack([t.index_select(0, idx) for t in tables])
    metadata = dict(schema=SCHEMA, observation_revision=REVISION, rule_rows=str(len(rules)), version=str(version), obs_format="30", mode="run",
                    character=CHARACTER, game="v0.115.0", weights="ema", vocab_sha256=VOCAB_SHA,
                    checkpoint_sha256=sha(checkpoint), encounter_ids=json.dumps(ids.tolist()))
    if clear:
        metadata.update(schema="forestcraft-c40-clear-v1", weights="learner", target="run_clear_macro_multi")
        arrays.update({"clear." + k: v for k, v in head.state_dict().items()})
    header = {"__metadata__": metadata}
    offset = 0
    for name, t in sorted(arrays.items()):
        if t.dtype != torch.float32 or not torch.isfinite(t).all():
            raise ValueError(f"Invalid FP32 tensor {name}")
        end = offset + t.numel() * 4
        header[name] = dict(dtype="F32", shape=list(t.shape), data_offsets=[offset, end])
        offset = end
    data = json.dumps(header, separators=(",", ":")).encode()
    data += b" " * (-len(data) % 8)
    output.parent.mkdir(exist_ok=True, parents=True)
    with tempfile.NamedTemporaryFile(dir=output.parent, delete=False) as f:
        f.write(struct.pack("<Q", len(data)))
        f.write(data)
        for name in sorted(arrays):
            f.write(arrays[name].contiguous().numpy().astype("<f4", copy=False).tobytes())
    Path(f.name).replace(output)
    print(f"v{version} {metadata['weights']}, {len(arrays)} tensors, {output.stat().st_size:,} bytes")
    print(f"checkpoint {metadata['checkpoint_sha256']}\noutput     {sha(output)}")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("checkpoint", type=Path, help="frozen.pt with freeze.json, or learner latest.pt with --clear")
    p.add_argument("--r3-root", type=Path, required=True, help="C40 eval root with forestcraft_downfall_config.json")
    p.add_argument("--output", type=Path)
    p.add_argument("--clear", action="store_true", help="Export only the public encoder and run-clear branch")
    a = p.parse_args()
    torch.set_num_threads(2)
    filename = "forestcraft-clear.safetensors" if a.clear else "forestcraft-r3.safetensors"
    output = a.output or Path(__file__).resolve().parents[2] / "models" / filename
    export(a.r3_root, a.checkpoint, output, clear=a.clear)


if __name__ == "__main__":
    main()
