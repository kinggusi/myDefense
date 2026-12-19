from pathlib import Path
import argparse,csv,json

HEADER='phase,stage,tick,frame,seconds,session,shot,actor,net,runtime,species,details,x,y,z,qpc'.split(',')

def verify(stem):
    base=str(stem)
    receipt=dict(line.split('=',1) for line in Path(base+'-trace-result.txt').read_text().splitlines())
    if receipt.get('state')!='PASS' or receipt.get('mode')!='buffered' or int(receipt.get('dropped','-1'))!=0:
        raise ValueError('Missing pass receipt or overflow')
    recorded=int(receipt['recorded'])
    if recorded!=int(receipt['seen']) or Path(base+'-events.partial').exists():raise ValueError('Partial trace')
    with Path(base+'-events.csv').open(encoding='utf-8-sig',newline='') as f:
        reader=csv.reader(f,strict=True)
        if next(reader)!=HEADER:raise ValueError('Schema mismatch')
        n=0;last=-1
        for row in reader:
            if len(row)!=len(HEADER) or int(row[-1])<last:raise ValueError('Invalid record or QPC order')
            last=int(row[-1]);n+=1
    if n!=recorded:raise ValueError('Record count mismatch')
    return n

def keyvalues(path):
    return dict(line.split('=',1) for line in path.read_text(encoding='utf-8-sig').splitlines() if '=' in line)

def verify_pair(folder,rejoin=False):
    folder=Path(folder)
    session=json.loads((folder/'session.json').read_text(encoding='utf-8-sig')).get('session')
    if not isinstance(session,str) or not session.strip():raise ValueError('Missing pair session name')
    boards=[]
    for slot,peer in enumerate(('host','client'),1):
        if (folder/(peer+'-failure.txt')).exists() or not all((folder/(peer+suffix)).is_file() for suffix in ('-done.txt','-drained.txt')):
            raise ValueError('Missing completed and drained pair: '+peer)
        if verify(folder/peer)<=0:raise ValueError('Empty pair log: '+peer)
        done=keyvalues(folder/(peer+'-done.txt'));drain=keyvalues(folder/(peer+'-drained.txt'))
        if done.get('session')!=session or done.get('slot')!=str(slot) or drain.get('room')!=session:
            raise ValueError('Wrong peer/room in done or drain: '+peer)
        markers={}
        with (folder/(peer+'-events.csv')).open(encoding='utf-8-sig',newline='') as f:
            for event in csv.DictReader(f):
                if event['session']!=session:raise ValueError('Foreign or empty event room: '+peer)
                stage=event['stage']
                if stage in ('gate_drained','rejoin_restored','rejoin_observed'):
                    if stage in markers:raise ValueError('Duplicate phase marker: '+stage)
                    markers[stage]=event
        gate=markers.get('gate_drained')
        if not gate or gate['phase']!='drain' or 'tick' not in drain or gate['tick']!=drain['tick']:
            raise ValueError('Missing or mismatched gate_drained tick: '+peer)
        if not rejoin:
            if any(folder.glob(peer+'-rejoin-*')) or len(markers)!=1:raise ValueError('Reconnect evidence on basic A/B: '+peer)
            continue
        final=folder/(peer+'-rejoin-done.txt'); restored_file=folder/(peer+'-rejoin-restored.txt')
        if not final.is_file() or not restored_file.is_file() or (folder/(peer+'-rejoin-failure.txt')).exists():
            raise ValueError('Missing or failed reconnect completion: '+peer)
        restored=keyvalues(restored_file); old=restored.get('runnerBefore');new=restored.get('runnerAfter')
        if restored.get('room')!=session or not old or not new or (old!=new)!=(peer=='client'):
            raise ValueError('Wrong reconnect room or runner identity: '+peer)
        reseen=markers.get('rejoin_restored');observed=markers.get('rejoin_observed')
        if not reseen or not observed or reseen['details']!=new or not (int(gate['qpc'])<int(reseen['qpc'])<int(observed['qpc'])):
            raise ValueError('Missing ordered reconnect observation: '+peer)
        board=final.read_text(encoding='utf-8-sig').strip();players=board.split(',')
        if len(players)!=2 or any(len(slots.split('/'))!=24 or not all(s.isdecimal() for s in slots.split('/')) for slots in players):
            raise ValueError('Incomplete final reconnect board: '+peer)
        boards.append(board)
    if rejoin and boards[0]!=boards[1]:raise ValueError('Final reconnect boards differ')

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--pair',type=Path);p.add_argument('--rejoin',action='store_true');p.add_argument('stems',nargs='*');opt=p.parse_args()
    if opt.pair and not opt.stems:verify_pair(opt.pair,opt.rejoin);print('Both buffered peer receipts valid')
    elif not opt.pair and not opt.rejoin and opt.stems:
        for stem in opt.stems:print(str(stem),verify(stem),'rows verified')
    else:p.error('Specify --pair <run folder> [--rejoin] or independent output stems')
