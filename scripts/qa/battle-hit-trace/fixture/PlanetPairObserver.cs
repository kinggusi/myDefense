#if DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Fusion;
using Fusion.Statistics;
using MyDefense.Battle;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Runtime;
using UnityEngine;
using Watch = System.Diagnostics.Stopwatch;

// Local validation copy only. Observe native Fusion state; all gameplay inputs go through the public authority API.
public sealed class PlanetPairObserver : MonoBehaviour
{
    sealed class Observed
    {
        public BattleMonsterNetworkState Monster;
        public NetworkTransform Transform;
        public NetworkBehaviour.PropertyReader<float> Hp;
        public int LastTick = -1;
    }

    struct Sample
    {
        public int Tick;
        public ulong Id;
        public Vector3 Position;
        public float Hp;
    }

    struct Frame
    {
        public int Tick, Count;
        public double Ms;
        public string Phase;
    }

    BattleWaveStateAuthority authority;
    NetworkRunner clientRunner;
    PlanetClientPhaseSampler clientSampler;
    BattleMonsterPresentationCoordinator presentation;
    PlanetContentApplicator profile;
    BattleP1ValidationSessionProfile request;
    string stem;
    int local, portalStart, maxAlive;
    bool stress198;
    double nextMemory;
    bool allocatorFault;
    MemoryStatisticsSnapshot general,objects;
    readonly List<string> heapSamples = new();
    bool recording, finished;
    string phase = "spawn";
    long previousStamp;
    double ignoreUntil;
    readonly Dictionary<ulong, Observed> live = new();
    readonly HashSet<ulong> seen = new();
    readonly HashSet<ulong> removed = new();
    readonly Dictionary<ulong,string> identities = new();
    readonly Dictionary<ulong,float> stableMaxHp = new();
    readonly List<Sample> states = new(40000);
    readonly List<Frame> frames = new(10000);
    readonly Dictionary<ulong, string> shots = new();
    readonly List<string> hits = new();
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    static string Arg(string key) => Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(key+"=",StringComparison.Ordinal))?.Substring(key.Length+1);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!Environment.GetCommandLineArgs().Contains("-planetPairSurvey")
            || Arg("-env")!="local" || Arg("-apiBaseUrl")!="http://127.0.0.1:18168/api"
            || BattleP1ValidationSessionProfile.Parse(Arg("-fusionSession"),out var desired,out _)!=BattleP1ValidationParseState.Valid)
            return;
        var args=Environment.GetCommandLineArgs(); int li=Array.IndexOf(args,"-logFile");
        if(li<0 || li+1>=args.Length || !Path.IsPathRooted(args[li+1])) return;
        var go=new GameObject("Development planet pair measurements"); DontDestroyOnLoad(go);
        var probe=go.AddComponent<PlanetPairObserver>();
        probe.stress198=req198(desired.InitialWave,args);
        if(!args.Contains("-pressureTrace8") || !probe.stress198 || desired.MapId!="NEPTUNE"){Destroy(go);return;}
        probe.request=desired; probe.stem=Path.Combine(Path.GetDirectoryName(args[li+1]),Path.GetFileNameWithoutExtension(args[li+1]));
        PressureTrace.Open(probe.stem,desired.SessionName);
    }
    static bool req198(int wave,string[] args)=>wave==79 && args.Contains("-planetSurvey198");

    IEnumerator Start()
    {
        yield return Until(() => {
            authority=FindFirstObjectByType<BattleWaveStateAuthority>();
            return authority!=null && authority.IsSpawnedForAccess && authority.Runner!=null && authority.Runner.SessionInfo.IsValid
                && authority.Runner.SessionInfo.Name==request.SessionName && authority.Runner.ActivePlayers.Count()==2
                && authority.GetNetworkedPlayerSlot(authority.Runner.LocalPlayer)>0 && authority.GetInGameGoldForPlayerSlot(2)>0;
        },90,"two peers joined their exact requested session");
        if(finished) yield break;
        local=authority.GetNetworkedPlayerSlot(authority.Runner.LocalPlayer);
        var effective=authority.Runner.Config.Heap;
        var defaults=NetworkProjectConfig.Global.Heap;
        File.WriteAllText(stem+"-config.txt",$"room={request.SessionName}\neffectivePageShift={(int)effective.PageShift}\neffectivePages={effective.PageCount}\nglobalPageShift={(int)defaults.PageShift}\nglobalPages={defaults.PageCount}\nfixtureFlag512={Environment.GetCommandLineArgs().Contains("-planetSurveyHeap512")}\nfixtureFlag1024={Environment.GetCommandLineArgs().Contains("-planetSurveyHeap1024")}\n");
        Application.logMessageReceived+=CheckAllocator;
        yield return Until(() => {
            profile=FindFirstObjectByType<PlanetContentApplicator>(); presentation=FindFirstObjectByType<BattleMonsterPresentationCoordinator>();
            return profile!=null && profile.ActiveProfile!=null && profile.ActiveMapId==request.MapId && profile.ActiveProfile.MapId==request.MapId
                && profile.ActiveEnvironment!=null && presentation!=null;
        },25,"authoritative environment profile");
        if(finished) yield break;
        BattleMonsterNetworkState.PresentationReady+=OnMonster;
        BattleMonsterNetworkState.PresentationRemoved+=OnRemove;
        BattleProjectileNetworkState.PresentationSpawned+=OnShot; BattleProjectileSpawner.PresentationPrimaryArtHit+=OnArtHit; BattleProjectileSpawner.PresentationCastAccepted+=OnCast;
        if (authority.HasStateAuthority)
        {
            var sampler = gameObject.AddComponent<PlanetAuthorityTickSampler>();
            sampler.Observer = this;
            authority.Runner.AddGlobal(sampler);
        }
        else
        {
            try
            {
                clientRunner = authority.Runner;
                if (clientRunner.GameMode != GameMode.Client)
                    throw new InvalidOperationException("Expected a Fusion Client for the phase sampler.");
                clientSampler = gameObject.AddComponent<PlanetClientPhaseSampler>();
                clientRunner.AddGlobal(clientSampler);
            }
            catch (Exception error) { Fail("Client phase setup failed: " + error.Message); }
            if (finished) yield break;
        }
        Debug.Log($"[PlanetSurvey] READY map={profile.ActiveMapId} wave={request.InitialWave} slot={local} host={authority.HasStateAuthority} environment={profile.ActiveEnvironment.name}");
        portalStart=presentation.SpawnEffectCount;
        if(authority.HasStateAuthority){authority.Runner.SessionInfo.IsOpen=false;authority.Runner.SessionInfo.IsVisible=false;}
        phase=PressureTrace.Phase="deploy";
        int[] aliens=stress198 ? Enumerable.Range(0,24).Select(i=>29+i%4).ToArray() : local==1 ? new[]{29,30} : new[]{31,32};
        foreach(int alien in aliens)
        {
            int before=Enumerable.Range(0,24).Count(slot=>authority.GetBoardAlienId(local,slot)==alien);
            authority.RequestDevelopmentMythicFixture(alien,"NONE");
            yield return Until(()=>Enumerable.Range(0,24).Count(slot=>authority.GetBoardAlienId(local,slot)==alien)>before,28,"own board unit "+alien);
            if(finished) yield break;
        }
        yield return Until(()=>Enumerable.Range(1,2).All(owner=>Enumerable.Range(0,24).Count(slot=>authority.GetBoardAlienId(owner,slot)>=29 && authority.GetBoardAlienId(owner,slot)<=32)>=aliens.Length),
            90,"both boards replicate all 24 approved placements");
        if(finished)yield break;
        if(stress198)
        {
            authority.RequestMergeOrSwap(0,23);
            yield return Until(()=>Enumerable.Range(1,2).All(owner=>authority.GetBoardAlienId(owner,23)==29 && authority.GetBoardAlienId(owner,0)==32),20,"both peers replicate slot 0 -> 23 under load");
            if(finished)yield break;
        }
        if(seen.Count!=0 || authority.Player1AliveMonsterCount+authority.Player2AliveMonsterCount!=0){Fail("unexpected monsters before approved swap");yield break;}
        WriteGate("boardready");
        yield return Until(()=>Both("boardready"),50,"both verified approved swaps before W079 release"); if(finished)yield break;
        phase=PressureTrace.Phase="spawn";
        if(authority.HasStateAuthority)
        {
            yield return Until(()=>authority.Executor.IsP1ValidationArmed,20,"validation Wave armed");
            if(finished) yield break;
            yield return new WaitForSecondsRealtime(2);
            if(!authority.TryStartNextWave()){Fail("authority rejected Wave start");yield break;}
        }
        yield return Until(()=>authority.CurrentWave==request.InitialWave && seen.Count>0,30,"Wave started with a rendered real Monster");
        if(finished) yield break;
        recording=true;
        yield return Until(()=>presentation.SpawnEffectCount>portalStart,12,"real portal spawn event presented");
        if(finished)yield break;
        TakePicture("spawn");
        if(request.InitialWave==79)
        {
            yield return Until(()=>authority.Player1AliveMonsterCount+authority.Player2AliveMonsterCount>=120,145,"120 concurrent canonical monsters");
            if(finished) yield break;
            if(stress198)
            {
                if(authority.HasStateAuthority) yield return AddStressGroup();
                if(finished)yield break;
                yield return Until(()=>authority.Player1AliveMonsterCount==99 && authority.Player2AliveMonsterCount==99,75,"99 actual monsters on each lane");
                if(finished)yield break;
            }
            phase=PressureTrace.Phase="crowd";
            yield return Until(()=>live.Count==198 && live.Values.All(x=>x.Monster && x.Monster.Object && x.Monster.Object.IsValid && !x.Monster.IsDead && x.Monster.CurrentHp==x.Monster.MaxHp),30,"all 198 replicated, alive with full native MaxHp");
            if(finished)yield break;
            double portalDeadline=Time.realtimeSinceStartupAsDouble+8;
            while(presentation.SpawnEffectCount-portalStart<198 && Time.realtimeSinceStartupAsDouble<portalDeadline)yield return null;
            TakePicture("pre-release");
            var up=BattleSpriteGeometry.ViewRotation*Vector3.up;
            PressureTrace.Log("socket_up",authority.Runner,details:BattleMonsterArtView.FootHeight.ToString(Invariant),pos:up);
            foreach(var lane in new[]{LaneType.Player1Lane,LaneType.Player2Lane}){
                var anchors=PathManager.Instance.GetPath(lane);int i=0;
                foreach(var anchor in anchors)PressureTrace.Log("waypoint",authority.Runner,details:((int)lane+1)+"/"+(i++),pos:anchor.position);
            }
            try
            {
                bool client = !authority.HasStateAuthority;
                if (client && (clientSampler == null || clientRunner != authority.Runner))
                    throw new InvalidOperationException("Client phase sampler lost before crowd gate.");
                FrameCosts.Begin(client);
            }
            catch (Exception error) { Fail("Frame cost setup failed: " + error.Message); }
            if (finished) yield break;
            WriteGate("crowdready");
            yield return Until(()=>Both("crowdready"),20,"both 198-monster pre-release observations");
            if(finished)yield break;
        }
        PressureTrace.HoldFire=false;
        phase=PressureTrace.Phase="combat";
        yield return Until(()=>shots.Count>0,24,"actual projectile after board replication");
        if(finished)yield break;
        phase = "combat"; File.AppendAllText(stem+"-board.txt",string.Join(",",Enumerable.Range(1,2).Select(owner=>string.Join("/",Enumerable.Range(0,24).Select(i=>authority.GetBoardAlienId(owner,i))))));
        TakePicture("combat");
        yield return new WaitForSecondsRealtime(20);
        PressureTrace.HoldFire=true; phase=PressureTrace.Phase="drain";
        WriteGate("stopped");
        yield return Until(()=>Both("stopped"),30,"both peers begin drain");
        if(finished)yield break;
        yield return new WaitForSecondsRealtime(10);
        TakePicture("drain"); WriteGate("drained");
        yield return Until(()=>Both("drained"),30,"paired post-input drain"); if(finished)yield break;
        PressureTrace.Flush();
        recording=false;
        try
        {
            DetachClientSampler();
            FrameCosts.Finish(stem);
        }
        catch (Exception error) { Fail("Frame cost export failed: " + error.Message); }
        if (finished) yield break;
        Save();
        if(Environment.GetCommandLineArgs().Contains("-qaPressureRejoin"))
            yield return new PressureRejoinProbe().Verify(stem,request.SessionName,authority);
        if(!PressureTrace.CompleteMemoryTrace()){
            // Save() already marks the original observer finished. Write the pair launcher's failure marker explicitly.
            File.WriteAllText(stem+"-failure.txt","Buffered trace export failed or overflowed; reject this run.");
            Application.Quit(7);yield break;
        }
        yield return new WaitForSecondsRealtime(2);
        Application.Quit(0);
    }
    bool Both(string mark)=>File.Exists(Path.Combine(Path.GetDirectoryName(stem),"host-"+mark+".txt")) && File.Exists(Path.Combine(Path.GetDirectoryName(stem),"client-"+mark+".txt"));
    void WriteGate(string mark){
        var b=string.Join(",",Enumerable.Range(1,2).Select(owner=>string.Join("/",Enumerable.Range(0,24).Select(i=>authority.GetBoardAlienId(owner,i)))));
        File.WriteAllText(stem+"-"+mark+".txt",$"tick={authority.Runner.Tick.Raw}\nroom={request.SessionName}\nopen={authority.Runner.SessionInfo.IsOpen}\nvisible={authority.Runner.SessionInfo.IsVisible}\nplayers={authority.Runner.ActivePlayers.Count()}\nwave={authority.CurrentWave}\nlive={live.Count}\nseen={seen.Count}\nlane1={authority.Player1AliveMonsterCount}\nlane2={authority.Player2AliveMonsterCount}\nshots={shots.Count}\nportal={presentation.SpawnEffectCount-portalStart}\nboards={b}\n");
        PressureTrace.Log("gate_"+mark,authority.Runner);PressureTrace.Flush();
    }
    void CheckAllocator(string message,string stack,UnityEngine.LogType logType)
    {
        if(allocatorFault || finished || !message.Contains("[Allocator] Out of Memory"))return;
        allocatorFault=true;
        File.WriteAllLines(stem+"-failed-heap.csv",new[]{"tick,alive,phase,generalFreeBlocks,objectsFreeBlocks"}.Concat(heapSamples));
        File.WriteAllText(stem+"-oom.txt",$"phase={phase}\nlastFrameAlive={maxAlive}\nready={seen.Count}\nshots={shots.Count}\nframeSamples={frames.Count}\n");
    }
    IEnumerator AddStressGroup()
    {
        var e=authority.Executor;
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var spawn=typeof(BattleWaveExecutor).GetMethod("SpawnConfiguredMonster",flags);
        var rows=(IReadOnlyList<WaveSpawnSpecData>)typeof(BattleWaveExecutor).GetField("_currentWaveSpawns",flags).GetValue(e);
        var normal=rows[0];
        if(!e.TryGetCanonicalMonsterDefinition(normal.MonsterId,out var definition)){Fail("unknown canonical stress monster");yield break;}
        var extra=new WaveSpawnSpecData(normal.WaveId,999,BattleLanePolicy.EACH_ACTIVE_PLAYER_LANE,normal.MonsterId,39,0,.15f,normal.HpMultiplier,normal.MoveSpeedMultiplier,"LOCAL_ALLOCATION_STRESS_39");
        for(int pair=0;pair<39;pair++)
        {
            foreach(var lane in new[]{LaneType.Player1Lane,LaneType.Player2Lane})
                if(!(bool)spawn.Invoke(e,new object[]{lane,definition,extra,1f,null})){Fail("extra pressure spawn rejected");yield break;}
            yield return new WaitForSecondsRealtime(.15f);
        }
    }

    void OnMonster(BattleMonsterNetworkState m)
    {
        if(!m || m.RuntimeMonsterId==0 || m.BattleSessionId.ToString()!=request.SessionName) return;
        seen.Add(m.RuntimeMonsterId); PressureTrace.Log("spawn",authority.Runner,net:m.Object.Id.Raw,runtime:m.RuntimeMonsterId,details:m.MonsterId.ToString()+"/"+m.FieldOwnerPlayerId.ToString(),pos:m.transform.position);
        identities.TryAdd(m.RuntimeMonsterId,FormattableString.Invariant($"{m.MonsterId},{m.SpawnWave},{(m.IsBoss?1:0)},{m.LanePolicy},{m.FieldOwnerPlayerId},{m.MaxHp:R}"));
        if(live.ContainsKey(m.RuntimeMonsterId)) return;
        var nt=m.GetComponent<NetworkTransform>(); if(!nt) return;
        live.Add(m.RuntimeMonsterId,new Observed{Monster=m,Transform=nt,Hp=m.GetPropertyReader<float>(nameof(m.CurrentHp))});
    }
    readonly List<string> artHits = new(); readonly List<string> casts = new();
    void OnArtHit(BattleProjectileSpawner source,ulong shot,long actor,long species,bool special,Vector3 position,bool removed){
        if(authority && source && source.Runner==authority.Runner)PressureTrace.Log(removed?"listener_removed":"listener_live",source.Runner,shot,actor,species:species,pos:position);
        if(authority && source && source.Runner==authority.Runner) artHits.Add(FormattableString.Invariant($"{source.Runner.Tick.Raw},{shot},{actor},{species},{(special?1:0)},{phase}"));
    }
    void OnCast(BattleProjectileSpawner source,string room,ulong shot,long actor,long species,bool special,byte pattern,int tick){
        if(authority && source && source.Runner==authority.Runner && room==request.SessionName) casts.Add(FormattableString.Invariant($"{tick},{shot},{actor},{species},{(special?1:0)},{pattern}"));
    }
    void OnRemove(BattleMonsterNetworkState m)
    {
        if(m==null || !m.Object || !m.Object.IsValid) return;
        PressureTrace.Log("remove",authority.Runner,net:m.Object.Id.Raw,runtime:m.RuntimeMonsterId,details:m.MonsterId.ToString()+"/"+m.FieldOwnerPlayerId.ToString(),pos:m.transform.position);
        if(live.Remove(m.RuntimeMonsterId))removed.Add(m.RuntimeMonsterId);
    }
    void OnShot(BattleProjectileNetworkState p)
    {
        if(!p || p.BattleSessionId.ToString()!=request.SessionName || !shots.TryAdd(p.RuntimeProjectileId,
            $"{p.AttackerAlienSpecId},{p.TargetNetworkId.Raw},{(p.IsUnitSpecial?1:0)}")) return;
        if(p.HasStateAuthority)
        {
            var shotId=p.RuntimeProjectileId;
            p.AuthoritativeHit+=e=>hits.Add($"{shotId},{e.TargetRuntimeId},{e.Payload.Amount.ToString("R",Invariant)}");
        }
    }
    void TakePicture(string phase)
    {
        ignoreUntil=Time.realtimeSinceStartupAsDouble+.45;
        // Headless run records actual world and projected target coordinates.
        WriteVisibleRoots(phase);
    }
    void WriteVisibleRoots(string picture)
    {
        // Synchronous pre-release measurement, before the paired barrier.
        var camera=Camera.main;
        if(!camera) return;
        using(var writer=new StreamWriter(stem+"-"+picture+"-roots.csv"))
        {
            writer.WriteLine("tick,id,spec,hp,dead,x,y,z,bodyCenterPixelX,bodyCenterTopPixelY,owner,net,bodyWorldX,bodyWorldY,bodyWorldZ,localPointX,localPointY,localPointZ,viewportX,viewportY");
            foreach(var pair in live)
            {
                var m=pair.Value.Monster;
                if(!m || !m.Object || !m.Object.IsValid) continue;
                var view=m.GetComponent<BattleMonsterArtView>(); if(!view || !view.BodyRenderer)continue;
                var position=m.transform.position;
                var center=view.BodyRenderer.bounds.center;
                var screen=camera.WorldToScreenPoint(center);
                var viewport=camera.WorldToViewportPoint(center);
                var anchor=m.TryGetPresentationPosition(out var remapped)?remapped:position;
                writer.WriteLine(FormattableString.Invariant($"{authority.Runner.Tick.Raw},{pair.Key},{m.MonsterId},{m.CurrentHp:R},{(m.IsDead?1:0)},{position.x:R},{position.y:R},{position.z:R},{screen.x:R},{Screen.height-screen.y:R},{m.FieldOwnerPlayerId},{m.Object.Id.Raw},{center.x:R},{center.y:R},{center.z:R},{anchor.x:R},{anchor.y:R},{anchor.z:R},{viewport.x:R},{viewport.y:R}"));
            }
        }
    }
    void LateUpdate()
    {
        if(!recording||finished||authority==null||!authority.IsSpawnedForAccess)return;
        var now=Watch.GetTimestamp(); int alive=authority.Player1AliveMonsterCount+authority.Player2AliveMonsterCount;
        if(request.InitialWave==10)
            alive+=live.Values.Count(s=>s.Monster && s.Monster.Object && s.Monster.Object.IsValid && s.Monster.IsBoss && !s.Monster.IsDead);
        if(request.InitialWave==79 && Time.realtimeSinceStartupAsDouble>=nextMemory)
        {
            nextMemory=Time.realtimeSinceStartupAsDouble+1;
            authority.Runner.GetMemorySnapshot(MemoryStatisticsSnapshot.TargetAllocator.General,ref general);
            authority.Runner.GetMemorySnapshot(MemoryStatisticsSnapshot.TargetAllocator.Objects,ref objects);
            heapSamples.Add($"{authority.Runner.Tick.Raw},{alive},{phase},{general.TotalFreeBlocks},{objects.TotalFreeBlocks}");
        }
        maxAlive=Math.Max(maxAlive,alive);
        if(previousStamp>0 && alive>0 && Time.realtimeSinceStartupAsDouble>=ignoreUntil)
            frames.Add(new Frame{Tick=authority.Runner.Tick.Raw,Count=alive,Phase=phase,Ms=(now-previousStamp)*1000d/Watch.Frequency});
        previousStamp=now;
        if(authority.HasStateAuthority)return;
        foreach(var pair in live)
        {
            var s=pair.Value; var m=s.Monster;
            if(m==null || !m.Object || !m.Object.IsValid || !s.Transform || !s.Transform.StateBufferIsValid)continue;
            if(!m.TryGetSnapshotsBuffers(out NetworkBehaviourBuffer mf,out NetworkBehaviourBuffer mt,out _)
                || !s.Transform.TryGetSnapshotsBuffers(out NetworkBehaviourBuffer tf,out NetworkBehaviourBuffer tt,out _))continue;
            if(mf.Tick==tf.Tick) ReadProxy(pair.Key,s,mf,tf);
            if(mt.Tick==tt.Tick) ReadProxy(pair.Key,s,mt,tt);
        }
    }
    void ReadProxy(ulong id,Observed s,NetworkBehaviourBuffer m,NetworkBehaviourBuffer t)
    {
        int tick=t.Tick.Raw;
        if(tick<=s.LastTick || tick%8!=0)return; s.LastTick=tick;
        stableMaxHp[id]=s.Monster.MaxHp;
        states.Add(new Sample{Id=id,Tick=tick,Position=t.ReinterpretState<NetworkTRSPData>().Position,Hp=s.Hp.Read(m)});
    }
    internal void SampleAuthority()
    {
        if(!recording || finished || !authority || !authority.IsSpawnedForAccess) return;
        int tick=authority.Runner.Tick.Raw; if(tick%8!=0) return;
        foreach(var pair in live)
        {
            var s=pair.Value; var m=s.Monster;
            if(m==null || !m.Object || !m.Object.IsValid || !s.Transform || !s.Transform.StateBufferIsValid || tick<=s.LastTick) continue;
            s.LastTick=tick;
            stableMaxHp[pair.Key]=m.MaxHp;
            // Movement has completed for this tick; Fusion subsequently serializes this actual canonical transform.
            states.Add(new Sample{Id=pair.Key,Tick=tick,Hp=m.CurrentHp,Position=m.transform.position});
        }
    }
    void Save()
    {
        File.WriteAllLines(stem+"-arthits.csv",new[]{"tick,shot,actor,species,special,phase"}.Concat(artHits)); File.WriteAllLines(stem+"-casts.csv",new[]{"castTick,shot,actor,species,special,pattern"}.Concat(casts)); using(var w=new StreamWriter(stem+"-state.csv")) {
            w.WriteLine("tick,id,hp,x,y,z");
            foreach(var s in states)w.WriteLine(FormattableString.Invariant($"{s.Tick},{s.Id},{s.Hp:R},{s.Position.x:R},{s.Position.y:R},{s.Position.z:R}"));
        }
        using(var w=new StreamWriter(stem+"-frames.csv")){
            w.WriteLine("tick,alive,frameMs,phase");
            foreach(var f in frames) w.WriteLine(FormattableString.Invariant($"{f.Tick},{f.Count},{f.Ms:F3},{f.Phase}"));
        }
        File.WriteAllLines(stem+"-shots.csv",new[]{"id,alien,targetNetworkId,special"}.Concat(shots.Select(v=>v.Key+","+v.Value)));
        File.WriteAllLines(stem+"-hits.csv",new[]{"shot,monster,damage"}.Concat(hits));
        File.WriteAllLines(stem+"-heap.csv",new[]{"tick,alive,phase,generalFreeBlocks,objectsFreeBlocks"}.Concat(heapSamples));
        File.WriteAllLines(stem+"-monsters.csv",new[]{"id,spec,wave,boss,lane,owner,firstEventMaxHp,maxHp,removed"}.Concat(identities.Select(v=>v.Key+","+v.Value+","+stableMaxHp.GetValueOrDefault(v.Key).ToString("R",Invariant)+","+(removed.Contains(v.Key)?1:0))));
        File.WriteAllText(stem+"-done.txt",$"session={request.SessionName}\nmap={profile.ActiveMapId}\nwave={request.InitialWave}\nslot={local}\nportalBursts={presentation.SpawnEffectCount-portalStart}\nseen={seen.Count}\nremoved={removed.Count}\nmaxAlive={maxAlive}\nframeSamples={frames.Count}\nstateSamples={states.Count}\nshots={shots.Count}\nhits={hits.Count}\n");
        Debug.Log($"[PlanetSurvey] DONE map={profile.ActiveMapId} slot={local} maxAlive={maxAlive} portal={presentation.SpawnEffectCount-portalStart} frameSamples={frames.Count} states={states.Count} shots={shots.Count} hits={hits.Count}");
        finished=true;
    }
    IEnumerator Until(Func<bool> pred,float timeout,string requirement)
    {
        double deadline=Time.realtimeSinceStartupAsDouble+timeout;
        while(Time.realtimeSinceStartupAsDouble<deadline){if(pred())yield break;yield return null;}
        Fail(requirement);
    }
    // Detach from the original runner before the rejoin probe can install a new one.
    void DetachClientSampler()
    {
        var runner = clientRunner;
        var sampler = clientSampler;
        clientRunner = null;
        clientSampler = null;
        if (sampler == null) return;
        try
        {
            if (runner != null && runner.IsRunning) runner.RemoveGlobal(sampler);
        }
        finally
        {
            if (sampler != null) Destroy(sampler);
        }
    }

    void CancelMeasurements()
    {
        try { DetachClientSampler(); }
        catch (Exception error) { Debug.LogException(error); }
        finally { FrameCosts.Cancel(); }
    }

    void OnApplicationQuit() => CancelMeasurements();

    void Fail(string reason)
    {
        if(finished)return; finished=true;
        CancelMeasurements();
        Debug.LogError("[PlanetSurvey] FAILED "+reason); if(stem!=null)File.WriteAllText(stem+"-failure.txt",reason); Application.Quit(7);
    }
    void OnDestroy()
    {
        CancelMeasurements();
        Application.logMessageReceived-=CheckAllocator;
        BattleMonsterNetworkState.PresentationReady-=OnMonster; BattleMonsterNetworkState.PresentationRemoved-=OnRemove;
        BattleProjectileNetworkState.PresentationSpawned-=OnShot; BattleProjectileSpawner.PresentationPrimaryArtHit-=OnArtHit; BattleProjectileSpawner.PresentationCastAccepted-=OnCast;
    }
}

[SimulationBehaviourAttribute(Stages = SimulationStages.Forward | SimulationStages.Resimulate, Modes = SimulationModes.Client)]
public sealed class PlanetClientPhaseSampler : SimulationBehaviour, IBeforeAllTicks, IAfterAllTicks,
    IBeforeClientPredictionReset, IAfterClientPredictionReset, IBeforeUpdateRemotePrefabs, IAfterUpdateRemotePrefabs
{
    public void BeforeAllTicks(bool resimulation, int tickCount) =>
        FrameCosts.BeforePhase(resimulation ? FrameCosts.Phase.Resimulation : FrameCosts.Phase.Forward, tickCount);

    public void AfterAllTicks(bool resimulation, int tickCount) =>
        FrameCosts.AfterPhase(resimulation ? FrameCosts.Phase.Resimulation : FrameCosts.Phase.Forward, tickCount);

    public void BeforeClientPredictionReset() => FrameCosts.BeforePhase(FrameCosts.Phase.PredictionReset);
    public void AfterClientPredictionReset() => FrameCosts.AfterPhase(FrameCosts.Phase.PredictionReset);
    public void BeforeUpdateRemotePrefabs() => FrameCosts.BeforePhase(FrameCosts.Phase.RemotePrefabs);
    public void AfterUpdateRemotePrefabs() => FrameCosts.AfterPhase(FrameCosts.Phase.RemotePrefabs);
}

public sealed class PlanetAuthorityTickSampler : SimulationBehaviour, IAfterTick
{
    public PlanetPairObserver Observer;
    public void AfterTick() => Observer?.SampleAuthority();
}
#endif
