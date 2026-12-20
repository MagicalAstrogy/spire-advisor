"""Run upstream v36 outside the game. Output only public tensors and their expected scores."""
import argparse
import os,sys,hashlib,struct,subprocess,re,ctypes
from pathlib import Path
args = argparse.ArgumentParser(description=__doc__)
args.add_argument("--root", required=True, type=Path, help="spire-runecuraft checkout with its v36 host")
args.add_argument("--out", required=True, type=Path, help="isolated fixture folder")
args.add_argument("--checkpoint", required=True, type=Path)
args.add_argument("--games", type=int, default=5)
args.add_argument("--first", type=int, default=1)
opt = args.parse_args()
root = opt.root.resolve()
target = opt.out.resolve()
target.mkdir(parents=True, exist_ok=True)
sys.path.insert(0,str(root/'runecraft'))
import torch,numpy as np
from runtime import set_profile,load_env,VOCAB,reset_args,check_start
from policy import RuneBatch,RunePolicy
from profiles import rules
import native, effect_book
torch.set_num_threads(1)
set_profile('v36')
def compile_win(source,entry):
    cpp=native.code(source)
    names=native.vocabulary()
    header=f'constexpr int VOCAB_SIZE={len(names)};\n'+''.join(
        f'constexpr int {s}_{w}={names[native.PREFIXES[s]+w]};\n' for s,w in sorted(set(re.findall(
        r'\b([CPXMRBLFNEA])_([A-Z][A-Z0-9_]+)\b',cpp))))
    target=opt.out.resolve()/'prior'
    target.mkdir(exist_ok=True)
    key=hashlib.sha256((header+cpp).encode()).hexdigest()
    lib=target/(key+'.dll')
    (target/'cardmap.h').write_text(header,encoding='utf-8')
    if not lib.exists():
        subprocess.run(['g++','-std=c++17','-O3','-shared','-static','-I',str(target),str(source),'-o',str(lib)],check=True)
    fn=getattr(ctypes.CDLL(str(lib)),entry)
    fn.argtypes=[ctypes.c_int,ctypes.c_int]+[ctypes.c_void_p]*8
    fn.restype=ctypes.c_int
    return fn
if os.name=='nt':native.compile_pass=compile_win
envtype=load_env()
state=torch.load(opt.checkpoint,map_location='cpu',weights_only=True)
from export_v36 import STRATEGY, VOCAB_HASH, digest
identity = state["extra"]["identity"]
if (identity["architecture"] != "rune-v36" or identity["strategy"] != STRATEGY or
        identity["vocab"] != VOCAB_HASH or digest(VOCAB) != VOCAB_HASH):
    raise ValueError("Wrong checkpoint or vocabulary")
model=RunePolicy(len(VOCAB.read_text().splitlines()),profile='v36')
model.load_state_dict(state['model'])
model.eval()
batch=RuneBatch('v36')
print('effects',len(effect_book.COL),effect_book.WIDTH,effect_book.signature())
assert effect_book.signature()==rules('v36').effects.CATALOG_SIGNATURE
if os.name=='nt':rules('v36').kernel()
for idx in range(opt.first, opt.first+opt.games):
    seed=f'RUNE-EVAL-ADVISOR-{idx:09d}'
    with (target/f'host{idx}.log').open('wb') as log, envtype(labels=True,log=log) as env, (target/f'rune{idx}.bin').open('wb') as out, torch.inference_mode():
        o=env.reset_run(**reset_args(seed))
        check_start(o)
        print(seed,o.header)
        while not o.done and not o.stuck and o.steps<4000:
            b=batch.collate([o])
            logits=model(b)['logits'][0]
            k=int(logits.argmax())
            for key in ('hdr','ti','tf','ci','cf','prior','context'):
                out.write(b[key].numpy().tobytes())
            out.write(logits.numpy().tobytes())
            out.write(struct.pack('<i',k))
            if o.steps%100==0:print(o.steps,o.floor,o.decision,o.hp,o.labels[k],flush=True)
            o=env.step(k)
        if not o.done or o.stuck:
            raise RuntimeError(f'Incomplete reference run at {o.steps}')
        print('done',o.steps,o.floor,o.hp,o.done,o.victory,o.stuck,flush=True)
