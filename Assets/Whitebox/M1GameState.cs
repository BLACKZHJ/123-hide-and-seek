using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using UnityEngine;

namespace HideAndSeek
{
    public enum M1Phase : byte { Lobby, Loading, Count, Turn, Watch, Result, Aborted, TurnAway }

    public struct M1Seat : INetworkSerializable, IEquatable<M1Seat>
    {
        public ulong id;
        public Vector3 position;
        public float yaw;
        // Zero is unoccupied; positive values point to the registered street prop.
        public int possessedProp;
        public bool Possessing => possessedProp > 0;
        public Quaternion pose;
        public bool ready;
        public bool locked;
        public bool captured;
        public int form, preview;
        public float possessReadyAtCount, possessCooldownDuration;
        public double dashReadyAt;
        public bool watchDashSpent;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref id);
            s.SerializeValue(ref position);
            s.SerializeValue(ref yaw);
            s.SerializeValue(ref possessedProp);
            s.SerializeValue(ref pose);
            s.SerializeValue(ref ready);
            s.SerializeValue(ref locked);
            s.SerializeValue(ref captured);
            s.SerializeValue(ref form);
            s.SerializeValue(ref preview);
            s.SerializeValue(ref possessReadyAtCount);
            s.SerializeValue(ref possessCooldownDuration);
            s.SerializeValue(ref dashReadyAt);
            s.SerializeValue(ref watchDashSpent);
        }

        public bool Equals(M1Seat other) => id == other.id && position.Equals(other.position)
            && possessedProp == other.possessedProp && pose.Equals(other.pose) && yaw.Equals(other.yaw) && ready == other.ready && locked == other.locked
            && captured == other.captured && form == other.form && preview == other.preview
            && possessCooldownDuration == other.possessCooldownDuration && possessReadyAtCount == other.possessReadyAtCount && dashReadyAt == other.dashReadyAt
            && watchDashSpent == other.watchDashSpent;
    }

    public sealed partial class M1GameState : NetworkBehaviour
    {
        public M1Rules rules;
        public readonly NetworkVariable<M1Phase> phase = new();
        public readonly NetworkVariable<StreetMap> activeMap = new(StreetMap.ParcelStreet);
        public readonly NetworkVariable<StreetMap> lobbyMap = new(StreetMap.Random);
        public float WalkLimit => activeMap.Value == StreetMap.Market ? 17.9f : 14.7f;
        public float LowestFloor => activeMap.Value == StreetMap.Market ? -1.4f : 0f;
        public readonly NetworkVariable<int> match = new(), round = new();
        public readonly NetworkVariable<ulong> hunter = new();
        public readonly NetworkVariable<float> remaining = new();
        readonly NetworkVariable<float> bankedCount = new();
        public float TotalCount => Mathf.Min(M1Rules.CountGoalSeconds,
            bankedCount.Value + (phase.Value == M1Phase.Count ? CountElapsed : 0));
        public float PossessionCooldownRemaining(M1Seat seat) => Mathf.Max(0, seat.possessReadyAtCount - TotalCount);
        public readonly NetworkVariable<float> attackCooldown = new();
        public readonly NetworkVariable<int> shotSerial = new();
        public readonly NetworkVariable<int> captureSerial = new();
        public readonly NetworkVariable<ulong> lastShotTarget = new(ulong.MaxValue);
        public NetworkList<M1Seat> seats;
        public NetworkList<ulong> roster;
        void Joined(ulong id)
        {
            if (roster.Contains(id)) return;
            roster.Add(id);
            if (!Intermission) CancelVote(WaitingNotice.RosterChanged);
            if (Waiting) AddExplorer(id);
        }
        public readonly NetworkVariable<bool> touchWin = new();
        public readonly NetworkVariable<ulong> successor = new(ulong.MaxValue);
        public readonly NetworkVariable<StreetBullet> bullet = new();
        Vector2? queuedAim;
        readonly Dictionary<ulong, (Vector2 move, float yaw, double at)> inputs = new();
        sealed class Motion
        {
            public float rise;
            public bool mounted;
            public Rigidbody dashBody;
            public bool canRecoverDash;
            public int originalLayer;
            public bool sprint;
            public double strikeUntil;
            public Vector3 strikeDirection;
        }
        readonly Dictionary<ulong, Motion> motion = new();
        bool endCountRequested;
        float watchDuration;
        public float CountElapsed => Mathf.Max(0, M1Rules.CountGoalSeconds - bankedCount.Value - remaining.Value);
        public bool CanEndCount => phase.Value == M1Phase.Count && CountElapsed >= M1Rules.MinCountSeconds;
        const ulong SoloRunner = 0, SoloHunter = 1;
        public bool IsSolo => IsSpawned && NetworkManager.NetworkConfig.NetworkTransport is SinglePlayerTransport;
        ulong soloControlled;
        public ulong ControlledSeat => IsSolo ? soloControlled : NetworkManager.LocalClientId;
        public const float StartZ = -36;
        public const float StreetHalfLength = 54;
        public static bool IsTransition(M1Phase phase) => phase is M1Phase.Turn or M1Phase.TurnAway;
        public static readonly Vector3 Mark = new(0, 0, 36);
        const float ShotOriginHeight = 1.62f;
        const float ShotMaxDistance = 90f;

        void Awake()
        {
            seats = new NetworkList<M1Seat>();
            propPoses = new NetworkList<StreetPose>();
            roster = new NetworkList<ulong>();
            explorers = new NetworkList<WaitingExplorer>();
            consents = new NetworkList<ulong>();
            shells = new NetworkList<M1Seat>();
            scores = new NetworkList<StreetScore>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            foreach (var id in NetworkManager.ConnectedClientsIds) Joined(id);
            NetworkManager.OnClientConnectedCallback += Joined;
            NetworkManager.OnClientDisconnectCallback += Disconnected;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) StopAllDashes();
            ResetProps(false);
            if (!IsServer) return;
            NetworkManager.OnClientConnectedCallback -= Joined;
            NetworkManager.OnClientDisconnectCallback -= Disconnected;
        }

        void Disconnected(ulong id)
        {
            roster.Remove(id);
            if (Intermission) consents.Remove(id);
            else CancelVote(WaitingNotice.RosterChanged);
            int explorer = ExplorerIndex(id);
            if (explorer >= 0) explorers.RemoveAt(explorer);
            if (phase.Value == M1Phase.Result && successor.Value == id)
                successor.Value = SelectSuccessor(id);
            if (IndexOf(id) >= 0 && phase.Value is M1Phase.Loading or M1Phase.Count or M1Phase.Turn or M1Phase.Watch or M1Phase.TurnAway)
                SetPhase(M1Phase.Aborted, 0);
        }

        public int IndexOf(ulong id)
        {
            for (int i = 0; i < seats.Count; i++) if (seats[i].id == id) return i;
            return -1;
        }

        public void Begin(ulong chosen, int fromRound, bool twoPlayerTest, StreetMap choice = StreetMap.ParcelStreet, int gamesPerSeries = 3)
        {
            OpenWaiting();
            RequestStart(chosen, fromRound, choice, gamesPerSeries);
        }

        public void BeginSolo(StreetMap choice = StreetMap.ParcelStreet, int gamesPerSeries = 3)
        {
            if (!IsSolo || phase.Value is not (M1Phase.Lobby or M1Phase.Result)) return;
            ulong chosen = phase.Value == M1Phase.Result ? successor.Value : SoloHunter;
            soloControlled = chosen == SoloHunter ? SoloRunner : SoloHunter;
            BeginMatch(new[] { SoloRunner, SoloHunter }, chosen, 1, choice, MatchLength(gamesPerSeries));
        }

        void BeginMatch(ulong[] ids, ulong chosen, int fromRound, StreetMap choice, int gamesPerSeries)
        {
            activeMap.Value = StreetMaps.Draw(choice);
            StartSeriesGame(ids, gamesPerSeries);
            StopAllDashes();
            shells.Clear();
            seats.Clear();
            motion.Clear();
            successor.Value = ulong.MaxValue;
            touchWin.Value = false;
            bankedCount.Value = 0;
            shotSerial.Value = captureSerial.Value = 0;
            lastShotTarget.Value = ulong.MaxValue;
            attackCooldown.Value = 0;
            energy.Value = 0;
            radarEquipped.Value = false;
            queuedAim = null;
            int runner = 0;
            foreach (var id in ids)
            {
                var spawn = id == chosen ? Mark : new Vector3((runner++ - (ids.Length - 2) * .5f) * 1.3f, 0, StartZ);
                motion[id] = new Motion();
                seats.Add(new M1Seat { id = id, position = spawn, pose = Quaternion.identity });
            }
            hunter.Value = chosen;
            round.Value = Mathf.Clamp(fromRound, 1, M1Rules.MaxStartingRound);
            match.Value++;
            SetPhase(M1Phase.Loading, 0);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReadyRpc(int epoch, RpcParams rpc = default)
        {
            if (match.Value != epoch || phase.Value != M1Phase.Loading) return;
            if (IsSolo)
            {
                // Both local seats share the one scene load.
                MarkReady(SoloRunner);
                MarkReady(SoloHunter);
            }
            else MarkReady(rpc.Receive.SenderClientId);
        }

        void MarkReady(ulong id)
        {
            int i = IndexOf(id);
            if (i < 0 || seats[i].ready) return;
            var seat = seats[i];
            seat.ready = true;
            seats[i] = seat;
            Debug.Log($"M1 ready match={match.Value} id={seat.id}");
            foreach (var member in seats) if (!member.ready) return;
            Count();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ControlRpc(int epoch, int cycle, M1Phase stage, Vector2 move, float yaw, bool endCount,
            bool jump = false, bool toggleLock = false, bool dash = false, bool recover = false,
            bool sprint = false, RpcParams rpc = default)
        {
            if (InTutorial && LessonPaused) return;
            var id = IsSolo ? soloControlled : rpc.Receive.SenderClientId;
            if (epoch != match.Value || cycle != round.Value || stage != phase.Value || IndexOf(id) < 0) return;
            if (!float.IsFinite(move.x) || !float.IsFinite(move.y) || !float.IsFinite(yaw)) return;
            if (stage == M1Phase.Count && id == hunter.Value)
            {
                if (endCount && CanEndCount) endCountRequested = true;
                return;
            }
            if (stage is not (M1Phase.Count or M1Phase.Watch)) return;
            int index = IndexOf(id);
            var seat = seats[index];
            var motor = motion[id];
            bool runner = id != hunter.Value;
            if (seat.captured) return;
            bool watching = stage == M1Phase.Watch;
            motor.sprint = !runner && sprint;
            if (runner && (watching || !seat.locked))
            {
                bool allowed = NetworkManager.ServerTime.Time >= seat.dashReadyAt &&
                    (!watching || (!seat.watchDashSpent && !Observed(seat)));
                if (watching && InTutorial && dash && Lesson != TutorialStep.Ambush)
                {
                    if (Lesson == TutorialStep.Observe && Observed(seat))
                    {
                        drillTime = 0;
                        Lesson = TutorialStep.Blocked;
                    }
                    return;
                }
                if (dash && allowed)
                {
                    LaunchDash(seat, move, yaw);
                    seat.dashReadyAt = NetworkManager.ServerTime.Time + DashCooldown;
                    seat.watchDashSpent = watching;
                }
                if (!seat.Equals(seats[index])) seats[index] = seat;
                if (watching || dash) return;
            }
            if (runner && toggleLock)
            {
                StopDash(ref seat);
                seat.locked = !seat.locked;
                motor.rise = 0;
                inputs.Remove(id);
                seats[index] = seat;
            }
            if (seat.locked) return;
            inputs[id] = (Vector2.ClampMagnitude(move, 1), Mathf.Repeat(yaw, 360), Time.unscaledTimeAsDouble);
            if (runner && recover && motor.canRecoverDash)
            {
                RecoverDash(ref seat, yaw);
                seats[index] = seat;
                return;
            }
            if (motor.dashBody)
            {
                if (!jump || !motor.dashBody.IsSleeping()) return;
                StopDash(ref seat);
                seats[index] = seat;
            }
            bool wasMounted = motor.mounted;
            if (jump || move.sqrMagnitude > .0001f) motor.mounted = false;
            if (jump && motor.rise <= 0 && (wasMounted || seat.position.y <= LowestFloor + .015f || Cast(seat, Vector3.down, .025f, out _)
                || TeammateFloor(seat,float.NegativeInfinity) >= seat.position.y-.025f))
            {
                motor.rise = rules.jumpSpeed;
                if (Lesson == TutorialStep.Jump) Lesson = TutorialStep.Approach;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ShootRpc(int epoch, int cycle, float aimYaw, float aimPitch, RpcParams rpc = default)
        {
            if (InTutorial && (LessonPaused || Lesson != TutorialStep.Shoot)) return;
            if (!CurrentHunterRequest(epoch, cycle, rpc.Receive.SenderClientId) || phase.Value != M1Phase.Watch
                || RadarEquipped || energy.Value < ShotCost || attackCooldown.Value > 0 || bullet.Value.stage == BulletStage.Flying || !float.IsFinite(aimYaw) || !float.IsFinite(aimPitch)) return;
            if (!queuedAim.HasValue) queuedAim = new Vector2(aimYaw, aimPitch);
        }

        void Capture(ulong targetId)
        {
            int targetIndex = IndexOf(targetId);
            var capturedSeat = seats[targetIndex];
            StopDash(ref capturedSeat);
            ReleaseProp(ref capturedSeat);
            capturedSeat.captured = true;
            capturedSeat.locked = true;
            capturedSeat.preview = NextForm(capturedSeat.form);
            motion[targetId].canRecoverDash = false;
            motion[targetId].rise = 0;
            inputs.Remove(targetId);
            seats[targetIndex] = capturedSeat;
            lastShotTarget.Value = targetId;
            captureSerial.Value++;
            Debug.Log($"M1 capture match={match.Value} round={round.Value} hunter={hunter.Value} target={targetId}");
        }

        public void SwitchSoloRole()
        {
            if (!IsSolo || InTutorial || phase.Value is not (M1Phase.Count or M1Phase.Watch)) return;
            inputs.Remove(soloControlled);
            var index = IndexOf(soloControlled);
            var old = seats[index];
            seats[index] = old;
            soloControlled = soloControlled == SoloRunner ? SoloHunter : SoloRunner;
        }

        void FixedUpdate()
        {
            // Disconnect callbacks may precede the transport's connected-list update.
            if (IsSpawned && IsServer && Intermission && voteOpen.Value) TryStartConfirmed();
            if (!IsSpawned || !IsServer || phase.Value is not (M1Phase.Count or M1Phase.Turn or M1Phase.Watch or M1Phase.TurnAway)) return;
            if (InTutorial && LessonPaused) return;
            attackCooldown.Value = Mathf.Max(0, attackCooldown.Value - Time.fixedDeltaTime);
            float echoRemaining = echoCooldown.Value - Time.fixedDeltaTime;
            echoCooldown.Value = echoRemaining > .0001f ? echoRemaining : 0;
            var stage = phase.Value;
            float rate = stage == M1Phase.Count ? CountRecharge : stage == M1Phase.Watch ? WatchRecharge : 0;
            energy.Value = Mathf.Min(EnergyCapacity, energy.Value + rate * Time.fixedDeltaTime);
            var officerBefore = seats[IndexOf(hunter.Value)];
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                float dt = Time.fixedDeltaTime;
                var motor = motion[s.id];
                if (!s.captured && stage == M1Phase.Watch && s.id != hunter.Value)
                {
                    if (motor.dashBody)
                    {
                        var before = s;
                        ReadDashPose(ref s, motor.dashBody);
                        if ((!InTutorial || Lesson == TutorialStep.Ambush) && NetworkManager.ServerTime.Time <= motor.strikeUntil && StrikeContact(before,s,officerBefore,motor.strikeDirection))
                        {
                            seats[i] = s;
                            if (Lesson == TutorialStep.Ambush) Lesson = TutorialStep.StrikeWon;
                            Finish(true,s.id);
                            return;
                        }
                        if (NetworkManager.ServerTime.Time >= motor.strikeUntil || motor.dashBody.IsSleeping()) StopDash(ref s);
                    }
                    if (!s.Equals(seats[i])) seats[i] = s;
                    continue;
                }
                if (s.captured || s.locked || IsTransition(stage) || (s.id == hunter.Value && stage == M1Phase.Count)) continue;
                bool hasInput = inputs.TryGetValue(s.id, out var input) && Time.unscaledTimeAsDouble - input.at <= .35;
                if (motor.dashBody)
                {
                    ReadDashPose(ref s, motor.dashBody);
                    if (!s.Equals(seats[i])) seats[i] = s;
                    if (!motor.dashBody.IsSleeping() || !hasInput || input.move == Vector2.zero) continue;
                    StopDash(ref s);
                }
                if (motor.mounted) continue;
                var previous = s;
                Vector3 step = Vector3.zero;
                if (hasInput)
                {
                    var turned = s;
                    turned.yaw = input.yaw;
                    turned.pose = Quaternion.AngleAxis(Mathf.DeltaAngle(s.yaw,input.yaw),Vector3.up)*s.pose;
                    if (Fits(turned,s.position)) s = turned;
                    float speed = s.id == hunter.Value ? rules.hunterMoveSpeed : rules.moveSpeed;
                    if (s.id == hunter.Value && motor.sprint) speed *= M1Rules.SprintMultiplier;
                    step = Quaternion.Euler(0,s.yaw,0) * new Vector3(input.move.x,0,input.move.y) * (speed*dt);
                }
                s.position = Slide(s,new Vector3(step.x,0,0));
                s.position = Slide(s,new Vector3(0,0,step.z));
                motor.rise -= rules.gravity * dt;
                float dy = motor.rise * dt;
                float height = Mathf.Max(LowestFloor, Slide(s,Vector3.up*dy).y);
                if (dy<=0) height=TeammateFloor(s,height);
                if (Mathf.Abs((height-s.position.y)-dy) > .0001f) motor.rise = 0;
                s.position.y = height;
                if (!s.Equals(previous)) seats[i] = s;
            }
            SyncPossessedBodies();
            if (TouchEndsMatch()) return;
            if (queuedAim.HasValue) LaunchBullet(queuedAim.Value);
            if (bullet.Value.stage == BulletStage.Flying) AdvanceBullet();
            queuedAim = null;
            if (InTutorial && TickLesson()) return;
            if (!endCountRequested) remaining.Value = Mathf.Max(0, remaining.Value - Time.fixedDeltaTime);
            if (remaining.Value <= .0001f) remaining.Value = 0;
            if (phase.Value == M1Phase.Count && TotalCount >= M1Rules.CountGoalSeconds)
            {
                Finish(false, SelectSuccessor());
                return;
            }
            if (remaining.Value > 0 && !endCountRequested) return;
            switch (phase.Value)
            {
                case M1Phase.Count:
                    float elapsed = CountElapsed;
                    watchDuration = elapsed * M1Rules.WatchMultiplier;
                    SetPhase(M1Phase.Turn, rules.turnSeconds);
                    break;
                case M1Phase.Turn:
                    PlaceHunter(false);
                    SetPhase(M1Phase.Watch, watchDuration);
                    break;
                case M1Phase.Watch:
                    SetPhase(M1Phase.TurnAway, rules.turnSeconds);
                    break;
                case M1Phase.TurnAway:
                    round.Value++;
                    Count();
                    TouchEndsMatch();
                    break;
            }
        }

        void PlaceHunter(bool home)
        {
            int i = IndexOf(hunter.Value);
            var seat = seats[i];
            if (home) seat.position = DirectOfficerPractice ? PracticeScanStart : Mark;
            seat.yaw = home ? 0 : 180;
            seat.pose = Quaternion.Euler(0,seat.yaw,0);
            seats[i] = seat;
        }

        void Count()
        {
            PlaceHunter(true);
            SetPhase(M1Phase.Count, M1Rules.CountGoalSeconds - bankedCount.Value);
            RememberInitialContacts();
        }

        void SetPhase(M1Phase next, float seconds)
        {
            if (phase.Value == M1Phase.Count) bankedCount.Value = TotalCount;
            inputs.Clear();
            queuedAim = null;
            echoCooldown.Value = 0;
            if (next != M1Phase.Watch) bullet.Value = default;
            for (int i=0; i<seats.Count; i++)
            {
                var seat = seats[i];
                var motor = motion[seat.id];
                StopDash(ref seat);
                seat.watchDashSpent = motor.sprint = false;
                motor.rise = 0;
                if (next is M1Phase.Result or M1Phase.Aborted) ReleaseProp(ref seat);
                if (next == M1Phase.Count)
                {
                    if (seat.captured)
                    {
                        seat.form = seat.preview;
                        seat.pose = Quaternion.Euler(0,seat.yaw,0);
                        seat.preview = NextForm(seat.form);
                        seat.position = RespawnPosition(seat);
                        seat.captured = false;
                    }
                    seat.locked = false;
                }
                if (next == M1Phase.Turn && seat.id != hunter.Value)
                {
                    seat.locked = true;
                }
                seats[i] = seat;
            }
            endCountRequested = false;
            remaining.Value = seconds;
            phase.Value = next;
            Debug.Log($"M1 phase={next} match={match.Value} round={round.Value} hunter={hunter.Value} seats={seats.Count} seconds={seconds}");
        }
    }
}
