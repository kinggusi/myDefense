#if DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyDefense.Battle;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using UnityEngine;

// Optional same-process cold-runner reconnect, after measured combat and 10s drain.
// This observer never resends historical hits, changes wallets, or injects damage.
public sealed class PressureRejoinProbe
{
    string stem, directory, room;
    string oldBoard;
    bool failed;
    bool Has(string peer,string mark)=>File.Exists(Path.Combine(directory,peer+"-rejoin-"+mark+".txt"));
    void Write(string mark,string value){File.WriteAllText(stem+"-rejoin-"+mark+".txt",value);}
    static string Board(BattleWaveStateAuthority b)=>string.Join(",",Enumerable.Range(1,2).Select(p=>string.Join("/",Enumerable.Range(0,24).Select(i=>b.GetBoardAlienId(p,i)))));
    void Fail(string why){failed=true;Write("failure",why);File.WriteAllText(stem+"-failure.txt","optional reconnect: "+why);Debug.LogWarning("[PressureRejoin] "+why);}
    IEnumerator Until(Func<bool> check,int sec,string why)
    {
        var deadline=Time.realtimeSinceStartupAsDouble+sec;
        while(Time.realtimeSinceStartupAsDouble<deadline){if(check())yield break;yield return null;}
        Fail(why);
    }
    public IEnumerator Verify(string roleStem,string roomName,BattleWaveStateAuthority first)
    {
        stem=roleStem;directory=Path.GetDirectoryName(stem);room=roomName;oldBoard=Board(first);
        bool isHost=first.HasStateAuthority;
        int oldRunner=first.Runner.GetInstanceID();
        int sceneIndex=first.gameObject.scene.buildIndex;
        PressureTrace.Phase="rejoin";
        PressureTrace.Log("rejoin_before",first.Runner,details:oldRunner.ToString());PressureTrace.Flush();
        Write("start",oldBoard);
        yield return Until(()=>Has("client","start")&&Has("host","start"),20,"both completed combat drain");if(failed)yield break;
        BattleWaveStateAuthority active=first;
        if(isHost)
        {
            first.Runner.SessionInfo.IsVisible=false;first.Runner.SessionInfo.IsOpen=true;
            Write("permit",room);
            yield return Until(()=>first.GetPlayerConnectionState(2)==PlayerConnectionState.DISCONNECTED&&first.Runner.ActivePlayers.Count()==1,45,"host observes gameplay disconnect");if(failed)yield break;
            Write("offline",Board(first));
            yield return Until(()=>first.GetPlayerConnectionState(2)==PlayerConnectionState.CONNECTED&&first.Runner.ActivePlayers.Count()==2,60,"host observes same slot rejoin");if(failed)yield break;
            first.Runner.SessionInfo.IsOpen=false;first.Runner.SessionInfo.IsVisible=false;
        }
        else
        {
            yield return Until(()=>Has("host","permit"),20,"host permits isolated rejoin");if(failed)yield break;
            var life=UnityEngine.Object.FindFirstObjectByType<BattleRunnerLifecycle>();
            if(!life || life.Runner!=first.Runner){Fail("prior lifecycle missing");yield break;}
            var stop=life.StopAsync();yield return Until(()=>stop.IsCompleted,30,"native runner shutdown");if(failed)yield break;
            if(stop.IsFaulted){Fail(stop.Exception.ToString());yield break;}
            yield return Until(()=>Has("host","offline"),45,"native disconnection observed");if(failed)yield break;
            if(!life)life=UnityEngine.Object.FindFirstObjectByType<BattleRunnerLifecycle>();
            if(!life)
            {
                // Runner shutdown unloads its network Battle scene and the scene-owned lifecycle.
                // The original Battle entry point recreates it and reuses the same command-line identity.
                if(sceneIndex<0){Fail("original Battle build index unavailable");yield break;}
                var loading=UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneIndex,UnityEngine.SceneManagement.LoadSceneMode.Single);
                if(loading==null){Fail("real Battle re-entry returned no operation");yield break;}
                yield return Until(()=>loading.isDone,40,"reload original Battle scene in same process");if(failed)yield break;
            }
            else if(life.Runner==null)
            {
                var join=life.StartClientAsync(room,"dev-client");yield return Until(()=>join.IsCompleted,55,"native client reconnect");if(failed)yield break;
                if(join.IsFaulted){Fail(join.Exception.ToString());yield break;}
            }
            yield return Until(()=>{
                active=UnityEngine.Object.FindFirstObjectByType<BattleWaveStateAuthority>();
                return active!=null && active.IsSpawnedForAccess && active.Runner!=null && active.Runner.IsRunning
                    && active.Runner.GetInstanceID()!=oldRunner && active.Runner.SessionInfo.IsValid && active.Runner.SessionInfo.Name==room
                    && active.GetNetworkedPlayerSlot(active.Runner.LocalPlayer)==2 && Board(active)==oldBoard;
            },50,"new runner receives original full boards and room");if(failed)yield break;
        }
        if(Board(active)!=oldBoard|| active.Player1AliveMonsterCount+active.Player2AliveMonsterCount!=0){Fail("unexpected restored board or live target");yield break;}
        PressureTrace.Phase="rejoin_observe";
        PressureTrace.Log("rejoin_restored",active.Runner,details:active.Runner.GetInstanceID().ToString());PressureTrace.Flush();
        Write("restored",$"runnerBefore={oldRunner}\nrunnerAfter={active.Runner.GetInstanceID()}\nframe={Time.frameCount}\nroom={room}\nwave={active.CurrentWave}\nboards={oldBoard}\n");
        yield return Until(()=>Has("host","restored")&&Has("client","restored"),30,"paired restored observation");if(failed)yield break;
        yield return new WaitForSecondsRealtime(6);
        if(!isHost)active.RequestMergeOrSwap(0,23);
        yield return Until(()=>active.GetBoardAlienId(2,0)==29 && active.GetBoardAlienId(2,23)==32,20,"restored client and host confirm a fresh board input");if(failed)yield break;
        PressureTrace.Log("rejoin_observed",active.Runner);PressureTrace.Flush();
        Write("done",Board(active));
        yield return Until(()=>Has("host","done")&&Has("client","done"),25,"paired final receipt");
    }
}
#endif
