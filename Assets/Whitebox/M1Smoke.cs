using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HideAndSeek
{
    // Two standalone players exercise the same networking and phase entry points as the room UI.
    public sealed class M1Smoke : MonoBehaviour
    {
        public M1Room room;
        public static bool Active { get; private set; }
        // Hidden player smoke runs inject a virtual mouse without an OS foreground window.
        public static bool SimulatedMouse { get; private set; }
        bool agreeInLegacyNetworkTest;
        void Update()
        {
            if (!agreeInLegacyNetworkTest || !room.State || !room.State.IsSpawned) return;
            var game=room.State;
            if (game.voteOpen.Value && !game.consents.Contains(room.net.LocalClientId))
                game.VoteRpc(game.ballot.Value,true);
        }
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-m1Series")) { yield return VerifySeries(args); yield break; }
            if (args.Contains("-m1Rules60")) { yield return VerifyRules60(); yield break; }
            if (args.Contains("-m1Waiting")) { yield return VerifyWaiting(args); yield break; }
            agreeInLegacyNetworkTest=args.Contains("-m1Client");
            if (args.Contains("-m1Tutorial") || args.Contains("-m1OfficerTutorial"))
            {
                int shots = Array.IndexOf(args, "-m1TutorialShots");
                string directory = shots >= 0 && shots + 1 < args.Length ? args[shots + 1] : null;
                yield return VerifyTutorial(args.Contains("-m1OfficerTutorial"), directory);
                yield break;
            }
            if (args.Contains("-m1StreetMaps")) { yield return VerifyStreetMaps(args); yield break; }
            if (args.Any(a => a.StartsWith("-m1", StringComparison.Ordinal)))
                room.MapChoice = StreetMap.ParcelStreet;
            int uiIndex=Array.IndexOf(args,"-m1Interface");
            if (uiIndex>=0 && uiIndex+1<args.Length)
            {
                yield return VerifyInterface(args[uiIndex+1]);
                yield break;
            }
            int gearInput = Array.IndexOf(args,"-m1DetectorInput");
            if (gearInput >= 0 && gearInput+1 < args.Length)
            {
                yield return VerifyDetectorInput(args[gearInput+1]);
                yield break;
            }
            if (args.Contains("-m1Detectors")) { yield return VerifyDetectors(args.Contains("-m1Host")); yield break; }
            if ((args.Contains("-m1Possession") || args.Contains("-m1Pose"))) { yield return VerifyPossession(args.Contains("-m1Host")); yield break; }
            if (args.Contains("-m1WatchCamera")) { yield return VerifyWatchCamera(); yield break; }
            if (args.Contains("-m1Props")) { yield return VerifyShotPhysics(args.Contains("-m1Host")); yield break; }
            if (args.Contains("-m1Party") || args.Contains("-m1Refused")) { yield return VerifyParty(args); yield break; }
            if (args.Contains("-m1Motion"))
            {
                yield return VerifyMotion();
                yield break;
            }
            if (args.Contains("-m1Demo")) { yield return VerifyDemo(); yield break; }
            if (args.Contains("-m1Capture") && !args.Contains("-m1Host") && !args.Contains("-m1Client"))
            {
                yield return VerifyCapture();
                yield break;
            }
            if (args.Contains("-m1Solo"))
            {
                yield return Solo();
                yield break;
            }
            bool host = args.Contains("-m1Host"), client = args.Contains("-m1Client");
            if (!host && !client) yield break;
            Active = true;
            bool cloud = args.Contains("-m1Cloud");
            int captureIndex = Array.IndexOf(args, "-m1Capture");
            int codeIndex = Array.IndexOf(args, "-m1Code");
            int playersIndex = Array.IndexOf(args,"-m1Players");
            int players = playersIndex < 0 ? 2 : int.Parse(args[playersIndex+1]);
            room.SlowLoad = client;
            var task = room.Connect(cloud, host, codeIndex >= 0 ? args[codeIndex + 1] : "", client);
            yield return new WaitUntil(() => task.IsCompleted);
            if (cloud && room.Code.Length > 0) Debug.Log("M1 smoke room " + room.Code);
            if (room.Status.StartsWith("连接失败")) { Application.Quit(2); yield break; }
            float timeout = Time.realtimeSinceStartup + 200;
            int verified = 0, watchingMatch = 0;
            bool sawLoad = false, sawTimedWatch = false, sawWalk = false, sawReturn = false;
            int timedRound = 0;
            float loadingAt = 0, watchAt = 0, next = 0;
            while (Time.realtimeSinceStartup < timeout)
            {
                var g = room.State;
                if (!g || !g.IsSpawned) { yield return null; continue; }
                var phase = g.phase.Value;
                if (host && phase == M1Phase.Lobby && room.net.ConnectedClientsIds.Count == players)
                    g.Begin(0, 5, players == 2);
                if (phase == M1Phase.Loading && watchingMatch != g.match.Value)
                {
                    watchingMatch = g.match.Value;
                    sawLoad = true;
                    loadingAt = Time.realtimeSinceStartup;
                    sawTimedWatch = sawWalk = sawReturn = false;
                    timedRound = 0;
                }
                var i = g.IndexOf(g.hunter.Value);
                if (i >= 0 && phase is M1Phase.Count or M1Phase.Turn or M1Phase.Watch)
                {
                    var h = g.seats[i];
                    bool mine = room.net.LocalClientId == g.hunter.Value;
                    if (phase == M1Phase.Count || phase == M1Phase.Turn)
                    {
                        if (Time.realtimeSinceStartup - loadingAt < 2.5f || h.position != M1GameState.Mark || h.yaw != 0)
                        { Debug.LogError("M1 smoke failed: load barrier or count pose"); break; }
                        if (phase == M1Phase.Count && g.round.Value > 5 && sawWalk) sawReturn = true;
                    }
                    float targetSeconds = g.round.Value == 5 ? M1Rules.MinCountSeconds + .5f : 10f;
                    if (phase == M1Phase.Watch && timedRound != g.round.Value)
                    {
                        timedRound = g.round.Value;
                        watchAt = Time.realtimeSinceStartup;
                        if (Mathf.Abs(g.remaining.Value - targetSeconds*M1Rules.WatchMultiplier) > .7f)
                            throw new InvalidOperationException("Replicated chase clock does not match the officer's count");
                        sawTimedWatch = true;
                    }
                    if (phase == M1Phase.Watch && Vector3.Distance(h.position, M1GameState.Mark) > .7f) sawWalk = true;
                    // Shorten only the chase after both players have had time to observe patrol movement.
                    if (host && phase==M1Phase.Watch && Time.realtimeSinceStartup-watchAt>1.6f) g.remaining.Value=.01f;
                    if (host && sawWalk && phase == M1Phase.Count && g.round.Value > 5) g.remaining.Value=.01f;
                    if (sawWalk && captureIndex >= 0)
                    {
                        CaptureView(room.view.eye, args[captureIndex + 1]);
                        captureIndex = -1;
                    }
                    if (Time.realtimeSinceStartup >= next)
                    {
                        g.ControlRpc(g.match.Value, g.round.Value, phase, Vector2.up, 180, mine && g.CountElapsed >= targetSeconds);
                        next = Time.realtimeSinceStartup + .09f;
                    }
                }
                if (phase == M1Phase.Result && verified != g.match.Value)
                {
                    if (g.touchWin.Value || g.TotalCount!=M1Rules.CountGoalSeconds || g.round.Value<=5)
                        throw new InvalidOperationException("Replicated result missing cumulative count victory");
                    if (!sawLoad || !sawTimedWatch || !sawWalk || !sawReturn)
                    { Debug.LogError($"M1 smoke failed: load={sawLoad} timedWatch={sawTimedWatch} walk={sawWalk} return={sawReturn}"); break; }
                    verified = g.match.Value;
                    Debug.Log($"M1 smoke validated match={verified} hunter={g.hunter.Value} role={(host ? "host" : "client")}");
                    if (verified == 2)
                    {
                        yield return new WaitForSecondsRealtime(host ? 2 : .5f);
                        var leaving = room.Leave();
                        yield return new WaitUntil(() => leaving.IsCompleted);
                        Application.Quit(0);
                        yield break;
                    }
                    if (host)
                    {
                        yield return new WaitForSecondsRealtime(.6f);
                        g.Begin(room.net.ConnectedClientsIds.First(id => id != 0), 5, true);
                    }
                }
                yield return null;
            }
            Debug.LogError("M1 smoke did not complete");
            Application.Quit(3);
        }

        IEnumerator VerifyStreetMaps(string[] args)
        {
            Active = true;
            bool host = args.Contains("-m1Host"), client = args.Contains("-m1Client");
            bool solo = !host && !client;
            room.MapChoice = StreetMap.Market;
            if (solo) room.StartSolo();
            else
            {
                var connect=room.Connect(false,host);
                yield return new WaitUntil(() => connect.IsCompleted);
                yield return new WaitUntil(() => room.State && room.State.roster.Count == 2);
                if (host) { room.TwoPlayers=true; room.Begin(); }
            }
            var g=room.State;
            StreetMap[] choices={StreetMap.Market,StreetMap.ParcelStreet,StreetMap.Random};
            for (int i=0;i<choices.Length;i++)
            {
                int epoch=i+1;
                yield return new WaitUntil(()=>g.match.Value==epoch && g.phase.Value==M1Phase.Count);
                var map=g.activeMap.Value;
                var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByName(StreetMaps.Scene(map));
                if (!scene.isLoaded || UnityEngine.SceneManagement.SceneManager.sceneCount!=2 ||
                    (choices[i]!=StreetMap.Random && choices[i]!=map) ||
                    g.propPoses.Count<1 || !g.PropTransform(g.propPoses.Count-1))
                    throw new Exception("Map selection or prop registration failed in match "+epoch);
                var models = room.view.streetProps;
                var groups = Enumerable.Range(0,g.propPoses.Count).GroupBy(index =>
                    g.PropTransform(index).GetComponent<MeshFilter>().sharedMesh).ToArray();
                var pools = StreetMaps.Pools(map);
                var expected = pools.Items.Concat(pools.Scenery).ToArray();
                if (groups.Length != expected.Length || expected.Distinct().Count() != expected.Length)
                    throw new Exception($"Incomplete or overlapping pools on {map}");
                foreach (var group in groups)
                {
                    int form = Array.FindIndex(models,model => model.GetComponent<MeshFilter>().sharedMesh == group.Key);
                    if (!expected.Contains((StreetForm)form)) throw new Exception($"Unexpected {group.Key.name} on {map}");
                    if (pools.Scenery.Contains((StreetForm)form) && group.Any(index =>
                        !g.PropTransform(index).GetComponent<Rigidbody>().isKinematic))
                        throw new Exception($"Unattached {group.Key.name} on {map}");
                    var probe = g.seats[0];
                    if (probe.id == g.hunter.Value) probe = g.seats[1];
                    probe.form = form;
                    bool reachable = form >= 0 && group.Any(index => {
                        var at = g.PropTransform(index).position;
                        for (int angle=0;angle<8;angle++)
                        {
                            probe.position = at + Quaternion.Euler(0,angle*45,0)*Vector3.forward*1.1f;
                            var pivot = probe.position + Vector3.up * 1.3f;
                            var center = g.PropTransform(index).GetComponent<Collider>().bounds.center;
                            if (g.FindPossession(probe,Quaternion.LookRotation(center-pivot),out var next) && next.possessedProp == index+1) return true;
                        }
                        return false;
                    });
                    if (!reachable) throw new Exception($"Cannot possess {group.Key.name} on {map}");
                }
                foreach (var seat in g.seats)
                    if (seat.preview == seat.form || new[]{seat.preview,seat.form}.Any(form =>
                        !pools.Items.Contains((StreetForm)form)))
                        throw new Exception($"Invalid initial form or preview on {map}");
                Debug.Log($"MAP CHECK match={epoch} map={map} props={g.propPoses.Count} forms={groups.Length}");
                if (solo && i<2)
                {
                    int capture=Array.IndexOf(args,"-m1Capture");
                    if(capture>=0 && capture+1<args.Length)
                    {
                        var eye=room.view.eye;
                        var cam = map == StreetMap.Market ? new Vector3(1,17,-35) : new Vector3(15,25,-40);
                        var focus = map == StreetMap.Market ? new Vector3(0,0,-2) : new Vector3(0,0,1);
                        eye.transform.SetPositionAndRotation(cam,Quaternion.LookRotation(focus-cam));
                        string file=args[capture+1];
                        CaptureView(eye,i==0 ? file : Path.ChangeExtension(file,"village.png"));
                    }
                    int seat=g.IndexOf(g.ControlledSeat);
                    Vector2[] route = map == StreetMap.Market ? new Vector2[] {
                        new(2.5f,-28),new(2.5f,-25),new(-.2f,-21.6f),new(-7,-21.6f),
                        new(-7,-12),new(-7,-4),new(-7,6),new(-7,18.8f),new(-4.4f,18.8f),
                        new(-3.8f,5),new(-3.8f,.3f),new(4.6f,.3f),new(4.6f,-3.6f),
                        new(13.9f,-3.6f),new(13.9f,4.8f),new(13,6.2f),new(13,16),
                        new(13,25.8f),new(3.6f,25.8f),new(3.6f,31.6f),new(0,34)
                    } : new Vector2[] {
                        new(.2f,-31),new(-3.3f,-25),new(-5.6f,-20),new(-5.8f,-13),new(-4.3f,-7),
                        new(.1f,-1),new(4.2f,6),new(4.9f,12),new(3,19),new(-1.2f,24),new(-3,29),new(0,34)
                    };
                    foreach(var waypoint in route)
                    {
                        for(int tick=0;;tick++)
                        {
                            var pos=g.seats[seat].position;
                            Vector2 delta=waypoint-new Vector2(pos.x,pos.z);
                            if(delta.magnitude < .15f)
                            {
                                if(map==StreetMap.Market && waypoint==new Vector2(-7,6) && pos.y<2.7f)
                                    throw new Exception("The covered walk no longer reaches the bridge");
                                if(map==StreetMap.Market && waypoint==new Vector2(13,16) && pos.y>-1.3f)
                                    throw new Exception("The recessed yard floor is too high");
                                break;
                            }
                            if(tick>290) throw new Exception($"Walking {map} stopped at {pos} approaching {waypoint}");
                            g.remaining.Value=10f;
                            g.ControlRpc(epoch,g.round.Value,M1Phase.Count,Vector2.up,Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg,false);
                            yield return new WaitForFixedUpdate();
                        }
                    }
                    // Start at each access point and climb using the normal jump RPC.
                    IEnumerator Climb(string label, Vector3 start, Vector3[] landings)
                    {
                        var runner=g.seats[seat];
                        runner.form=(int)StreetForm.ProduceCrate;
                        runner.position=start;
                        runner.pose=Quaternion.identity;
                        runner.yaw=0;
                        g.seats[seat]=runner;
                        g.ControlRpc(epoch,g.round.Value,M1Phase.Count,Vector2.zero,0,false);
                        for(int tick=0;tick<8;tick++) yield return new WaitForFixedUpdate();
                        foreach(var landing in landings)
                        {
                            for(int tick=0;tick<58;tick++)
                            {
                                var feet=g.seats[seat].position;
                                Vector2 delta=new(landing.x-feet.x,landing.z-feet.z);
                                float heading=Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
                                g.remaining.Value=10f;
                                g.ControlRpc(epoch,g.round.Value,M1Phase.Count,delta.magnitude>.1f ? Vector2.up : Vector2.zero,
                                    delta.magnitude>.1f ? heading : g.seats[seat].yaw,false,tick==0);
                                yield return new WaitForFixedUpdate();
                            }
                            var actual=g.seats[seat].position;
                            if(actual.y<landing.y-.09f || actual.y>landing.y+.4f ||
                                new Vector2(actual.x-landing.x,actual.z-landing.z).magnitude>.25f)
                                throw new Exception($"{label} failed landing {landing} at {actual}");
                        }
                        Debug.Log($"CLIMB PASS {label} height={g.seats[seat].position.y:F2}");
                    }
                    if(map==StreetMap.Market)
                    {
                        yield return Climb("Sorting hall",new(5.15f,0,2.3f),new Vector3[]{
                            new(7.08f,.67f,2.6f),new(8.9f,1.62f,2.45f),new(11.2f,2.64f,1.99f),new(11.2f,3.62f,.55f)});
                        var support=new M1Seat { id=100, form=(int)StreetForm.GrainSack,
                            position=new Vector3(-8,2.8f,4.5f),pose=Quaternion.identity,locked=true };
                        g.seats.Add(support);
                        yield return Climb("Market window via locked teammate",new(-6.35f,2.81f,4.5f),new Vector3[]{
                            new(-8,3.555f,4.5f),new(-8.55f,4.51f,6.2f)});
                        g.seats.RemoveAt(g.seats.Count-1);
                    }
                    else
                    {
                        IEnumerator ClimbHouse(string name,float width,float eaves,bool tall)
                        {
                            var house=GameObject.Find(name).transform;
                            var points=new System.Collections.Generic.List<Vector3>();
                            float x=width/2+1.75f;
                            void Add(float px,float py,float pz) => points.Add(house.TransformPoint(new Vector3(px,py,pz)));
                            Add(x,tall ? .755f : .67f,-3.78f); Add(x,1.65f,-1.65f);
                            float end=.72f;
                            if(tall) Add(x,2.59f,end);
                            else end=-.55f;
                            Add(width/2+.6f,eaves,end);
                            Add(width/2-.8f,eaves+.3f,end);
                            yield return Climb(name,house.TransformPoint(new Vector3(x,0,-5.4f)),points.ToArray());
                        }
                        yield return ClimbHouse("Village-granary",7.3f,3.6f,true);
                        yield return ClimbHouse("Village-wood-store",6.1f,2.75f,false);
                    }
                    Debug.Log($"Walked {map} from spawn to the north yard");
                    yield return VerifyMountedHost(g,seat,map == StreetMap.Market ? StreetForm.FestoonLantern : StreetForm.Persimmon);
                }
                yield return new WaitForSecondsRealtime(.6f);
                if (!client)
                {
                    int runner=g.seats[0].id==g.hunter.Value ? 1 : 0;
                    var s=g.seats[runner];
                    s.position=M1GameState.Mark;
                    g.seats[runner]=s;
                }
                yield return new WaitUntil(()=>g.phase.Value==M1Phase.Result);
                if (!client && i+1<choices.Length)
                {
                    yield return new WaitForSecondsRealtime(.5f);
                    room.MapChoice=choices[i+1];
                    if(solo) g.BeginSolo(room.MapChoice);
                    else room.Begin();
                }
            }
            Debug.Log("STREET MAPS PASS");
            yield return new WaitForSecondsRealtime(host ? 1 : .2f);
            Application.Quit(0);
        }

        IEnumerator VerifyMountedHost(M1GameState g,int seatIndex,StreetForm form)
        {
            var runner = g.seats[seatIndex];
            var aim = AimAtMountedHost(g,ref runner,form,out var target);
            g.seats[seatIndex]=runner;
            g.remaining.Value=10f;
            g.PossessRpc(g.match.Value,g.round.Value,target,aim.eulerAngles.y,Mathf.DeltaAngle(0,aim.eulerAngles.x));
            var start=g.PropTransform(target-1).position;
            for (int i=0;i<8;i++) yield return new WaitForFixedUpdate();
            var occupied=g.seats[seatIndex];
            if (occupied.possessedProp!=target || Vector3.Distance(occupied.position,start)>.01f)
                throw new Exception($"{form} did not stay on its mount after possession");
            g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.right,0,false);
            for (int i=0;i<12;i++) yield return new WaitForFixedUpdate();
            if (Vector3.Distance(g.seats[seatIndex].position,occupied.position)<.1f)
                throw new Exception($"{form} could not leave its mount");
            Debug.Log($"MOUNT PASS {form}");
        }

        Quaternion AimAtMountedHost(M1GameState g,ref M1Seat runner,StreetForm form,out int targetId,float radius=2.4f)
        {
            var mesh = room.view.streetProps[(int)form].GetComponent<MeshFilter>().sharedMesh;
            runner.pose=Quaternion.identity;
            for (int index=0;index<g.propPoses.Count;index++)
            {
                var target=g.PropTransform(index);
                if (target.GetComponent<MeshFilter>().sharedMesh!=mesh) continue;
                var center=target.GetComponent<Collider>().bounds.center;
                for (int side=0;side<8;side++)
                {
                    runner.position=target.position+Quaternion.Euler(0,side*45,0)*Vector3.forward*radius;
                    runner.position.y=0;
                    if (Mathf.Abs(runner.position.x)>g.WalkLimit || Mathf.Abs(runner.position.z)>M1GameState.StreetHalfLength-2) continue;
                    var look=Quaternion.LookRotation(center-runner.position-Vector3.up*1.3f);
                    if (!g.FindPossession(runner,look,out var candidate) || candidate.possessedProp!=index+1) continue;
                    targetId=candidate.possessedProp;
                    return look;
                }
            }
            throw new Exception($"Cannot possess {form} from ground level");
        }
        // A hidden Windows player has no presented back buffer. Render the gameplay eye directly.
        static void CaptureView(Camera eye, string path)
        {
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var oldTarget = eye.targetTexture;
            var oldActive = RenderTexture.active;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                eye.targetTexture = target;
                eye.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                eye.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        static IEnumerator Screenshot(string directory, string name)
        {
            yield return new WaitForEndOfFrame();
            var pixels = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            Destroy(pixels);
        }

        static void RequestSoloTurn(M1GameState g, float elapsed = 10)
        {
            bool swap = g.ControlledSeat != g.hunter.Value;
            if (swap) g.SwitchSoloRole();
            g.remaining.Value += g.CountElapsed - elapsed;
            g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,0,true);
            if (swap) g.SwitchSoloRole();
        }

        IEnumerator VerifyRules60()
        {
            Active = true;
            room.StartSolo();
            var g = room.State;
            yield return new WaitUntil(()=>g && g.phase.Value==M1Phase.Count);
            int runner = g.IndexOf(g.ControlledSeat), officer = g.IndexOf(g.hunter.Value);
            void Input(bool dash=false,bool turn=false,bool sprint=false,Vector2 move=default,float yaw=0) =>
                g.ControlRpc(g.match.Value,g.round.Value,g.phase.Value,move,yaw,turn,dash:dash,sprint:sprint);
            void Check(bool ok,string why) { if (!ok) throw new Exception("RULES60: "+why); }
            void Place(int i, Vector3 at,float yaw)
            {
                var seat=g.seats[i]; seat.position=at; seat.yaw=yaw; seat.pose=Quaternion.Euler(0,yaw,0); g.seats[i]=seat;
            }
            Check(g.energy.Value<10,"empty opening energy");
            g.SwitchSoloRole(); Input(turn:true);
            yield return new WaitForFixedUpdate();
            Check(g.phase.Value==M1Phase.Count,"turn before 5s");
            yield return new WaitUntil(()=>g.CountElapsed>=10.2f);
            Check(Mathf.Abs(g.energy.Value-g.CountElapsed*30f)<2,"count recharge or ten-second limit");
            yield return new WaitUntil(()=>g.CountElapsed>=15.1f);
            Check(g.energy.Value==450,"energy cap");
            float elapsed=g.CountElapsed; Input(turn:true);
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Watch);
            Check(Mathf.Abs(g.remaining.Value-elapsed*3)<.3f,"watch duration");
            g.EquipRpc(g.match.Value,g.round.Value,true); g.UseEchoRpc(g.match.Value,g.round.Value,0);
            Check(g.energy.Value==400,"scan cost");
            g.EquipRpc(g.match.Value,g.round.Value,false); g.EquipRpc(g.match.Value,g.round.Value,true);
            g.UseEchoRpc(g.match.Value,g.round.Value,0); Check(g.energy.Value==400,"repeat scan after equip");
            g.EquipRpc(g.match.Value,g.round.Value,false); g.ShootRpc(g.match.Value,g.round.Value,90,55);
            yield return new WaitForFixedUpdate();
            Check(Mathf.Abs(g.energy.Value-385)<1 && g.shotSerial.Value==1,"shared shot cost");
            var e=g.energy.Value;
            yield return new WaitForSeconds(.6f);
            Check(g.energy.Value==e,"energy must not recharge during watch");
            var at=new Vector3(0,20,0);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube); floor.layer=8;
            floor.transform.position=at+Vector3.down*.5f; floor.transform.localScale=new Vector3(20,1,20);
            Physics.SyncTransforms(); Place(officer,at,0); Place(runner,at+Vector3.forward*8,180);
            Input(sprint:true,move:Vector2.up); yield return new WaitForFixedUpdate();
            Check(g.seats[officer].position.z>g.rules.hunterMoveSpeed*Time.fixedDeltaTime*1.3f,"sprint speed");
            g.SwitchSoloRole(); Input(dash:true); Check(!g.seats[runner].watchDashSpent,"visible dash");
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube); wall.layer=8;
            wall.transform.position=at+new Vector3(0,1,4); wall.transform.localScale=new Vector3(4,3,.1f);
            Physics.SyncTransforms(); Check(!g.Observed(g.seats[runner]),"wall occlusion");
            wall.SetActive(false); Destroy(wall);
            Place(runner,at+Vector3.back*2,0);
            Place(officer,g.seats[runner].position,0); yield return new WaitForFixedUpdate();
            Check(g.phase.Value==M1Phase.Watch,"passive officer contact");
            Place(officer,at,0); Input(dash:true);
            Check(g.seats[runner].watchDashSpent,"watch dash press");
            Place(officer,at,180);
            yield return new WaitForSeconds(1);
            Check(g.phase.Value==M1Phase.Result && g.touchWin.Value,"dash through newly visible area");
            Destroy(floor); g.BeginSolo(); yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            g.remaining.Value=.01f; yield return new WaitForFixedUpdate();
            Check(g.phase.Value==M1Phase.Result && !g.touchWin.Value && g.TotalCount==60,"60s victory");
            Debug.Log("RULES60 PASS: count, energy, action intervals, sprint, vision, passive contact and dash win");
            Application.Quit(0);
        }

        IEnumerator VerifyInterface(string directory)
        {
            Directory.CreateDirectory(directory);
            yield return new WaitUntil(()=>UnityEngine.SceneManagement.SceneManager.GetSceneByName("M1Road").isLoaded);
            yield return Screenshot(directory, "Menu");
            room.StartSolo();
            var g=room.State;
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            room.view.Resume();
            yield return null;
            yield return Screenshot(directory, "Runner");
            g.remaining.Value+=g.CountElapsed-5.25f;
            g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.up,0,false);
            yield return new WaitForSeconds(.5f);
            yield return Screenshot(directory, "Count");
            Cursor.lockState=CursorLockMode.None;
            yield return null;
            yield return Screenshot(directory, "Settings");
            room.ShowGuide();
            yield return null;
            yield return Screenshot(directory, "Guide");
            room.view.Resume();
            g.SwitchSoloRole();
            RequestSoloTurn(g);
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Turn);
            yield return new WaitForSeconds(.2f);
            yield return Screenshot(directory, "Transition");
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Watch);
            yield return Screenshot(directory, "Officer");
            while (g.phase.Value!=M1Phase.Result)
            {
                g.remaining.Value=.01f;
                yield return new WaitForFixedUpdate();
            }
            yield return Screenshot(directory, "Result");
            Debug.Log("Interface screenshots complete");
            Application.Quit();
        }

        IEnumerator VerifyWatchCamera()
        {
            SimulatedMouse=true;
            room.StartSolo();
            var g=room.State;
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            RequestSoloTurn(g);
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Watch);
            room.view.Resume();
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();
            int index=g.IndexOf(g.ControlledSeat);
            var start=g.seats[index].position;
            float startYaw = g.seats[index].yaw;
            var eye=room.view.eye.transform;
            var freeStart=eye.position;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return new WaitForSeconds(.3f);
            if (Vector3.Distance(eye.position,freeStart)<.6f || g.seats[index].position!=start)
                throw new Exception("Free camera must move independently");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F,Key.W));
            yield return new WaitForSeconds(.15f);
            if (!room.view.WatchBodyView || Vector3.Distance(eye.position,freeStart)>.15f)
                throw new Exception("F did not return the camera to the body");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));
            InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(45/room.Sensitivity,0));
            yield return new WaitForSeconds(.2f);
            var aimed=g.seats[index];
            if (!aimed.locked || aimed.position!=start || Mathf.Abs(Mathf.DeltaAngle(aimed.yaw,startYaw))>1)
                throw new Exception("Body view moved the hidden host");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D,Key.LeftShift));
            yield return new WaitForSeconds(.4f);
            if (g.seats[index].position != start) throw new Exception("Shift moved the host");
            freeStart=eye.position;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F,Key.W));
            yield return new WaitForSeconds(.3f);
            if (room.view.WatchBodyView || Vector3.Distance(eye.position,freeStart)<.6f)
                throw new Exception("Second F must restore free flight");
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            Debug.Log("Watch camera PASS: free flight, locked host and camera switching");
            Application.Quit();
        }

        IEnumerator VerifyMotion()
        {
            Active = true;
            room.StartSolo();
            var game = room.State;
            yield return new WaitUntil(() => game.phase.Value == M1Phase.Count);
            int runner = game.IndexOf(game.ControlledSeat);
            float runnerStartX = game.seats[runner].position.x;
            game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Count,Vector2.right,0,false);
            for (int i=0;i<5;i++) yield return new WaitForFixedUpdate();
            float runnerSpeed = (game.seats[runner].position.x-runnerStartX)/(5*Time.fixedDeltaTime);
            if (Mathf.Abs(runnerSpeed-game.rules.moveSpeed)>.02f) throw new Exception($"Runner walk speed {runnerSpeed}");
            Vector3 start = game.seats[runner].position;
            void Act(bool jump=false,bool toggle=false,bool dash=false) =>
                game.ControlRpc(game.match.Value,game.round.Value,game.phase.Value,Vector2.up,0,false,jump,toggle,dash:dash);
            Act(jump:true);
            for (int i=0;i<3;i++) yield return new WaitForFixedUpdate();
            Act(toggle:true);
            var parked = game.seats[runner].position;
            if (!game.seats[runner].locked || parked.y < .1f || parked.z-start.z < .15f)
                throw new InvalidOperationException("Jump did not lock in flight");
            Act(jump:true);
            for (int i=0;i<20;i++) yield return new WaitForFixedUpdate();
            if (game.seats[runner].position != parked) throw new InvalidOperationException("Air lock drifted");
            Act(toggle:true);
            for (int i=0;i<4;i++) yield return new WaitForFixedUpdate();
            var released = game.seats[runner].position;
            if (released.y >= parked.y || released.z-parked.z > .5f)
                throw new InvalidOperationException("Release did not restore falling movement");
            for (int i=0;i<26;i++) yield return new WaitForFixedUpdate();
            if (game.seats[runner].position.y > .01f) throw new InvalidOperationException("Runner failed to land");
            Act(toggle:true);
            Act(dash:true);
            if (game.seats[runner].dashReadyAt != 0) throw new Exception("Locked runner started a dash");
            Act(toggle:true);
            var launch = game.seats[runner];
            Act(dash:true);
            double ready = game.seats[runner].dashReadyAt;
            if (Math.Abs(ready-game.NetworkManager.ServerTime.Time-M1GameState.DashCooldown)>.05) throw new Exception("Wrong dash cooldown");
            for (int i=0;i<8;i++) yield return new WaitForFixedUpdate();
            var flight=game.seats[runner];
            if (flight.position.z-launch.position.z < .15f || flight.position.y-launch.position.y < .035f ||
                Quaternion.Angle(launch.pose,flight.pose)<1f)
                throw new Exception($"Runner body did not launch and rotate: {launch.position} -> {flight.position}");
            game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Count,Vector2.up,90,false,recover:true);
            var recovered = game.seats[runner];
            var facingRight = Quaternion.Euler(0,90,0);
            if (Quaternion.Angle(recovered.pose,facingRight) > .1f || recovered.dashReadyAt != ready)
                throw new Exception("Mid-air recovery must right the runner and preserve the dash cooldown");
            yield return new WaitForFixedUpdate();
            var walking = game.seats[runner];
            var step = walking.position - recovered.position;
            if (Mathf.Abs(step.x-game.rules.moveSpeed*Time.fixedDeltaTime) > .01f || Mathf.Abs(step.z) > .01f ||
                Quaternion.Angle(walking.pose,facingRight) > .1f)
                throw new Exception($"Recovered runner failed to move in the new direction immediately: {step}");
            Act(dash:true);
            if (game.seats[runner].dashReadyAt != ready) throw new Exception("Repeated input bypassed dash cooldown");
            yield return new WaitUntil(()=>game.NetworkManager.ServerTime.Time >= ready+.05);
            Act(dash:true);
            if (game.seats[runner].dashReadyAt <= ready) throw new Exception("Runner could not dash again after cooldown");
            game.SwitchSoloRole();
            RequestSoloTurn(game);
            yield return new WaitForFixedUpdate();
            IEnumerator CheckTransition(M1Phase expected)
            {
                if (game.phase.Value!=expected) throw new Exception("Transition missing");
                var id=game.ControlledSeat;
                var before=game.seats[game.IndexOf(id)];
                game.SwitchSoloRole();
                Act(jump:true,toggle:true);
                game.ShootRpc(game.match.Value,game.round.Value,0,0);
                game.PossessRpc(game.match.Value,game.round.Value,1,0,0);
                yield return new WaitForFixedUpdate();
                var after=game.seats[game.IndexOf(id)];
                if (game.ControlledSeat!=id || !after.Equals(before) || game.shotSerial.Value!=0)
                    throw new Exception("Transition allowed action");
            }
            yield return CheckTransition(M1Phase.Turn);
            yield return new WaitUntil(() => game.phase.Value == M1Phase.Watch);
            int officer = game.IndexOf(game.hunter.Value);
            float officerStartX = game.seats[officer].position.x;
            game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Watch,Vector2.right,0,false);
            for (int i=0;i<5;i++) yield return new WaitForFixedUpdate();
            float patrolSpeed = (game.seats[officer].position.x-officerStartX)/(5*Time.fixedDeltaTime);
            if (Mathf.Abs(patrolSpeed-game.rules.hunterMoveSpeed)>.02f)
                throw new Exception($"Patrol speed {patrolSpeed} expected {game.rules.hunterMoveSpeed}");
            Act(jump:true);
            for (int i=0;i<4;i++) yield return new WaitForFixedUpdate();
            if (game.seats[game.IndexOf(game.hunter.Value)].position.y < .2f)
                throw new InvalidOperationException("Officer failed to jump");
            game.SwitchSoloRole();
            parked=game.seats[runner].position;
            double beforeWatchDash=game.seats[runner].dashReadyAt;
            Act(jump:true,toggle:true);
            for (int i=0;i<5;i++) yield return new WaitForFixedUpdate();
            if (game.seats[runner].position!=parked || !game.seats[runner].locked || game.seats[runner].dashReadyAt!=beforeWatchDash)
                throw new Exception("Watch allowed runner movement");
            game.remaining.Value=.01f;
            yield return new WaitForFixedUpdate();
            yield return CheckTransition(M1Phase.TurnAway);
            yield return new WaitUntil(()=>game.phase.Value==M1Phase.Count);
            void RequestTurn(int round) =>
                game.ControlRpc(game.match.Value,round,M1Phase.Count,Vector2.zero,0,true);
            float roundBudget=game.remaining.Value;
            game.remaining.Value=roundBudget-5;
            RequestTurn(game.round.Value);
            yield return new WaitForFixedUpdate();
            if (game.phase.Value!=M1Phase.Count) throw new Exception("Runner ended the count");
            game.SwitchSoloRole();
            game.remaining.Value=roundBudget-4.99f;
            RequestTurn(game.round.Value);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            if (game.phase.Value!=M1Phase.Count) throw new Exception("Early press ended the count");
            RequestTurn(game.round.Value-1);
            yield return new WaitForFixedUpdate();
            if (game.phase.Value!=M1Phase.Count) throw new Exception("Stale request ended the count");
            game.remaining.Value=roundBudget-5;
            RequestTurn(game.round.Value);
            yield return new WaitForFixedUpdate();
            if (game.phase.Value!=M1Phase.Turn) throw new Exception("Officer could not end count at five seconds");
            game.remaining.Value=.01f;
            yield return new WaitForFixedUpdate();
            if (game.phase.Value!=M1Phase.Watch || Mathf.Abs(game.remaining.Value-15)>.001f)
                throw new Exception("Minimum count must give fifteen seconds of chase");
            for (int i=0;i<2;i++)
            {
                game.remaining.Value=.01f;
                yield return new WaitForFixedUpdate();
            }
            if (game.round.Value!=3 || game.phase.Value!=M1Phase.Count) throw new Exception("Missing third count");
            game.remaining.Value+=game.CountElapsed-11;
            yield return new WaitForFixedUpdate();
            if (game.phase.Value!=M1Phase.Count) throw new Exception("Unexpected automatic turn");
            Debug.Log($"Timing PASS: patrol {patrolSpeed:F1} m/s, manual turn and no ten-second limit");
            Debug.Log("Validated jump, mid-air lock and dash recovery, landing and frozen host during inspection");
            Application.Quit(0);
        }

        void ShootAtRunner(M1GameState game,int targetIndex)
        {
            var runner = game.seats[targetIndex];
            var box = room.view.streetProps[runner.form].GetComponent<BoxCollider>();
            var target = game.ModelOrigin(runner) + M1GameState.Rotation(runner)*box.center;
            var eye = game.seats[game.IndexOf(game.hunter.Value)].position + Vector3.up*1.62f;
            var aim = Quaternion.LookRotation(target-eye).eulerAngles;
            game.ShootRpc(game.match.Value,game.round.Value,aim.y,Mathf.DeltaAngle(0,aim.x));
        }

        IEnumerator VerifyCapture()
        {
            Active = true;
            room.StartSolo();
            var game = room.State;
            float deadline = Time.realtimeSinceStartup + 50;
            yield return new WaitUntil(() => game && game.phase.Value == M1Phase.Count);
            ulong runner = game.ControlledSeat;
            for (int i = 0; i < 18; i++)
            {
                game.ControlRpc(game.match.Value, game.round.Value, game.phase.Value, Vector2.up, 0, false);
                yield return new WaitForFixedUpdate();
            }
            var moved = game.seats[game.IndexOf(runner)].position;
            if (moved.z <= M1GameState.StartZ + .1f) throw new InvalidOperationException("Capture test runner did not move");
            game.SwitchSoloRole();
            RequestSoloTurn(game);
            yield return new WaitUntil(() => game.phase.Value == M1Phase.Watch);
            int serial = game.captureSerial.Value;
            int shotSerial = game.shotSerial.Value;
            int targetIndex = game.IndexOf(runner);
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "Capture smoke blocker";
            blocker.layer = 8;
            blocker.transform.position = new Vector3(0, 1.2f, 0);
            blocker.transform.localScale = new Vector3(2, 2.4f, 2);
            Physics.SyncTransforms();
            ShootAtRunner(game,targetIndex);
            yield return new WaitForFixedUpdate();
            if (game.bullet.Value.stage != BulletStage.Flying) throw new Exception("Expected a travelling shot");
            yield return new WaitUntil(() => game.bullet.Value.stage!=BulletStage.Flying);
            if (game.bullet.Value.stage!=BulletStage.Surface || game.seats[targetIndex].captured || game.captureSerial.Value != serial
                || game.shotSerial.Value != shotSerial + 1)
                throw new InvalidOperationException("Scene obstruction did not block shot");
            Destroy(blocker);
            Physics.SyncTransforms();
            yield return new WaitForSecondsRealtime(game.rules.shotCooldown + .1f);
            shotSerial = game.shotSerial.Value;
            ShootAtRunner(game,targetIndex);
            yield return new WaitForFixedUpdate();
            yield return new WaitUntil(() => game.bullet.Value.stage!=BulletStage.Flying);
            if (!game.seats[targetIndex].captured || game.captureSerial.Value != serial + 1
                || game.shotSerial.Value != shotSerial + 1)
                throw new InvalidOperationException("Clear shot did not capture runner");
            ShootAtRunner(game,targetIndex);
            yield return new WaitForFixedUpdate();
            if (game.captureSerial.Value != serial + 1 || game.shotSerial.Value != shotSerial + 1)
                throw new InvalidOperationException("Shot cooldown allowed duplicate capture");
            yield return new WaitUntil(() => game.phase.Value == M1Phase.Count || Time.realtimeSinceStartup > deadline);
            if (Time.realtimeSinceStartup > deadline) throw new InvalidOperationException("Capture test did not reach next count");
            var respawned = game.seats[targetIndex];
            if (respawned.captured || Mathf.Abs(respawned.position.z - M1GameState.StartZ) > .01f)
                throw new InvalidOperationException("Captured runner did not respawn at start");
            Debug.Log("Validated scene obstruction, clear shot, capture state, cooldown, hidden body and next-round respawn");
            Application.Quit(0);
        }

        IEnumerator VerifyPossession(bool host)
        {
            Active=true;
            var connect=room.Connect(false,host);
            yield return new WaitUntil(()=>connect.IsCompleted && room.State);
            var g=room.State;
            if (host)
            {
                yield return new WaitUntil(()=>room.net.ConnectedClientsIds.Count==2);
                g.Begin(0,1,true);
            }
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            int index=g.IndexOf(1);
            if (M1Rules.PossessRange!=12 || M1Rules.PossessCooldown(.5f)!=3 || M1Rules.PossessCooldown(3)!=3 ||
                M1Rules.PossessCooldown(7.25f)!=7.25f || M1Rules.PossessCooldown(12)!=12)
                throw new Exception("Incorrect possession distance or cooldown curve");

            IEnumerator Await(Func<bool> ready,float seconds,string step)
            {
                float deadline=Time.realtimeSinceStartup+seconds;
                while (!ready() && Time.realtimeSinceStartup<deadline) yield return null;
                if (!ready()) throw new Exception($"Possession smoke timed out during {step} ({g.phase.Value})");
            }

            int target=0;
            if (host)
            {
                var probe=g.seats[index];
                probe.form=(int)StreetForm.ProduceCrate;
                var look=AimAtMountedHost(g,ref probe,StreetForm.Persimmon,out target,9f);
                probe.yaw=look.eulerAngles.y;
                probe.possessReadyAtCount=g.TotalCount+2f;
                g.seats[index]=probe;
            }

            bool AimFrom(M1Seat seat,int prop,out Quaternion look)
            {
                var body=g.PropTransform(prop-1);
                var box=body.GetComponent<BoxCollider>();
                var center=body.TransformPoint(box.center);
                look=Quaternion.LookRotation(center-seat.position-Vector3.up*1.3f);
                float pitch=Mathf.DeltaAngle(0,look.eulerAngles.x);
                return pitch>=-65 && pitch<=70 && g.FindPossession(seat,look,out var next) && next.possessedProp==prop;
            }

            if (!host)
            {
                // Aim from the pose actually replicated by the host; loose scenery can differ until the next snapshot.
                var mesh=room.view.streetProps[(int)StreetForm.Persimmon].GetComponent<MeshFilter>().sharedMesh;
                Quaternion aim=Quaternion.identity;
                bool SeesTarget()
                {
                    var seat=g.seats[index];
                    if (seat.form!=(int)StreetForm.ProduceCrate || seat.possessReadyAtCount<=0) return false;
                    for (int i=1;i<=g.propPoses.Count;i++)
                        if (g.PropTransform(i-1).GetComponent<MeshFilter>().sharedMesh==mesh && AimFrom(seat,i,out aim) &&
                            Mathf.Abs(Mathf.DeltaAngle(aim.eulerAngles.y,seat.yaw))<.1f)
                        { target=i; return true; }
                    return false;
                }
                yield return Await(SeesTarget,5,"aiming at a distant mounted host");
                void RequestTarget() =>
                    g.PossessRpc(g.match.Value,g.round.Value,target,aim.eulerAngles.y,Mathf.DeltaAngle(0,aim.eulerAngles.x));
                if (g.PossessionCooldownRemaining(g.seats[index])<.5f)
                    throw new Exception("Cooldown rejection fixture was not ready in time");
                RequestTarget();
                // The following reliable RPC acknowledges that the server processed the attempt.
                g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,aim.eulerAngles.y,false,toggleLock:true);
                yield return Await(()=>g.seats[index].locked,2,"acknowledging the early transfer attempt");
                if (g.shells.Count!=0 || g.seats[index].Possessing)
                    throw new Exception("The server accepted an otherwise valid transfer during cooldown");
                g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,aim.eulerAngles.y,false,toggleLock:true);
                yield return Await(()=>!g.seats[index].locked && g.PossessionCooldownRemaining(g.seats[index])==0,4,"unlocking after cooldown");
                RequestTarget();
            }
            yield return Await(()=>g.shells.Count==1 && g.seats[index].possessedProp==target,8,"replicating the transfer");
            var occupied=g.seats[index];
            var shell=g.shells[0];
            var crateBox=room.view.streetProps[shell.form].GetComponent<BoxCollider>();
            var oldCenter=g.ModelOrigin(shell)+shell.pose*crateBox.center;
            var fruit=g.PropTransform(target-1);
            var distance=Vector3.Distance(oldCenter,fruit.TransformPoint(fruit.GetComponent<BoxCollider>().center));
            float cooldown=g.PossessionCooldownRemaining(occupied);
            if (shell.form!=(int)StreetForm.ProduceCrate || occupied.form!=(int)StreetForm.Persimmon ||
                distance<=5 || distance>12 || Mathf.Abs(cooldown-distance)>.65f)
                throw new Exception($"Distant transfer or replicated cooldown incorrect: {distance} m, {cooldown} s");

            yield return new WaitForSecondsRealtime(host ? .12f : .45f);
            if (g.shells.Count!=1 || fruit.GetComponent<Collider>().enabled ||
                Vector3.Distance(occupied.position,g.seats[index].position)>.01f)
                throw new Exception("Cooldown allowed a transfer or the fruit left its mount early");
            if (!host)
            {
                var away=Quaternion.LookRotation(shell.position-occupied.position).eulerAngles.y;
                g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.up,away,false,dash:true);
            }
            bool Dashed()
            {
                var moving=g.seats[index];
                return moving.possessedProp==target && moving.dashReadyAt>0 &&
                    Vector3.Distance(occupied.position,moving.position)>.08f &&
                    Vector3.Angle(occupied.pose*Vector3.up,moving.pose*Vector3.up)>1;
            }
            yield return Await(Dashed,3,"replicating the mounted runner's dash displacement and rotation");
            double dashReadyAt = g.seats[index].dashReadyAt;
            const float recoveryYaw = 37f;
            if (!host)
                g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,recoveryYaw,false,recover:true);
            bool Recovered()
            {
                var seat = g.seats[index];
                var upright = Quaternion.Euler(0, recoveryYaw, 0);
                return seat.possessedProp == target && seat.dashReadyAt == dashReadyAt &&
                    Quaternion.Angle(seat.pose, upright) < .1f && Quaternion.Angle(fruit.rotation, upright) < .1f;
            }
            yield return Await(Recovered,3,"replicating recovery of the possessed fruit");

            if (host)
            {
                yield return Await(()=>g.CanEndCount,7,"waiting for the officer to end the count");
                g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,0,true);
            }
            yield return Await(()=>g.phase.Value==M1Phase.Turn,7,"turning toward the runner");
            float paused=g.PossessionCooldownRemaining(g.seats[index]);
            yield return Await(()=>g.phase.Value==M1Phase.Watch,3,"entering inspection");
            yield return new WaitForSecondsRealtime(host ? 1f : .4f);
            if (paused<.5f || Mathf.Abs(paused-g.PossessionCooldownRemaining(g.seats[index]))>.03f)
                throw new Exception("Possession cooldown ticked during turn or inspection");
            if (host) g.remaining.Value=.01f;
            yield return Await(()=>g.phase.Value==M1Phase.TurnAway,4,"turning away");
            if (Mathf.Abs(paused-g.PossessionCooldownRemaining(g.seats[index]))>.03f)
                throw new Exception("Possession cooldown ticked while turning away");
            yield return Await(()=>g.phase.Value==M1Phase.Count && g.CountElapsed>.35f,4,"resuming the next count");
            if (Mathf.Abs(g.PossessionCooldownRemaining(g.seats[index])-(paused-g.CountElapsed))>.06f)
                throw new Exception("Replicated cooldown failed to resume on the next count");
            yield return Await(()=>g.PossessionCooldownRemaining(g.seats[index])==0,9,"finishing cooldown");
            if (g.shells.Count!=1) throw new Exception("Possession repeated while cooling down");
            Debug.Log($"POSSESSION PASS: {distance:F2} m transfer, paused and resumed cooldown, mounted dash and rotation replicated");
            if (host) yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(0);
        }

        static IEnumerator WaitForRadarReady(M1GameState game)
        {
            int round = game.round.Value;
            float deadline = Time.time + M1GameState.ScanDuration + 2f;
            while (game.EchoCooldownRemaining > 0 && Time.time < deadline &&
                game.phase.Value == M1Phase.Watch && game.round.Value == round)
                yield return null;
            if (game.energy.Value < M1GameState.ScanCost || game.EchoCooldownRemaining > 0 || game.phase.Value != M1Phase.Watch || game.round.Value != round)
                throw new Exception("Radar did not become ready in the same Watch");
        }

        IEnumerator VerifyDetectorInput(string directory)
        {
            Active = true;
            SimulatedMouse = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // Only this standalone smoke owns local devices. Keep desktop clicks out of its screenshots.
            foreach (var device in InputSystem.devices.ToArray())
                if (device is Mouse or Keyboard) InputSystem.DisableDevice(device);
            Directory.CreateDirectory(directory);
            room.StartSolo();
            var g = room.State;
            yield return new WaitUntil(() => g.phase.Value == M1Phase.Count);
            room.view.Resume();
            g.SwitchSoloRole();
            RequestSoloTurn(g);
            g.energy.Value=M1GameState.EnergyCapacity;
            yield return new WaitUntil(() => g.phase.Value == M1Phase.Watch);
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return new WaitForSeconds(.2f);
            if (g.EchoCooldownRemaining != 0 || g.EchoSerial != 0 || g.RadarEquipped || room.view.RadarSelected)
                throw new Exception("Hunt did not open with a pistol and ready radar");
            var pressed = new MouseState().WithButton(MouseButton.Left);
            IEnumerator TapKey(Key key)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return null;
            }
            void CheckSlot(bool radar)
            {
                if (room.view.RadarSelected != radar || g.RadarEquipped != radar)
                    throw new Exception($"Wrong selected equipment, expected radar={radar}");
            }
            IEnumerator Scroll(int direction)
            {
                InputSystem.QueueStateEvent(mouse,new MouseState { scroll = Vector2.up * (direction * 120) });
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return null;
            }
            yield return TapKey(Key.Digit2); CheckSlot(true);
            yield return TapKey(Key.Digit1); CheckSlot(false);
            yield return TapKey(Key.Numpad2); CheckSlot(true);
            yield return TapKey(Key.Numpad1); CheckSlot(false);
            yield return Scroll(1); CheckSlot(true);
            yield return Scroll(-1); CheckSlot(false);
            yield return TapKey(Key.Digit2); CheckSlot(true);
            yield return TapKey(Key.Q);
            if (g.EchoSerial != 0 || g.shotSerial.Value != 0) throw new Exception("Q activated an item");
            int cycle = g.round.Value;
            // Equipment, range boundaries and bearings together exercise 29 scans in this one Watch.
            g.remaining.Value = 30f + 29 * M1GameState.ScanDuration;
            int runnerIndex = 1 - g.IndexOf(g.hunter.Value);
            var runner = g.seats[runnerIndex];
            var origin = g.seats[g.IndexOf(g.hunter.Value)].position;
            uint Bit(RadarRing ring, int sector = 0) => M1GameState.RadarContactBit(ring, sector);
            void PlaceRunner(Vector3 offset)
            {
                // Each range fixture starts with a fresh equipment budget.
                g.energy.Value = M1GameState.EnergyCapacity;
                runner.position = origin + offset;
                g.seats[runnerIndex] = runner;
            }
            IEnumerator PressRadar(uint expected)
            {
                yield return WaitForRadarReady(g);
                int serial = g.EchoSerial;
                CheckSlot(true);
                InputSystem.QueueStateEvent(mouse, pressed);
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                if (g.EchoSerial != serial+1 || g.RadarContacts != expected || g.round.Value != cycle)
                    throw new Exception($"Radar snapshot {g.RadarContacts:X} expected {expected:X} in round {cycle}");
            }
            PlaceRunner(new Vector3(-1.5f, 0, -32));
            yield return PressRadar(Bit(RadarRing.Outer,4));
            float pulseTime = Time.unscaledTime;
            if (g.EchoCooldownRemaining <= 0 || g.shotSerial.Value != 0)
                throw new Exception("Using the radar fired the pistol or skipped the cooldown");
            yield return new WaitUntil(() => Time.unscaledTime >= pulseTime + .2f);
            yield return Screenshot(directory, "RadarPulse");
            InputSystem.QueueStateEvent(mouse, pressed);
            yield return null;
            yield return null;
            if (g.EchoSerial != 1) throw new Exception("Cooldown accepted a second radar pulse");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitUntil(() => Time.unscaledTime >= pulseTime + 1.1f);
            yield return Screenshot(directory, "RadarOuter");
            float initialYaw = room.view.eye.transform.eulerAngles.y;
            float turnDeadline = Time.realtimeSinceStartup + 2;
            while (Mathf.Abs(Mathf.DeltaAngle(initialYaw, room.view.eye.transform.eulerAngles.y)) < 30f)
            {
                if (Time.realtimeSinceStartup > turnDeadline)
                    throw new Exception($"Mouse turn failed: initial={initialYaw}, final={room.view.eye.transform.eulerAngles.y}, current={Mouse.current == mouse}");
                mouse.MakeCurrent();
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(15f / room.Sensitivity, 0) });
                yield return null;
            }
            if (g.RadarContacts != Bit(RadarRing.Outer,4)) throw new Exception("A turn changed the radar snapshot");
            yield return Screenshot(directory, "RadarTurn");
            yield return WaitForRadarReady(g);
            InputSystem.QueueStateEvent(mouse,pressed);
            yield return null;
            yield return null;
            if (g.EchoSerial != 2) throw new Exception("Radar click did not start cooldown");
            yield return TapKey(Key.Digit1); CheckSlot(false);
            if (g.shotSerial.Value != 0 || g.EchoCooldownRemaining <= 0)
                throw new Exception("Switching with held radar trigger fired pistol or cleared cooldown");
            yield return TapKey(Key.Digit2); CheckSlot(true);
            if (g.EchoCooldownRemaining <= 0 || g.EchoSerial != 2)
                throw new Exception("Switching back refreshed the radar");
            yield return TapKey(Key.Digit1); CheckSlot(false);
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse,pressed);
            yield return new WaitForSeconds(1.25f);
            if (g.shotSerial.Value != 1) throw new Exception("Held pistol trigger fired multiple shots");
            yield return Screenshot(directory, "EquipmentHUD");
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return new WaitForSeconds(.1f);
            InputSystem.QueueStateEvent(mouse,pressed);
            yield return new WaitForSeconds(.1f);
            if (g.shotSerial.Value != 2) throw new Exception("Second trigger press did not fire");
            yield return WaitForRadarReady(g);
            yield return TapKey(Key.Digit2); CheckSlot(true);
            if (g.EchoSerial != 2 || g.shotSerial.Value != 2)
                throw new Exception("Switching from a held pistol trigger used the ready radar");
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
            yield return null;
            yield return PressRadar(Bit(RadarRing.Outer,4));

            IEnumerator CaptureContact(Vector3 offset, RadarRing ring, int sector, string name)
            {
                PlaceRunner(offset);
                yield return PressRadar(Bit(ring, sector));
                yield return new WaitForSecondsRealtime(1.1f);
                yield return Screenshot(directory, name);
            }
            yield return CaptureContact(new Vector3(4,0,-15), RadarRing.Middle,4,"RadarMiddle");
            yield return CaptureContact(new Vector3(-5,0,-5), RadarRing.Inner,5,"RadarInner");
            yield return CaptureContact(new Vector3(2,0,-2), RadarRing.Center,0,"RadarCenter");

            // Freeze practice-only seats to match a multiplayer Watch, then scan with the equipped radar.
            PlaceRunner(new Vector3(2,0,-27));
            int realSeats = g.seats.Count;
            void AddRunner(Vector3 offset, bool captured = false)
            {
                var extra = runner;
                extra.id = (ulong)(100 + g.seats.Count);
                extra.position = origin + offset;
                extra.locked = true;
                extra.captured = captured;
                extra.possessedProp = 0;
                g.seats.Add(extra);
            }
            AddRunner(new Vector3(8,0,9));         // Middle, northeast.
            AddRunner(new Vector3(7.8f,0,9.6f));  // Same sector and ring.
            AddRunner(new Vector3(-5.5f,0,1));    // Inner, west.
            AddRunner(new Vector3(-1.5f,0,-2));   // Center, no bearing.
            AddRunner(new Vector3(7,0,0), true);
            AddRunner(new Vector3(0,0,37));
            uint combined = Bit(RadarRing.Outer,4) | Bit(RadarRing.Middle,1) |
                Bit(RadarRing.Inner,6) | Bit(RadarRing.Center);
            yield return PressRadar(combined);
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Screenshot(directory, "RadarMultiple");
            while (g.seats.Count > realSeats) g.seats.RemoveAt(g.seats.Count - 1);
            // This street position previously let a wall cover the receiver face.
            int officerIndex = g.IndexOf(g.hunter.Value);
            var officer = g.seats[officerIndex];
            var home = officer.position;
            officer.position = new Vector3(0,0,8);
            g.seats[officerIndex] = officer;
            origin = officer.position;
            yield return CaptureContact(new Vector3(0,0,-24), RadarRing.Outer,4,"RadarByWall");
            officer.position = home;
            g.seats[officerIndex] = officer;
            origin = home;

            // Test all exact limits and both sides, using the same authority and cooldown as a normal request.
            Time.timeScale = 4;
            var samples = new (float distance, uint mask)[] {
                (4.99f, Bit(RadarRing.Center)), (5, Bit(RadarRing.Center)), (5.01f, Bit(RadarRing.Inner,4)),
                (9.99f, Bit(RadarRing.Inner,4)), (10, Bit(RadarRing.Inner,4)), (10.01f, Bit(RadarRing.Middle,4)),
                (19.99f, Bit(RadarRing.Middle,4)), (20, Bit(RadarRing.Outer,4)), (20.01f, Bit(RadarRing.Outer,4)),
                (35.99f, Bit(RadarRing.Outer,4)), (36, Bit(RadarRing.Outer,4)), (36.01f, 0)
            };
            IEnumerator CheckRadar(Vector3 offset, uint expected, float yaw)
            {
                yield return WaitForRadarReady(g);
                int prior = g.EchoSerial;
                origin = g.seats[g.IndexOf(g.hunter.Value)].position;
                PlaceRunner(offset);
                g.UseEchoRpc(g.match.Value, cycle, yaw);
                if (g.EchoSerial != prior + 1 || g.RadarContacts != expected ||
                    Mathf.Abs(g.EchoCooldownRemaining - M1GameState.ScanDuration) > .05f)
                    throw new Exception($"Radar at {offset} returned {g.RadarContacts:X} expected {expected:X}");
            }
            foreach (var sample in samples)
                yield return CheckRadar(Vector3.back * sample.distance, sample.mask, 172f);
            for (int sector = 0; sector < 8; sector++)
            {
                var offset = Quaternion.Euler(0, 45f * sector + 12f, 0) * Vector3.forward * 33f;
                yield return CheckRadar(offset, Bit(RadarRing.Outer,sector), 17f + sector * 63f);
            }
            yield return CheckRadar(Vector3.right * 4f, Bit(RadarRing.Center), 270f);
            Debug.Log("DETECTOR INPUT PASS: numeric and wheel slots, held trigger, cooldown, radar rings and pistol");
            Application.Quit(0);
        }

        IEnumerator VerifyDetectors(bool host)
        {
            Active = true;
            var connect = room.Connect(false,host);
            yield return new WaitUntil(() => connect.IsCompleted && room.State);
            var g = room.State;
            if (host)
            {
                yield return new WaitUntil(() => room.net.ConnectedClientsIds.Count == 2);
                g.Begin(1,1,true);
            }
            if (host)
            {
                yield return new WaitUntil(() => g.phase.Value == M1Phase.Count);
                if (g.energy.Value > 10) throw new Exception("New game energy should start empty");
            }
            if (!host)
            {
                yield return new WaitUntil(() => g.CanEndCount && g.CountElapsed >= 10);
                g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,0,true);
            }
            yield return new WaitUntil(() => g.phase.Value == M1Phase.Watch);
            Debug.Log($"Detector checks started, host={host}");
            if (host) g.remaining.Value += 15;
            int epoch = g.match.Value, cycle = g.round.Value, runner = g.IndexOf(0);
            void MoveRunner(Vector3 at)
            {
                var s = g.seats[runner];
                s.position = at;
                g.seats[runner] = s;
            }
            const int openingShots = 3;
            for (int n=1; n<=openingShots; n++)
            {
                float before = g.energy.Value;
                if (!host) g.ShootRpc(epoch,cycle,180,55);
                yield return new WaitUntil(() => g.shotSerial.Value == n);
                if (Mathf.Abs(before-g.energy.Value-M1GameState.ShotCost)>4) throw new Exception("Wrong shot energy cost");
                if (!host) g.ShootRpc(epoch,cycle,180,55);
                yield return new WaitForSecondsRealtime(.25f);
                if (g.shotSerial.Value != n) throw new Exception("Shot action overlap");
                yield return new WaitUntil(() => g.attackCooldown.Value <= 0);
            }
            if (!host) g.UseEchoRpc(epoch,cycle,0);
            yield return new WaitForSecondsRealtime(.25f);
            if (g.EchoCooldownRemaining > 0 || g.EchoSerial != 0)
                throw new Exception("A stowed radar activated");
            if (!host) g.EquipRpc(epoch,cycle,true);
            yield return new WaitUntil(() => g.RadarEquipped);
            if (host) g.EquipRpc(epoch,cycle,false);
            else g.ShootRpc(epoch,cycle,180,55);
            yield return new WaitForSecondsRealtime(.25f);
            if (!g.RadarEquipped || g.shotSerial.Value != openingShots)
                throw new Exception("A runner changed the hunter's slot or a stowed pistol fired");
            var nearby = M1GameState.Mark + new Vector3(2, 0, -35);
            var far = M1GameState.Mark + Vector3.back * 36.5f;
            for (int n = 1; n <= 2; n++)
            {
                var fixture = n == 1 ? far : nearby;
                if (host) MoveRunner(fixture);
                yield return new WaitUntil(() => Vector3.Distance(g.seats[runner].position, fixture) < .05f);
                yield return WaitForRadarReady(g);
                if (host) g.UseEchoRpc(epoch, cycle, 37f);
                else g.UseEchoRpc(epoch, cycle - 1, 37f);
                yield return new WaitForSecondsRealtime(.3f);
                if (g.EchoCooldownRemaining > 0 || g.EchoSerial != (host ? 0 : n - 1))
                    throw new Exception("Out-of-role or out-of-round echo was accepted");
                if (!host)
                {
                    yield return new WaitForSecondsRealtime(.25f);
                    g.UseEchoRpc(epoch, cycle, 37f);
                }
                yield return new WaitUntil(() => g.EchoCooldownRemaining > 0 && (host || g.EchoSerial == n));
                if (host && (g.EchoSerial != 0 || g.RadarContacts != 0))
                    throw new Exception("Runner received the hunter's radar contacts");
                uint expected = n == 2 ? M1GameState.RadarContactBit(RadarRing.Outer,4) : 0;
                if (!host && (g.RadarContacts != expected || g.EchoMatch != epoch || g.EchoRound != cycle))
                    throw new Exception("Incorrect private radar contacts");
                if (!host) g.UseEchoRpc(epoch, cycle, 0f);
                yield return new WaitForSecondsRealtime(.25f);
                if (g.EchoSerial != (host ? 0 : n)) throw new Exception("Duplicate echo accepted");
            }
            float beforeTurn = g.energy.Value;
            if (host) g.remaining.Value = .01f;
            yield return new WaitUntil(() => g.round.Value > cycle && g.phase.Value == M1Phase.Count);
            if (Mathf.Abs(g.energy.Value-beforeTurn)>8) throw new Exception("Round change reset energy");
            if (!host) g.UseEchoRpc(epoch, g.round.Value, 0f);
            yield return new WaitForSecondsRealtime(.25f);
            if (g.EchoCooldownRemaining > 0 || g.EchoSerial != (host ? 0 : 2))
                throw new Exception("Echo persisted into the next count or activated out of phase");
            if (!host) g.EquipRpc(epoch,g.round.Value,false);
            yield return new WaitUntil(() => !g.RadarEquipped);
            Debug.Log("DETECTORS PASS: magazine, private 36m miss/hit, repeat in one Watch, world heading and cooldown reset");
            if (host) yield return new WaitForSecondsRealtime(1);
            Application.Quit(0);
        }

        IEnumerator VerifyShotPhysics(bool host)
        {
            Active=true;
            var connect=room.Connect(false,host);
            yield return new WaitUntil(()=>connect.IsCompleted && room.State);
            var g=room.State;
            if (host)
            {
                yield return new WaitUntil(()=>room.net.ConnectedClientsIds.Count==2);
                g.Begin(1,1,true);
            }
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            var items=g.propPoses.Count;
            if (Enumerable.Range(0,items).Select(i=>g.PropTransform(i).GetComponent<MeshFilter>().sharedMesh).Distinct().Count()<20)
                throw new Exception("Missing street prop forms");
            var pools=StreetMaps.Pools(g.activeMap.Value);
            for (int i=0;i<items;i++)
            {
                var prop=g.PropTransform(i);
                var form=Enum.Parse<StreetForm>(prop.GetComponent<MeshFilter>().sharedMesh.name);
                if (prop.GetComponent<Rigidbody>().isKinematic!=(!host || pools.Scenery.Contains(form)))
                    throw new Exception($"Unexpected physics authority for {form}");
            }
            Debug.Log($"Physics registry ready ({items})");
            if (!host) { yield return new WaitUntil(()=>g.CanEndCount); g.ControlRpc(g.match.Value,g.round.Value,M1Phase.Count,Vector2.zero,0,true); }
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Watch);
            string[] names={"Parcel","GrainSack","WheelieBin","ProduceCrate"};
            for (int kind=0;kind<names.Length;kind++)
            {
                int index=Enumerable.Range(0,items).First(i=>g.PropTransform(i).GetComponent<MeshFilter>().sharedMesh.name==names[kind]);
                var t=g.PropTransform(index);
                var at=M1GameState.Mark + Vector3.back*(18-kind*3);
                if (host)
                {
                    var rb=t.GetComponent<Rigidbody>();
                    t.SetPositionAndRotation(at,Quaternion.identity);
                    Physics.SyncTransforms();
                    rb.WakeUp();
                }
                Debug.Log($"Setting up {names[kind]} index={index} at {at}");
                yield return new WaitUntil(()=>Vector3.Distance(t.position,at)<.05f);
                Debug.Log($"Target ready {t.position}");
                if (!host)
                {
                    yield return new WaitUntil(()=>g.attackCooldown.Value<=0 && g.energy.Value >= M1GameState.ShotCost);
                    Vector3 aim=t.GetComponent<BoxCollider>().bounds.center + Vector3.right*.1f -
                        (M1GameState.Mark+Vector3.up*1.62f);
                    var angles=Quaternion.LookRotation(aim).eulerAngles;
                    Debug.Log($"Aiming at {names[kind]} {angles}");
                    g.ShootRpc(g.match.Value,g.round.Value,angles.y,Mathf.DeltaAngle(0,angles.x));
                }
                yield return new WaitUntil(()=>g.shotSerial.Value==kind+1 && g.bullet.Value.stage==BulletStage.Flying);
                yield return new WaitUntil(()=>g.bullet.Value.stage!=BulletStage.Flying);
                Debug.Log($"Landed {g.bullet.Value.stage} on {g.bullet.Value.prop} at {g.bullet.Value.position}");
                if (g.bullet.Value.stage!=BulletStage.Prop || g.bullet.Value.prop!=index) throw new Exception("Wrong prop index on hit");
                yield return new WaitUntil(()=>Vector3.Distance(g.propPoses[index].position,at)>.12f
                    && Quaternion.Angle(g.propPoses[index].rotation,Quaternion.identity)>2);
                yield return new WaitForSecondsRealtime(.25f);
                Debug.Log("Projectile hit and rotated "+names[kind]+" id="+index);
            }
            Debug.Log($"PROJECTILE PASS {items} rigid props; four forms, flight, impact and replicated poses; host={host}");
            if (host) yield return new WaitForSecondsRealtime(1);
            Application.Quit(0);
        }

        IEnumerator VerifySeries(string[] args)
        {
            Active=true;
            bool host=args.Contains("-m1Host"), pending=args.Contains("-visitor");
            var connecting=room.Connect(false,host,lanPort:19779);
            yield return new WaitUntil(()=>connecting.IsCompleted && room.State && room.State.IsSpawned);
            var g=room.State;
            if (host)
            {
                yield return new WaitUntil(()=>g.roster.Count==3);
                g.RequestStart(0,1,StreetMap.ParcelStreet,3);
            }
            yield return new WaitUntil(()=>g.voteOpen.Value);
            if (!host) g.VoteRpc(g.ballot.Value,true);
            int previousTotal=0;
            for (int n=1;n<=3;n++)
            {
                yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count && g.match.Value==n);
                if (host)
                {
                    yield return new WaitForSecondsRealtime(.5f);
                    g.captureSerial.Value=2;
                    g.remaining.Value=.01f;
                }
                yield return new WaitUntil(()=>g.phase.Value==M1Phase.Result);
                if (g.Waiting || g.completedGames.Value!=n || g.SeriesFinished!=(n==3))
                    throw new Exception("Unexpected series phase");
                var mine=Enumerable.Range(0,g.scores.Count).Select(i=>g.scores[i]).First(s=>s.id==room.net.LocalClientId);
                if (mine.total!=previousTotal+mine.last) throw new Exception("Cumulative score lost");
                previousTotal=mine.total;
                int capture=Array.IndexOf(args,"-seriesShots");
                if (host && capture>=0 && capture+1<args.Length && n!=2)
                {
                    yield return new WaitForSecondsRealtime(.7f);
                    Directory.CreateDirectory(args[capture+1]);
                    yield return Screenshot(args[capture+1],n==1 ? "Round" : "Final");
                }
                if (n==3) break;
                if (host)
                {
                    g.OpenWaiting();
                    if (g.Waiting) throw new Exception("Intermission entered lobby");
                    g.RequestStart(0,1,StreetMap.Market,7);
                    if (g.proposedGames.Value!=3 || g.proposedMap.Value!=StreetMap.ParcelStreet)
                        throw new Exception("Series configuration changed during invitation");
                    if (n==1)
                    {
                        yield return new WaitUntil(()=>g.consents.Count==2);
                        g.KickUnconfirmed(room.net.ConnectedClientsIds.First(id=>!g.consents.Contains(id)));
                    }
                }
                else
                {
                    yield return new WaitUntil(()=>g.voteOpen.Value);
                    if (pending)
                    {
                        g.VoteRpc(g.ballot.Value,false);
                        yield return new WaitUntil(()=>!room.net.IsListening);
                        Debug.Log("SERIES PASS unconfirmed client removed");
                        Application.Quit(0); yield break;
                    }
                    g.VoteRpc(g.ballot.Value,true);
                }
            }
            if (g.seats.Count!=2 || previousTotal<=0) throw new Exception("Unexpected series standings");
            Debug.Log("SERIES PASS cumulative final, confirmed survivors="+g.seats.Count);
            yield return new WaitForSecondsRealtime(host ? 1f : .5f);
            Application.Quit(0);
        }

        IEnumerator VerifyWaiting(string[] args)
        {
            Active=true;
            bool host=args.Contains("-m1Host"), visitor=args.Contains("-visitor");
            var connecting=room.Connect(false,host,lanPort:19778);
            yield return new WaitUntil(()=>connecting.IsCompleted);
            yield return new WaitUntil(()=>room.State && room.State.IsSpawned);
            var g=room.State;
            if (host)
            {
                if (!g.Waiting) throw new Exception("LAN room creation did not enter the waiting lobby");
                g.RequestStart(0,1,StreetMap.Market,3);
                if (!g.Waiting || g.voteOpen.Value) throw new Exception("Solo host started a ballot");
                g.ExploreMapRpc(g.waitingSession.Value,StreetMap.Market);
                yield return new WaitUntil(()=>UnityEngine.SceneManagement.SceneManager.GetSceneByName("LanternMarket").isLoaded);
                var keyboard=InputSystem.AddDevice<Keyboard>();
                SimulatedMouse=true;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                yield return new WaitUntil(()=>g.explorers[g.ExplorerIndex(0)].feet.z>M1GameState.StartZ+1);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return null;
                SimulatedMouse=false;
                InputSystem.RemoveDevice(keyboard);
                Debug.Log("WAITING host alone in market");
                yield return new WaitUntil(()=>g.roster.Count==2 && g.explorers[g.ExplorerIndex(1)].map==StreetMap.ParcelStreet);
                g.RequestStart(0,1,StreetMap.Market,3);
                yield return new WaitUntil(()=>g.waitingNotice.Value==WaitingNotice.Declined);
                g.RequestStart(0,1,StreetMap.Market,3);
                Debug.Log("WAITING invite third");
                yield return new WaitUntil(()=>g.roster.Count==3 && !g.voteOpen.Value);
                g.RequestStart(0,1,StreetMap.Market,3);
                yield return new WaitUntil(()=>g.roster.Count==2 && !g.voteOpen.Value);
                if (g.waitingNotice.Value!=WaitingNotice.RosterChanged || g.match.Value!=0)
                    throw new Exception("Membership changed without invalidating the vote");
                g.RequestStart(0,1,StreetMap.Market,3);
            }
            else
            {
                yield return new WaitUntil(()=>g.Waiting && g.ExplorerIndex(room.net.LocalClientId)>=0 &&
                    UnityEngine.SceneManagement.SceneManager.GetSceneByName("LanternMarket").isLoaded);
                if (room.ExplorationMap!=StreetMap.Market) throw new Exception("Late join missed host's map");
                if (visitor)
                {
                    yield return new WaitUntil(()=>g.voteOpen.Value && g.ballot.Value==3);
                    var leaving=room.Leave();
                    yield return new WaitUntil(()=>leaving.IsCompleted && !room.net.ShutdownInProgress);
                    Debug.Log("WAITING PASS late arrival and departure");
                    Application.Quit(0);
                    yield break;
                }
                g.ExploreMapRpc(g.waitingSession.Value,StreetMap.ParcelStreet);
                yield return new WaitUntil(()=>g.voteOpen.Value && UnityEngine.SceneManagement.SceneManager.GetSceneByName("M1Road").isLoaded);
                g.VoteRpc(g.ballot.Value,false);
                yield return new WaitUntil(()=>g.voteOpen.Value && g.ballot.Value==4);
                g.VoteRpc(2,true);
                yield return new WaitForSecondsRealtime(.4f);
                if (!g.Waiting || !g.voteOpen.Value || g.consents.Count!=1) throw new Exception("Stale consent accepted");
                g.VoteRpc(g.ballot.Value,true);
            }
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            if (g.seats.Count!=2 || g.Waiting || g.match.Value!=1 || g.activeMap.Value!=StreetMap.Market)
                throw new Exception("Unexpected match after ballot");
            Debug.Log("WAITING PASS unanimous two-player match host="+host);
            if (host) yield return new WaitForSecondsRealtime(1);
            Application.Quit(0);
        }

        IEnumerator VerifyParty(string[] args)
        {
            Active = true;
            bool host = args.Contains("-m1Host");
            bool refused = args.Contains("-m1Refused");
            var task = room.Connect(false,host);
            yield return new WaitUntil(() => task.IsCompleted);
            if (refused)
            {
                yield return new WaitUntil(() => !room.net.IsListening);
                if (!room.Status.Contains("房间已满")) throw new Exception("Missing full-room rejection: "+room.Status);
                Debug.Log("PARTY PASS full-room rejection");
                Application.Quit(0);
                yield break;
            }
            yield return new WaitUntil(() => room.State && room.State.roster.Count==8);
            var game=room.State;
            ulong me=room.net.LocalClientId;
            if (host)
            {
                Debug.Log("PARTY full lobby");
                yield return new WaitForSecondsRealtime(6);
                game.Begin(1,6,false);
            }
            if (me==1) { yield return new WaitUntil(()=>game.CanEndCount); game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Count,Vector2.zero,0,true); }
            yield return new WaitUntil(() => game.phase.Value==M1Phase.Watch);
            if (host)
            {
                // Isolate the remote officer's line of sight for the adjudication check.
                int i = game.IndexOf(0);
                var target=game.seats[i];
                target.position=M1GameState.Mark+Vector3.back*4;
                game.seats[i]=target;
            }
            if (me==1)
            {
                yield return new WaitUntil(() => game.seats[game.IndexOf(0)].position.z>30);
                ShootAtRunner(game,game.IndexOf(0));
            }
            yield return new WaitUntil(() => game.seats[game.IndexOf(0)].captured);
            if (host)
            {
                yield return new WaitForSecondsRealtime(.3f);
                game.remaining.Value = .01f;
                yield return new WaitUntil(() => game.phase.Value == M1Phase.Count);
                int i=game.IndexOf(2);
                var runner=game.seats[i];
                runner.position=M1GameState.Mark+Vector3.back*.35f;
                game.seats[i]=runner;
            }
            yield return new WaitUntil(() => game.phase.Value==M1Phase.Result);
            if (!game.touchWin.Value || game.successor.Value!=2) throw new Exception("Remote touch result mismatch");
            if (me==2)
            {
                yield return new WaitForSecondsRealtime(.5f);
                var leave=room.Leave();
                yield return new WaitUntil(() => leave.IsCompleted);
                Debug.Log("PARTY PASS successor left");
                Application.Quit(0);
                yield break;
            }
            yield return new WaitUntil(() => game.successor.Value!=2);
            ulong replacement=game.successor.Value;
            if (replacement==0 || replacement==1 || replacement==ulong.MaxValue) throw new Exception("Invalid replacement");
            if (host)
            {
                yield return new WaitForSecondsRealtime(.6f);
                game.Begin(0,1,false);
            }
            yield return new WaitUntil(() => game.phase.Value==M1Phase.Count);
            if (game.hunter.Value!=replacement || game.seats.Count!=7) throw new Exception("Restart did not use replacement");
            if (me==7)
            {
                yield return new WaitForSecondsRealtime(.4f);
                var leave=room.Leave();
                yield return new WaitUntil(() => leave.IsCompleted);
                Debug.Log("PARTY PASS active player left");
                Application.Quit(0);
                yield break;
            }
            yield return new WaitUntil(() => game.phase.Value==M1Phase.Aborted);
            if (host)
            {
                yield return new WaitForSecondsRealtime(.6f);
                var leave=room.Leave();
                yield return new WaitUntil(() => leave.IsCompleted);
            }
            else
            {
                yield return new WaitUntil(() => !room.net.IsListening);
                if (!room.Status.Contains("连接已关闭")) throw new Exception("Missing host disconnect message");
            }
            Debug.Log("PARTY PASS remote shot, result, successor replacement, rematch, abort, host exit");
            Application.Quit(0);
        }

        IEnumerator VerifyDemo()
        {
            Active = true;
            room.StartSolo();
            var g = room.State;
            yield return new WaitUntil(() => g.phase.Value == M1Phase.Count);
            int ri = g.IndexOf(g.ControlledSeat);
            var runner = g.seats[ri];
            var crate = g.propPoses[0].position;
            runner.position = crate + Vector3.back * .85f;
            g.seats[ri] = runner;
            for (int i=0;i<16;i++)
            {
                g.ControlRpc(g.match.Value,g.round.Value,g.phase.Value,Vector2.up,0,false);
                yield return new WaitForFixedUpdate();
            }
            if (g.propPoses[0].position.z < crate.z+.25f) throw new Exception("Failed to push street parcel");
            g.ControlRpc(g.match.Value,g.round.Value,g.phase.Value,Vector2.zero,0,false,toggleLock:true);
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.layer = 8;
            cover.transform.position = M1GameState.Mark + new Vector3(0,.8f,-.28f);
            cover.transform.localScale = new Vector3(2,1.6f,.035f);
            runner=g.seats[ri];
            runner.position=M1GameState.Mark+Vector3.back*.48f;
            runner.locked=true;
            g.seats[ri]=runner;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            if (g.phase.Value != M1Phase.Count) throw new Exception("Touch through wall");
            cover.SetActive(false);
            yield return new WaitForFixedUpdate();
            if (!g.touchWin.Value || g.phase.Value!=M1Phase.Result || g.successor.Value!=runner.id)
                throw new Exception("Touch result or succession failed");
            Destroy(cover);
            g.BeginSolo();
            yield return new WaitUntil(() => g.phase.Value == M1Phase.Count);
            if (g.hunter.Value!=runner.id || Vector3.Distance(g.propPoses[0].position,crate)>.02f) throw new Exception("Rematch reset failed");
            ri=g.IndexOf(g.ControlledSeat);
            runner=g.seats[ri];
            void Advance() { if (g.phase.Value==M1Phase.Count) RequestSoloTurn(g); else g.remaining.Value=.01f; }
            g.energy.Value=200;
            g.round.Value=3;
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.seats[ri].form!=runner.form || !g.seats[ri].locked) throw new Exception("Early shuffle in round three");
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.seats[ri].form!=runner.form) throw new Exception("Early shuffle during observation");
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.phase.Value!=M1Phase.TurnAway || g.seats[ri].form!=runner.form) throw new Exception("Early shuffle before count");
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.phase.Value!=M1Phase.Count || g.round.Value!=4 || g.seats[ri].form!=runner.form)
                throw new Exception("Host changed on the fourth count");
            Advance();
            yield return new WaitForFixedUpdate();
            Advance();
            yield return new WaitForFixedUpdate();
            g.SwitchSoloRole();
            g.round.Value=6;
            // On the final tick the bullet is already within one step of its target.
            runner=g.seats[ri];
            runner.position=M1GameState.Mark + Vector3.back * 1.7f;
            g.seats[ri]=runner;
            g.remaining.Value=.01f;
            ShootAtRunner(g,ri);
            yield return new WaitForFixedUpdate();
            if (!g.seats[ri].captured || g.phase.Value!=M1Phase.TurnAway || g.TotalCount!=20)
                throw new Exception("Last shot must resolve before the chase ends, including in round six");
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.round.Value!=7 || g.phase.Value!=M1Phase.Count || g.TotalCount!=20)
                throw new Exception("Chase and transition time counted towards victory");
            RequestSoloTurn(g,5);
            yield return new WaitForFixedUpdate();
            if (g.phase.Value!=M1Phase.Turn || g.TotalCount!=25) throw new Exception("Early turn lost count time");
            // Bank 55 seconds, then cross the threshold during the next count.
            while (!(g.phase.Value==M1Phase.Count && g.round.Value==11))
            {
                Advance();
                yield return new WaitForFixedUpdate();
            }
            g.remaining.Value=.03f;
            yield return new WaitForFixedUpdate();
            if (g.phase.Value!=M1Phase.Count || g.TotalCount>=60) throw new Exception("Early cumulative victory");
            yield return new WaitForFixedUpdate();
            if (g.phase.Value!=M1Phase.Result || g.TotalCount!=60 || g.touchWin.Value || g.successor.Value!=runner.id)
                throw new Exception("Mid-count victory or succession failed");
            g.BeginSolo();
            yield return new WaitUntil(() => g.phase.Value==M1Phase.Count);
            if (g.TotalCount>=1) throw new Exception("Previous match count carried into rematch");
            ri=g.IndexOf(g.ControlledSeat);
            g.round.Value=3;
            Advance();
            yield return new WaitForFixedUpdate();
            Advance();
            yield return new WaitForFixedUpdate();
            g.SwitchSoloRole();
            g.energy.Value=100;
            ShootAtRunner(g,ri);
            yield return new WaitForFixedUpdate();
            yield return new WaitUntil(() => g.bullet.Value.stage!=BulletStage.Flying);
            var waiting=g.seats[ri];
            if (!waiting.captured || waiting.form==waiting.preview) throw new Exception("Capture preview failed");
            Advance();
            yield return new WaitForFixedUpdate();
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.seats[ri].captured || g.seats[ri].form!=waiting.preview) throw new Exception("Double shuffle on revival");
            Advance();
            yield return new WaitForFixedUpdate();
            Advance();
            yield return new WaitForFixedUpdate();
            runner=g.seats[ri];
            runner.position=M1GameState.Mark+Vector3.back*.40f;
            g.seats[ri]=runner;
            g.round.Value=6;
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.phase.Value!=M1Phase.TurnAway || g.touchWin.Value)
                throw new Exception("Inspection contact ended the game");
            Advance();
            yield return new WaitForFixedUpdate();
            if (g.touchWin.Value) throw new Exception("Officer teleport contact scored");
            runner=g.seats[ri]; runner.position=M1GameState.Mark+Vector3.back*3; g.seats[ri]=runner;
            yield return new WaitForFixedUpdate();
            runner.position=M1GameState.Mark+Vector3.back*.4f; g.seats[ri]=runner;
            yield return new WaitForFixedUpdate();
            if (!g.touchWin.Value || !g.SeriesFinished || g.scores[ri].last != 5)
                throw new Exception("Returning officer contact or final scoring failed");
            g.BeginSolo();
            yield return new WaitUntil(()=>g.phase.Value==M1Phase.Count);
            for (int i=0;i<20;i++)
            {
                g.remaining.Value=.01f;
                yield return new WaitForFixedUpdate();
            }
            if (g.TotalCount!=50 || g.phase.Value!=M1Phase.Count) throw new Exception("Full counts must bank ten seconds each");
            ri=g.IndexOf(g.ControlledSeat);
            runner=g.seats[ri];
            runner.position=M1GameState.Mark+Vector3.back*.40f;
            g.seats[ri]=runner;
            g.remaining.Value=.01f;
            yield return new WaitForFixedUpdate();
            if (!g.touchWin.Value || g.phase.Value!=M1Phase.Result || g.successor.Value!=runner.id)
                throw new Exception("Touch on the victory tick must win first");
            Debug.Log("COUNT GOAL PASS: round seven, partial counts, mid-count win at 60, chase exclusion, reset and touch priority");
            Debug.Log("DEMO PASS: push/reset, wall, touch, succession, shuffle, capture preview, revival, both results and tick priority");
            Application.Quit(0);
        }

        IEnumerator VerifyTutorial(bool startAsOfficer, string screenshotDirectory)
        {
            Active = true;
            if (screenshotDirectory != null)
            {
                Directory.CreateDirectory(screenshotDirectory);
                SimulatedMouse = true;
            }
            Time.timeScale = 3;
            bool hadRunnerLesson = M1GameState.RunnerLessonCompleted;
            room.StartTutorial(startAsOfficer);
            var game = room.State;
            float deadline = Time.realtimeSinceStartup + 95 + 2 * M1GameState.ScanDuration / Time.timeScale;
            IEnumerator Until(Func<bool> ready)
            {
                while (!ready())
                {
                    if (Time.realtimeSinceStartup > deadline)
                        throw new Exception($"Tutorial timed out at {game.Lesson}, {game.phase.Value}, player {Me().position}, melon {game.MelonPosition}");
                    yield return new WaitForFixedUpdate();
                }
            }
            M1Seat Me() => game.seats[game.IndexOf(game.ControlledSeat)];
            void Walk(Vector3 to)
            {
                var delta = to - Me().position;
                float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                game.ControlRpc(game.match.Value,game.round.Value,game.phase.Value,Vector2.up,yaw,false);
            }
            void ToggleLock() => game.ControlRpc(game.match.Value, game.round.Value, M1Phase.Count,
                Vector2.zero, 0, false, toggleLock: true);
            IEnumerator CaptureLessonView(string name)
            {
                // Let LateUpdate apply the new lesson camera and OnGUI draw its prompt.
                yield return null;
                yield return Screenshot(screenshotDirectory, name);
                CaptureView(room.view.eye, Path.Combine(screenshotDirectory, name + "-world.png"));
            }
            IEnumerator WalkTo(Vector3 point)
            {
                yield return Until(() =>
                {
                    if (Vector3.ProjectOnPlane(Me().position - point, Vector3.up).magnitude < .22f) return true;
                    Walk(point);
                    return false;
                });
                game.ControlRpc(game.match.Value, game.round.Value, game.phase.Value, Vector2.zero, 0, false);
            }
            yield return Until(() => game.phase.Value == M1Phase.Count);
            if (!startAsOfficer)
            {
                yield return new WaitForSeconds(1);
                if (game.CountElapsed != 0 || Me().form != (int)StreetForm.WickerBasket)
                    throw new Exception("Tutorial needs a basket and a stopped clock");
                game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Count,Vector2.zero,0,false,jump:true);
                yield return Until(() => game.Lesson == TutorialStep.Approach);
                yield return Until(() =>
                {
                    Walk(game.MelonPosition);
                    return game.Lesson == TutorialStep.Possess;
                });
                yield return Until(() =>
                {
                    var seat = Me();
                    var look = Quaternion.LookRotation(game.MelonPosition - (seat.position + Vector3.up * 1.3f));
                    if (!game.FindPossession(seat,look,out var target)) { Walk(game.MelonPosition); return false; }
                    game.PossessRpc(game.match.Value,game.round.Value,target.possessedProp,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));
                    return Me().Possessing;
                });
                yield return Until(() => game.Lesson == TutorialStep.Recharge);
                if (game.PossessionCooldownRemaining(Me()) <= 0) throw new Exception("Missing possession cooldown");
                if (Me().form != (int)StreetForm.Watermelon || game.shells.Count != 1 ||
                    game.shells[0].form != (int)StreetForm.WickerBasket)
                    throw new Exception("Possession must leave the original basket and put the player in the melon");
                if (screenshotDirectory != null) yield return CaptureLessonView("Recharge");
                yield return Until(() => game.Lesson == TutorialStep.Dash);
                if (game.PossessionCooldownRemaining(Me()) > 0) throw new Exception("Advanced before cooldown expired");
                var melonBody = game.PropTransform(Me().possessedProp - 1).GetComponent<Rigidbody>();
                game.ControlRpc(game.match.Value, game.round.Value, M1Phase.Count, Vector2.left, 0, false, dash: true);
                yield return new WaitForFixedUpdate();
                var heading = Vector3.ProjectOnPlane(melonBody.linearVelocity, Vector3.up).normalized;
                if (Vector3.Dot(heading, Vector3.left) < .8f || melonBody.linearVelocity.y <= 0)
                    throw new Exception("Tutorial melon did not launch into the air");

                // The live view derives its menu state from mouse capture each frame.
                room.view.enabled = false;
                try
                {
                    game.LessonPaused = true;
                    var pausedPosition = melonBody.position;
                    var pausedRotation = melonBody.rotation;
                    var pausedSeat = Me();
                    for (int frame = 0; frame < 12; frame++)
                    {
                        yield return new WaitForFixedUpdate();
                        if (Vector3.Distance(melonBody.position, pausedPosition) > .001f ||
                            Quaternion.Angle(melonBody.rotation, pausedRotation) > .05f ||
                            !Me().Equals(pausedSeat))
                            throw new Exception("Tutorial dash moved or rotated while the menu was open");
                    }
                    game.LessonPaused = false;
                    yield return new WaitForFixedUpdate();
                    if (Vector3.Dot(melonBody.position - pausedPosition, heading) < .04f)
                        throw new Exception("Tutorial dash did not resume along its original trajectory");
                }
                finally
                {
                    game.LessonPaused = false;
                    room.view.enabled = true;
                }
                Debug.Log("TUTORIAL DASH PASS: held airborne position and rotation through pause, resumed its trajectory");
                yield return Until(() => game.Lesson == TutorialStep.Recover);
                yield return Until(() =>
                {
                    game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Count,Vector2.zero,0,false,recover:true);
                    return game.Lesson == TutorialStep.LockHide;
                });
                yield return WalkTo(game.HidePosition + Vector3.back * 1.2f);
                ToggleLock();
                yield return Until(() => game.Lesson == TutorialStep.Hidden || game.phase.Value == M1Phase.Turn);
                float lockedAt=game.CountElapsed;
                var hidingSeat = Me();
                var droppedBasket = game.shells[0];
                yield return Until(() => game.phase.Value == M1Phase.Turn);
                if (game.TotalCount-lockedAt < 7.9f) throw new Exception("Turn followed lock too soon");
                yield return Until(() => game.Lesson == TutorialStep.Patrol);
                if (Vector3.Distance(Me().position,hidingSeat.position)>.02f) throw new Exception("Patrol moved the hidden runner");
                yield return Until(() => game.Lesson == TutorialStep.Reach && game.phase.Value == M1Phase.Count);
                if (game.round.Value != 2 || game.phase.Value != M1Phase.Count || Me().locked ||
                    Me().possessedProp != hidingSeat.possessedProp || Vector3.Distance(Me().position, hidingSeat.position) > .02f)
                    throw new Exception("Surviving the patrol did not return control of the hidden melon");

                // Let the real round transitions reach the loss condition, then retry from cover.
                yield return Until(() =>
                {
                    if (game.phase.Value == M1Phase.Result) return true;
                    game.remaining.Value = .01f;
                    return false;
                });
                if (game.touchWin.Value || M1GameState.RunnerLessonCompleted != hadRunnerLesson)
                    throw new Exception("Timing out marked the runner course as won");
                game.RetryTutorialReach();
                yield return Until(() => game.phase.Value == M1Phase.Count && game.Lesson == TutorialStep.Reach);
                if (Me().locked || !Me().Possessing || Me().form != hidingSeat.form ||
                    Vector3.Distance(Me().position, hidingSeat.position) > .05f || game.shells.Count != 1 ||
                    Vector3.Distance(game.shells[0].position, droppedBasket.position) > .05f)
                    throw new Exception("Reach retry did not restore the hidden melon and its original grey shell");
                yield return Until(() =>
                {
                    if (game.phase.Value==M1Phase.Count) Walk(M1GameState.Mark);
                    return game.phase.Value==M1Phase.Result;
                });
                if (!game.touchWin.Value || !M1GameState.TouchLessonCompleted || M1GameState.RunnerLessonCompleted!=hadRunnerLesson || game.successor.Value != Me().id)
                    throw new Exception("Touching the officer did not finish the runner lesson or hand over the role");
                if (screenshotDirectory != null) yield return Screenshot(screenshotDirectory, "RunnerResult");
                game.BeginAmbushLesson();
                yield return Until(() => game.Lesson == TutorialStep.Observe);
                void Strike(float yaw) => game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Watch,Vector2.zero,yaw,false,dash:true);
                if (!game.Observed(Me())) throw new Exception("Officer cannot see the practice runner");
                var readyAt=Me().dashReadyAt;
                Strike(0);
                if (game.Lesson!=TutorialStep.Blocked || Me().watchDashSpent || Me().dashReadyAt!=readyAt)
                    throw new Exception("Blocked strike consumed the attempt or started cooldown");
                yield return Until(() => game.Lesson == TutorialStep.Ambush);
                if (game.Observed(Me())) throw new Exception("Officer still sees the ambush lane");
                var checkpoint=Me().position;
                Strike(180);
                yield return Until(() => game.AmbushRetries==1);
                if (Me().watchDashSpent || Vector3.Distance(checkpoint,Me().position)>.01f)
                    throw new Exception("Miss did not restore the local ambush checkpoint");
                if (screenshotDirectory != null) yield return CaptureLessonView("Ambush");
                Strike(0);
                yield return Until(() => game.Lesson==TutorialStep.StrikeWon);
                if (game.phase.Value!=M1Phase.Result || !game.touchWin.Value || game.completedGames.Value!=1)
                    throw new Exception("Ambush did not finish as an independent match");
                if (!M1GameState.RunnerLessonCompleted) throw new Exception("Ambush did not complete runner course");
                game.BeginTutorialHunt();
            }
            else if (game.Lesson != TutorialStep.Count || game.ControlledSeat != game.hunter.Value ||
                game.shells.Count != 1)
                throw new Exception("Officer practice did not open on the hunter with a hidden host");
            yield return Until(() => game.CanEndCount);
            game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Count,Vector2.zero,0,true);
            yield return Until(() => game.Lesson == TutorialStep.Scan);
            var bot = game.seats[1-game.IndexOf(game.hunter.Value)];
            var host = game.PropTransform(bot.possessedProp-1);
            Vector3 aimAt = host.TransformPoint(host.GetComponent<BoxCollider>().center);
            int officerIndex = game.IndexOf(game.hunter.Value);
            var officer = Me();
            var outsideRange = officer;
            outsideRange.position = new Vector3(0, 0, M1GameState.StartZ);
            game.seats[officerIndex] = outsideRange;
            game.EquipRpc(game.match.Value, game.round.Value, true);
            game.UseEchoRpc(game.match.Value, game.round.Value, 180);
            yield return Until(() => game.EchoSerial > 0);
            if (game.EchoDetected || game.EchoCooldownRemaining <= 0 || game.Lesson != TutorialStep.Scan)
                throw new Exception("Tutorial miss skipped the normal cooldown");
            game.UseEchoRpc(game.match.Value, game.round.Value, 180);
            if (game.EchoSerial != 1) throw new Exception("Tutorial allowed an early retry");
            game.seats[officerIndex] = officer;
            yield return Until(() => game.EchoCooldownRemaining <= 0);
            game.UseEchoRpc(game.match.Value, game.round.Value, 180);
            yield return Until(() => game.Lesson == TutorialStep.Shoot);
            if (!game.EchoDetected || game.EchoSerial != 2 || game.EchoCooldownRemaining <= 0 ||
                (startAsOfficer && game.RadarContacts != M1GameState.RadarContactBit(RadarRing.Outer,0)))
                throw new Exception("Tutorial rescan failed to unlock shooting");
            if (startAsOfficer)
            {
                // Follow the market's paved lane around the tea, basket and fruit stalls.
                var lane = new[] {
                    new Vector2(2.1f,-2), new Vector2(-2.6f,3), new Vector2(-2.6f,8),
                    new Vector2(2.7f,15), new Vector2(2.7f,18), new Vector2(-2.8f,25),
                    new Vector2(-2.8f,28), new Vector2(0,32)
                };
                foreach (var p in lane) yield return WalkTo(new Vector3(p.x,0,p.y));
            }
            yield return WalkTo(new Vector3(4.4f,0,32));
            yield return Until(() => game.EchoCooldownRemaining <= 0);
            game.UseEchoRpc(game.match.Value, game.round.Value, 0);
            if (game.RadarContacts != M1GameState.RadarContactBit(RadarRing.Center))
                throw new Exception("Fruit stall failed to produce a central contact");
            Vector3 aim = default;
            var aisle = new[] { new Vector3(2.9f,0,32), new Vector3(2.9f,0,27.2f), new Vector3(4.2f,0,24.5f) };
            int waypoint = 0;
            yield return Until(() =>
            {
                aimAt = host.TransformPoint(host.GetComponent<BoxCollider>().center);
                var eye = Me().position + Vector3.up * 1.62f;
                var look = Quaternion.LookRotation(aimAt - eye);
                var muzzle = eye + look * new Vector3(.13f,-.08f,.55f);
                const int streetLayers = (1 << 8) | (1 << 0);
                if (Mathf.Abs(Mathf.DeltaAngle(0,look.eulerAngles.x)) <= 65 &&
                    !Physics.Linecast(eye,aimAt,streetLayers,QueryTriggerInteraction.Ignore) &&
                    !Physics.Linecast(muzzle,aimAt,streetLayers,QueryTriggerInteraction.Ignore))
                {
                    game.ControlRpc(game.match.Value,game.round.Value,M1Phase.Watch,Vector2.zero,0,false);
                    aim = look.eulerAngles;
                    return true;
                }
                if (waypoint < aisle.Length && Vector3.Distance(Me().position,aisle[waypoint]) < .22f) waypoint++;
                if (waypoint == aisle.Length) throw new Exception($"No view of tutorial host at {aimAt} from the fruit stall aisle");
                Walk(aisle[waypoint]);
                return false;
            });
            game.EquipRpc(game.match.Value,game.round.Value,false);
            game.ShootRpc(game.match.Value,game.round.Value,aim.y,Mathf.DeltaAngle(0,aim.x));
            yield return new WaitForSeconds(.15f);
            Debug.Log($"Tutorial shot from {Me().position} at {aimAt}: {game.bullet.Value.stage}, hit point {game.bullet.Value.position}");
            yield return Until(() => game.Lesson==TutorialStep.Defend && game.phase.Value==M1Phase.Count);
            if (game.seats[game.IndexOf(startAsOfficer ? 0UL : 1UL)].captured || game.captureSerial.Value != 1)
                throw new Exception("Capture did not carry its point through respawn");
            yield return Until(() => game.Lesson==TutorialStep.Complete);
            if (game.phase.Value!=M1Phase.Result || game.touchWin.Value || game.TotalCount<M1Rules.CountGoalSeconds)
                throw new Exception("Officer course ended without a normal timed victory");
            if (!M1GameState.OfficerLessonCompleted || (startAsOfficer && M1GameState.RunnerLessonCompleted != hadRunnerLesson))
                throw new Exception("Officer completion was not recorded independently of the runner lesson");
            game.PracticeAfterTutorial(StreetMap.ParcelStreet,3);
            yield return Until(() => game.phase.Value==M1Phase.Count);
            if (game.InTutorial || game.round.Value!=1 || game.completedGames.Value!=0 || game.shells.Count!=0 ||
                game.seriesLength.Value!=3 || game.activeMap.Value!=StreetMap.ParcelStreet)
                throw new Exception("Practice inherited tutorial state");
            game.SwitchSoloRole();
            if (game.ControlledSeat!=game.hunter.Value) throw new Exception("Practice role switch unavailable");
            Debug.Log(startAsOfficer ? "OFFICER TUTORIAL PASS: direct entry, echo retry, capture and fresh practice" :
                "TUTORIAL PASS: possession, possession cooldown, dash recovery, free hiding, patrol, checkpoint retry, touch, succession, radar and fresh practice");
            Application.Quit(0);
        }

        IEnumerator Solo()
        {
            // Accelerate simulated time only in the smoke run.
            Time.timeScale = 12;
            room.StartSolo();
            var game = room.State;
            float deadline = Time.realtimeSinceStartup + 100;
            while (game && game.phase.Value == M1Phase.Loading && Time.realtimeSinceStartup < deadline) yield return null;
            if (!game || !game.IsSolo || game.seats.Count != 2 || game.ControlledSeat == game.hunter.Value ||
                game.round.Value != 1 || game.phase.Value != M1Phase.Count)
                throw new InvalidOperationException("Solo failed to start with both seats ready");

            // Queue a real Tab key press and release through the same input path as the player.
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var runner = game.ControlledSeat;
            yield return PressTab(keyboard);
            if (game.ControlledSeat != game.hunter.Value) throw new InvalidOperationException("Tab did not select hunter");
            yield return PressTab(keyboard);
            if (game.ControlledSeat != runner) throw new InvalidOperationException("Tab did not release hunter");
            Active = true;
            game.ControlRpc(game.match.Value, 1, M1Phase.Count, Vector2.up, 0, false);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return PressTab(keyboard);
            var parked = game.seats[game.IndexOf(runner)].position;
            if (parked.z <= M1GameState.StartZ) throw new InvalidOperationException("Runner did not move");
            int turns = 0, watches = 0;
            while (game.phase.Value != M1Phase.Result && Time.realtimeSinceStartup < deadline)
            {
                if (game.seats[game.IndexOf(runner)].position != parked)
                    throw new InvalidOperationException("Runner kept moving after handoff");
                if (game.phase.Value == M1Phase.Count && game.CountElapsed >= 10) RequestSoloTurn(game);
                if (game.phase.Value == M1Phase.Turn && game.round.Value > turns)
                {
                    turns++;
                    yield return PressTab(keyboard);
                }
                if (game.phase.Value == M1Phase.Watch && game.round.Value > watches)
                {
                    watches++;
                    yield return PressTab(keyboard);
                }
                yield return null;
            }
            if (turns != 5 || watches != 5 || game.round.Value!=6 || game.TotalCount!=60 || game.phase.Value != M1Phase.Result)
                throw new InvalidOperationException("Solo must finish during the sixth count");
            game.BeginSolo();
            yield return null;
            while (game.phase.Value == M1Phase.Loading && Time.realtimeSinceStartup < deadline) yield return null;
            if (game.round.Value != 1 || game.phase.Value != M1Phase.Count || game.hunter.Value != runner ||
                game.seats[game.IndexOf(game.ControlledSeat)].position.z != M1GameState.StartZ)
                throw new InvalidOperationException("Solo restart did not reset both roles");
            InputSystem.RemoveDevice(keyboard);
            var leave = room.Leave();
            while ((!leave.IsCompleted || room.net.ShutdownInProgress) && Time.realtimeSinceStartup < deadline) yield return null;
            if (room.net.IsListening) throw new InvalidOperationException("Solo did not exit");
            Debug.Log("M1 solo validated Tab, movement, cumulative victory, restart and exit");
            Application.Quit(0);
        }

        static IEnumerator PressTab(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }
    }
}
