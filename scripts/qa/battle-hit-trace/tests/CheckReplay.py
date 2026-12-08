from pathlib import Path
import csv,sys,struct,json
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from ValidateResult import verify
from hashlib import sha256
src,folder=map(Path,sys.argv[1:]);stats={}
for peer in ('host','client'):
    a=src/(peer+'-events.csv');b=folder/('replay-'+peer+'-events.csv')
    def rows(path):
        with path.open(encoding='utf-8-sig',newline='') as f:return list(csv.reader(f))
    original,replayed=rows(a),rows(b)
    assert len(original)==len(replayed) and original[0]==replayed[0]
    non_identical=0
    for before,after in zip(original[1:],replayed[1:]):
        assert before[:12]==after[:12] and before[15:]==after[15:]
        assert all(struct.pack('<f',float(before[i]))==struct.pack('<f',float(after[i])) for i in (12,13,14))
        non_identical+=int(before!=after)
    assert verify(folder/('replay-'+peer))==len(original)-1
    stats[peer]={'rows':len(original)-1,'all16FieldsAndQpcOrderMatch':True,'equivalentFloatSpellingChanged':non_identical,'inputSha256':sha256(a.read_bytes()).hexdigest(),'outputSha256':sha256(b.read_bytes()).hexdigest()}
(folder/'replay.json').write_text(json.dumps(stats,indent=2)+'\n',encoding='utf-8')
print(json.dumps(stats))
