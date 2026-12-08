import csv,json,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from ValidateResult import HEADER,verify,verify_pair
d=Path(sys.argv[1]);n=0
def good(condition):
    global n
    assert condition;n+=1
def bad(stem):
    try:verify(d/stem)
    except (ValueError,OSError):return True
    return False
good(verify(d/'normal')==2)
good(verify(d/'empty')==0)
good(bad('overflow'))
good(bad('unpublished'))
with (d/'normal-events.csv').open(encoding='utf-8',newline='') as f:rows=list(csv.DictReader(f))
good(rows[0]['details']=='한글,"quote"\r\nsecond' and rows[1]['details']=='')
good([r['qpc'] for r in rows]==['21971234567890','21971234567891'] and rows[0]['seconds']=='45.12346')
(d/'corrupt-trace-result.txt').write_text('state=PASS\nmode=buffered\nseen=5\nrecorded=5\ndropped=0\n')
(d/'corrupt-events.csv').write_bytes((d/'normal-events.csv').read_bytes())
good(bad('corrupt'))
def pair_stub(name,rejoin=False):
    room='fixture-'+name;folder=d/name;folder.mkdir();(folder/'session.json').write_text(json.dumps({'session':room}))
    for slot,peer in enumerate(('host','client'),1):
        stamp=str(100+slot);start='-111';after='-222' if peer=='client' else start
        def event(stage,tick,qpc,detail='',phase='drain'):
            return [phase,stage,tick,10,'2.00000',room,0,0,0,0,0,detail,0,0,0,qpc]
        trace=[event('gate_drained',stamp,100)]
        (folder/(peer+'-done.txt')).write_text(f'session={room}\nslot={slot}\n')
        (folder/(peer+'-drained.txt')).write_text(f'room={room}\ntick={stamp}\n')
        if rejoin:
            trace.extend([event('rejoin_restored',200,150,after,'rejoin_observe'),event('rejoin_observed',310,310,'','rejoin_observe')]);board='/'.join(['29']*24)
            (folder/(peer+'-rejoin-done.txt')).write_text(board+','+board)
            (folder/(peer+'-rejoin-restored.txt')).write_text(f'room={room}\nrunnerBefore={start}\nrunnerAfter={after}\n')
        (folder/(peer+'-trace-result.txt')).write_text(f'state=PASS\nmode=buffered\nseen={len(trace)}\nrecorded={len(trace)}\ndropped=0\n')
        with (folder/(peer+'-events.csv')).open('w',encoding='utf-8',newline='') as f:
            w=csv.writer(f);w.writerow(HEADER);w.writerows(trace)
    return folder
normal_pair=pair_stub('pair-checked');good(verify_pair(normal_pair) is None)
def reject(folder,rejoin=False):
    try:verify_pair(folder,rejoin)
    except (OSError,ValueError):return True
    return False
(normal_pair/'client-failure.txt').write_text('detected failure')
good(reject(normal_pair))
overflow_pair=pair_stub('pair-overflow')
(overflow_pair/'host-trace-result.txt').write_bytes((d/'overflow-trace-result.txt').read_bytes())
good(reject(overflow_pair))
for name,file,a,b in [('wrong-room','client-done.txt','fixture-wrong-room','other'),('wrong-slot','host-done.txt','slot=1','slot=2'),
                      ('wrong-drain','host-drained.txt','tick=101','tick=375'),('wrong-event','client-events.csv','fixture-wrong-event','other'),
                      ('no-gate','client-events.csv','gate_drained','other_stage')]:
    folder=pair_stub(name);path=folder/file;path.write_text(path.read_text().replace(a,b));good(reject(folder))
joined=pair_stub('rejoin-ok',True);good(verify_pair(joined,True) is None);good(reject(joined))
good(reject(pair_stub('no-rejoin'),True))
for peer in ('host','client'):
    folder=pair_stub('missing-'+peer,True);path=folder/(peer+'-rejoin-done.txt');path.rename(path.with_suffix('.missing'));good(reject(folder,True))
for name,file,a,b in [('stale-restored','client-rejoin-restored.txt','fixture-stale-restored','other'),('same-runner','client-rejoin-restored.txt','runnerAfter=-222','runnerAfter=-111'),
                      ('no-rejoin-event','host-events.csv','rejoin_observed','other_stage'),('board-mismatch','client-rejoin-done.txt','29','30')]:
    folder=pair_stub(name,True);path=folder/file;path.write_text(path.read_text().replace(a,b));good(reject(folder,True))
print('receipt and CSV checks',n,'PASS')
