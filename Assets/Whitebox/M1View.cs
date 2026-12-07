using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HideAndSeek
{
    public sealed partial class M1View : MonoBehaviour
    {
        public M1Room room;
        public Camera eye;
        public Material hunterMaterial, runnerMaterial;
        public Material possessionHighlight;
        MeshFilter highlightMesh;
        public GameObject[] streetProps;
        public Mesh policeBody, policeHand, policeSidearm;
        public Material policeMaterial;
        GameObject hand;
        readonly List<GameObject> bodies = new();
        readonly List<int> bodyKinds = new();
        readonly Dictionary<ulong,double> lastDash = new();
        int lastMatch;
        M1Phase lastPhase;
        ulong lastSeat;
        Vector2 runnerLook, hunterLook;
        float yaw, pitch, nextSend;
        public int TargetForm { get; private set; } = -1;
        public float GoalBearing { get; private set; }
        int lastShotSerial, lastBeat = -1;
        Vector3 ghostPosition;
        bool flying;
        public bool WatchBodyView { get; private set; }
        AudioClip beat, alarm, turnCue, stepCue, shotCue;
        float nextPushCue;
        Vector3[] seenProps;
        public void Resume() => Cursor.lockState = CursorLockMode.Locked;

        static AudioClip Tone(string name, float hz, float seconds)
        {
            const int rate = 22050;
            var samples = new float[(int)(rate*seconds)];
            for (int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float envelope=Mathf.Sin(Mathf.PI*i/samples.Length)*Mathf.Exp(-4*t/seconds);
                samples[i]=Mathf.Sin(2*Mathf.PI*hz*t + 2*Mathf.Sin(t*37))*envelope;
            }
            var clip=AudioClip.Create(name,samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        void Awake()
        {
            beat=Tone("Count",520,.09f);
            alarm=Tone("Alarm bell",1080,.19f);
            turnCue=Tone("Turn",820,.24f);
            stepCue=Tone("Movement",145,.22f);
            shotCue=Tone("Tag",225,.12f);
            echoSendCue=EchoSound("Outgoing sweep",280,1220,.27f);
            echoHitCue=EchoSound("Radar ring return",1190,1010,.14f);
            echoMissCue=EchoSound("Empty return",360,215,.16f);
        }

        void Sound(AudioClip clip, Vector3 position, bool spatial, float pan = 0)
        {
            var source=new GameObject("Street sound").AddComponent<AudioSource>();
            source.transform.position=position;
            source.spatialBlend=spatial ? 1 : 0;
            source.panStereo=pan;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.maxDistance=45;
            source.clip=clip;
            source.Play();
            Destroy(source.gameObject,clip.length+.1f);
        }
        float fireFeedbackUntil;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;

        GameObject PolicePart(Mesh mesh)
        {
            var obj = new GameObject(mesh.name);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = policeMaterial;
            return obj;
        }

        void LateUpdate()
        {
            TargetForm = -1;
            var game = room.State;
            if (game && game.IsSpawned && game.Waiting)
            {
                ExploreWaiting(game);
                return;
            }
            if (exploring) EndExploration();
            if (!game || !game.IsSpawned || game.phase.Value is not (M1Phase.Count or M1Phase.Turn or M1Phase.Watch or M1Phase.TurnAway))
            {
                HighlightProp(null);
                ClearShotEffects();
                ClearGear();
                foreach (var body in bodies) body.SetActive(false);
                if (hand) hand.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                eye.transform.SetPositionAndRotation(new Vector3(2.9f, 2.5f, -13), Quaternion.Euler(7, -14, 0));
                flying = false;
                lastPhase = M1Phase.Lobby;
                return;
            }
            var keyboard = Keyboard.current;
            if (game.IsSolo && Captured && Application.isFocused && keyboard?.tabKey.wasPressedThisFrame == true)
                game.SwitchSoloRole();
            ulong controlled = game.ControlledSeat;
            int local = game.IndexOf(controlled);
            if (local < 0) { HighlightProp(null); return; }
            var phase = game.phase.Value;
            bool hunter = game.hunter.Value == controlled;
            bool locked = hunter && phase != M1Phase.Watch;
            var me = game.seats[local];
            bool newMatch = lastMatch != game.match.Value || lastPhase == M1Phase.Lobby;
            if (newMatch)
            {
                seenProps = null;
                lastDash.Clear();
                lastShotSerial = game.shotSerial.Value;
                ClearShotEffects();
                ClearGear();
                fireFeedbackUntil = 0;
                runnerLook = game.InTutorial ? new Vector2(20, 10) : new Vector2(0, 12);
            }
            bool resetGhost = newMatch || lastSeat != controlled;
            bool transition = M1GameState.IsTransition(phase);
            bool startFruitPatrol = game.InTutorial && !hunter && game.round.Value == 1 &&
                phase == M1Phase.Watch && lastPhase != phase;
            if (transition && lastPhase != phase) Sound(turnCue,eye.transform.position,false);
            int beatIndex = Mathf.CeilToInt(game.remaining.Value);
            if (!transition && beatIndex > 0 && (phase != lastPhase || lastBeat != beatIndex))
            {
                if (beatIndex <= 5) Sound(alarm,eye.transform.position,false);
                else if (phase == M1Phase.Count) Sound(beat,eye.transform.position,false);
            }
            lastBeat = beatIndex;
            if (!transition && (newMatch || phase != lastPhase))
                hunterLook = phase == M1Phase.Watch && game.InTutorial ? new Vector2(game.DirectOfficerPractice ? 38 : 205, 9) :
                    new Vector2(phase == M1Phase.Watch ? 180 : 0, 0);
            if (newMatch || phase != lastPhase || lastSeat != controlled)
            {
                if (game.IsSolo)
                {
                    var look = hunter ? hunterLook : runnerLook;
                    if (startFruitPatrol)
                    {
                        var subject = game.Lesson == TutorialStep.Observe ? M1GameState.Mark + Vector3.back : me.position;
                        ghostPosition = subject + new Vector3(-3.5f,2.3f,-2.5f);
                        var angles = Quaternion.LookRotation(subject + Vector3.up*.7f - ghostPosition).eulerAngles;
                        look = new Vector2(angles.y, Mathf.DeltaAngle(0, angles.x));
                    }
                    else if (game.InTutorial && !hunter && game.round.Value == 2 && phase == M1Phase.Count)
                    {
                        var toOfficer = M1GameState.Mark - me.position;
                        look = new Vector2(Mathf.Atan2(toOfficer.x, toOfficer.z) * Mathf.Rad2Deg, 10);
                    }
                    yaw = look.x;
                    pitch = look.y;
                }
                else if (!transition && (hunter || newMatch)) { yaw = me.yaw; pitch = hunter ? 0 : 12; }
                if (lastPhase == M1Phase.Lobby && Application.isFocused) Cursor.lockState = CursorLockMode.Locked;
                lastMatch = game.match.Value;
                lastPhase = phase;
                lastSeat = controlled;
                nextSend = 0;
            }
            var mouse = Mouse.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true) Cursor.lockState = CursorLockMode.None;
            Cursor.visible = !Captured;
            if (game.InTutorial) game.LessonPaused = !Captured && !M1Smoke.SimulatedMouse && !M1Smoke.Active;
            bool input = !transition && keyboard != null &&
                ((Application.isFocused && Captured) || M1Smoke.SimulatedMouse);
            bool captured = me.captured;
            bool watchRunner = phase == M1Phase.Watch && !hunter && !captured;
            bool toggle = input && !hunter && !captured && keyboard.fKey.wasPressedThisFrame;
            if (!watchRunner || resetGhost) WatchBodyView = false;
            if (watchRunner && toggle)
            {
                WatchBodyView = !WatchBodyView;
                if (WatchBodyView) yaw = me.yaw;
            }
            if (input && !locked && mouse != null)
            {
                var pointer = mouse.delta.ReadValue();
                yaw += pointer.x * room.Sensitivity;
                pitch = Mathf.Clamp(pitch - pointer.y * room.Sensitivity, -65, hunter ? 65 : 70);
            }
            if (locked && !transition) { yaw = 0; pitch = 0; }
            if (game.IsSolo)
            {
                if (hunter) hunterLook = new Vector2(yaw, pitch);
                else runnerLook = new Vector2(yaw, pitch);
            }
            bool endCount = input && hunter && game.CanEndCount && keyboard.spaceKey.wasPressedThisFrame;
            bool jump = input && !locked && keyboard.spaceKey.wasPressedThisFrame;
            bool canDash = input && !hunter && !captured && ((phase == M1Phase.Count && !me.locked) || (watchRunner && WatchBodyView));
            bool dash = canDash && keyboard.leftShiftKey.wasPressedThisFrame;
            bool recover = canDash && !watchRunner && keyboard.rKey.wasPressedThisFrame;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            Transform highlight = null;
            if (!hunter && (Captured || M1Smoke.SimulatedMouse) && game.FindPossession(me, rotation, out var target))
            {
                TargetForm = target.form;
                if (game.PossessionCooldownRemaining(me) <= 0)
                {
                    if (input && keyboard.eKey.wasPressedThisFrame)
                        game.PossessRpc(game.match.Value, game.round.Value, target.possessedProp, yaw, pitch);
                    else
                        highlight = game.PropTransform(target.possessedProp - 1);
                }
            }
            HighlightProp(highlight);
            var toGoal = M1GameState.Mark - me.position;
            GoalBearing = Mathf.DeltaAngle(yaw, Mathf.Atan2(toGoal.x, toGoal.z) * Mathf.Rad2Deg);
            if (!transition && !M1Smoke.Active && (Time.unscaledTime >= nextSend || endCount || jump || dash || recover || toggle))
            {
                var move = input ? new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)) : Vector2.zero;
                game.ControlRpc(game.match.Value, game.round.Value, phase, move, yaw, endCount, jump, toggle && !watchRunner, dash, recover,
                    hunter && input && keyboard.leftShiftKey.isPressed);
                nextSend = Time.unscaledTime + .08f;
            }

            for (int i = 0; i < game.seats.Count; i++)
            {
                var seat = game.seats[i];
                if (lastDash.TryGetValue(seat.id, out double previous) && seat.dashReadyAt > previous)
                    Sound(stepCue, seat.position, true);
                lastDash[seat.id] = seat.dashReadyAt;
                if (i == bodies.Count)
                {
                    bodies.Add(null);
                    bodyKinds.Add(int.MinValue);
                }
                bool isHunter = seat.id == game.hunter.Value;
                int kind = isHunter || streetProps == null || streetProps.Length == 0
                    ? -1 : seat.form;
                if (bodyKinds[i] != kind)
                {
                    if (bodies[i])
                    {
                        bodies[i].SetActive(false);
                        Destroy(bodies[i]);
                    }
                    GameObject body;
                    if (isHunter && policeBody) body = PolicePart(policeBody);
                    else if (kind >= 0) body = Instantiate(streetProps[kind]);
                    else
                    {
                        body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        body.GetComponent<Renderer>().sharedMaterial = isHunter ? hunterMaterial : runnerMaterial;
                        body.transform.localScale = new Vector3(.7f,.85f,.65f);
                    }
                    if (body.TryGetComponent<Collider>(out var collider)) collider.enabled = false;
                    bodies[i] = body;
                    bodyKinds[i] = kind;
                }
                var obj = bodies[i];
                obj.SetActive(!seat.Possessing && !seat.captured && (i != local || !hunter));
                obj.transform.SetPositionAndRotation(game.ModelOrigin(seat) + Vector3.up * (kind < 0 && !policeBody ? .85f : 0),
                    M1GameState.Rotation(seat));
            }
            for (int i = game.seats.Count; i < bodies.Count; i++) bodies[i].SetActive(false);
            var cameraPosition = hunter ? me.position + Vector3.up * 1.62f : game.RunnerCamera(me,rotation);
            bool freeLook = !hunter && (captured || (watchRunner ? !WatchBodyView : me.locked));
            if (freeLook)
            {
                if ((!flying || resetGhost) && !startFruitPatrol) ghostPosition = cameraPosition;
                if (input)
                {
                    var move = new Vector3((keyboard.dKey.isPressed?1:0)-(keyboard.aKey.isPressed?1:0),
                        0,(keyboard.wKey.isPressed?1:0)-(keyboard.sKey.isPressed?1:0));
                    move = rotation * move + Vector3.up*((keyboard.spaceKey.isPressed?1:0)-(keyboard.shiftKey.isPressed?1:0));
                    ghostPosition += Vector3.ClampMagnitude(move,1)*8*Time.unscaledDeltaTime;
                    float limit = game.WalkLimit + .5f;
                    ghostPosition = new Vector3(Mathf.Clamp(ghostPosition.x,-limit,limit),
                        Mathf.Clamp(ghostPosition.y,game.LowestFloor+.15f,8),Mathf.Clamp(ghostPosition.z,1-M1GameState.StreetHalfLength,M1GameState.StreetHalfLength-1));
                }
            }
            flying = freeLook;
            eye.transform.SetPositionAndRotation(flying ? ghostPosition : cameraPosition, rotation);
            int count = game.propPoses.Count;
            if (seenProps == null || seenProps.Length != count)
            {
                seenProps = new Vector3[count];
                for (int i=0;i<count;i++) seenProps[i]=game.propPoses[i].position;
            }
            for (int i=0;i<count;i++)
            {
                if (Time.unscaledTime < nextPushCue || (seenProps[i]-game.propPoses[i].position).sqrMagnitude < .04f) continue;
                Sound(stepCue,game.propPoses[i].position,true);
                seenProps[i]=game.propPoses[i].position;
                nextPushCue=Time.unscaledTime+.25f;
            }
            if (hunter && !hand && policeHand)
            {
                hand = PolicePart(policeHand);
                hand.transform.SetParent(eye.transform,false);
                hand.transform.localPosition = new Vector3(.15f,-.095f,.39f);
                hand.transform.localRotation = Quaternion.Euler(-5,-10,0);
                hand.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            UpdateGear(game,hunter,input,keyboard,mouse);
            UpdateShotEffects(game);

        }

        void HighlightProp(Transform prop)
        {
            if (!prop)
            {
                if (highlightMesh && highlightMesh.gameObject.activeSelf)
                {
                    highlightMesh.gameObject.SetActive(false);
                    highlightMesh.transform.SetParent(transform,false);
                }
                return;
            }
            if (!highlightMesh)
            {
                var overlay = new GameObject("附身目标高亮");
                highlightMesh = overlay.AddComponent<MeshFilter>();
                var renderer = overlay.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = possessionHighlight;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            if (highlightMesh.transform.parent == prop) return;
            highlightMesh.sharedMesh = prop.GetComponent<MeshFilter>().sharedMesh;
            highlightMesh.gameObject.layer = prop.gameObject.layer;
            highlightMesh.transform.SetParent(prop,false);
            highlightMesh.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            HighlightProp(null);
            HideRadio();
            StopEcho();
        }

        public bool Firing => Time.unscaledTime < fireFeedbackUntil;
    }
}
