using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HideAndSeek
{
    public struct StreetScore : INetworkSerializable, System.IEquatable<StreetScore>
    {
        public ulong id;
        public int last, total;
        public bool Equals(StreetScore other) => id == other.id && last == other.last && total == other.total;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref id);
            s.SerializeValue(ref last);
            s.SerializeValue(ref total);
        }
    }

    public sealed partial class M1GameState
    {
        public NetworkList<StreetScore> scores;
        public readonly NetworkVariable<int> seriesLength = new(3), completedGames = new();
        public bool SeriesFinished => completedGames.Value >= seriesLength.Value;
        public bool CanSetSeriesLength => phase.Value is M1Phase.Lobby or M1Phase.Aborted || (phase.Value == M1Phase.Result && SeriesFinished);

        void StartSeriesGame(ulong[] ids, int length)
        {
            if (CanSetSeriesLength)
            {
                seriesLength.Value = Mathf.Max(1, length);
                completedGames.Value = 0;
                scores.Clear();
            }
            foreach (var id in ids)
            {
                bool known = false;
                foreach (var score in scores) if (score.id == id) { known = true; break; }
                if (!known) scores.Add(new StreetScore { id = id });
            }
        }

        public static float Progress(Vector3 position) => Mathf.InverseLerp(StartZ, Mark.z, position.z);
        public static int ProgressPoints(Vector3 position) => Mathf.Min(3, Mathf.FloorToInt(Progress(position)*4));

        const int Scenery = 1 << 8;

        int NextForm(int previous) => (int)StreetMaps.Pools(activeMap.Value).DrawItem(previous);

        Vector3 Size(M1Seat s) => s.id == hunter.Value ? new Vector3(.68f,1.78f,.68f) : formSizes[s.form];
        public static Quaternion Rotation(M1Seat s) => s.pose;
        // The network position is the bottom of the oriented box. Keep tilted forms on the ground.
        static float HalfHeight(Quaternion rot, Vector3 size)
        {
            var up=Quaternion.Inverse(rot)*Vector3.up;
            return (Mathf.Abs(up.x)*size.x+Mathf.Abs(up.y)*size.y+Mathf.Abs(up.z)*size.z)*.5f;
        }
        Vector3 Center(M1Seat seat, Vector3 feet) =>
            feet + Vector3.up*HalfHeight(Rotation(seat),Size(seat));
        public Vector3 ModelOrigin(M1Seat seat) =>
            Center(seat,seat.position)-Rotation(seat)*(Vector3.up*Size(seat).y*.5f);

        bool Fits(M1Seat seat, Vector3 at)
        {
            var size = Size(seat);
            return !Physics.CheckBox(Center(seat,at), size / 2 - Vector3.one * .004f, Rotation(seat), Scenery);
        }

        bool Cast(M1Seat seat, Vector3 direction, float distance, out RaycastHit hit, int layers = Scenery)
        {
            var size = Size(seat);
            return Physics.BoxCast(Center(seat,seat.position), size / 2 - Vector3.one * .004f,
                direction, out hit, Rotation(seat), distance, layers);
        }

        Vector3 Slide(M1Seat seat, Vector3 step)
        {
            float length = step.magnitude;
            if (length < .000001f) return seat.position;
            var dir = step / length;
            if (Cast(seat, dir, length + .006f, out var hit))
            {
                // Follow supported steps and shallow tiled roof slopes, with headroom.
                if (dir.y == 0 &&
                    !hit.rigidbody && Cast(seat, Vector3.down, .035f, out _) &&
                    !Cast(seat, Vector3.up, .22f, out _))
                {
                    var lifted = seat;
                    lifted.position.y += .22f;
                    if (!Cast(lifted, dir, length + .006f, out _))
                    {
                        lifted.position += step;
                        if (Cast(lifted, Vector3.down, .23f, out var tread) && tread.normal.y > .8f)
                        {
                            seat.position.y = lifted.position.y - tread.distance + .006f;
                            hit = default;
                        }
                    }
                }
                if (dir.y == 0 && hit.rigidbody && !hit.rigidbody.isKinematic)
                {
                    var impulse = dir * Mathf.Min(length / Time.fixedDeltaTime, 6f) * .8f;
                    hit.rigidbody.AddForceAtPosition(impulse,hit.point,ForceMode.Impulse);
                }
                if (hit.collider) length = Mathf.Clamp(hit.distance - .006f, 0, length);
            }
            var at = seat.position + dir * length;
            at.x = Mathf.Clamp(at.x,-WalkLimit,WalkLimit);
            at.z = Mathf.Clamp(at.z,-StreetHalfLength+2,StreetHalfLength-2);
            return at;
        }

        // A locked mimic is a one-way foothold. Cast through its oriented host box
        // under the rider's feet so tilted props support at their actual surface.
        float TeammateFloor(M1Seat rider,float lowest)
        {
            if (rider.id == hunter.Value || phase.Value != M1Phase.Count) return lowest;
            float floor=lowest;
            foreach(var other in seats)
            {
                if(other.id==rider.id || other.id==hunter.Value || other.captured || !other.locked) continue;
                var size=Size(other);
                var center=Center(other,other.position);
                float above=center.y+HalfHeight(other.pose,size)+.05f;
                var inverse=Quaternion.Inverse(other.pose);
                var origin=new Vector3(rider.position.x,above,rider.position.z);
                var ray=new Ray(inverse*(origin-center),inverse*Vector3.down);
                if(!new Bounds(Vector3.zero,size).IntersectRay(ray,out float distance)) continue;
                float surface=above-distance;
                if(surface<=rider.position.y+.012f && surface>floor) floor=surface;
            }
            return floor;
        }

        // Closest approach of the officer's vertical axis to an oriented prop box.
        bool TouchesOfficer(M1Seat runner, M1Seat officer, float low, float high)
        {
            var local=Quaternion.Inverse(Rotation(runner));
            var start=officer.position;
            start.y=low;
            var point=local*(start-Center(runner,runner.position));
            var up=local*Vector3.up;
            var bounds=new Bounds(Vector3.zero,Size(runner));
            float left=0, right=high-low;
            for (int i=0;i<16;i++)
            {
                float t=(left+right)*.5f;
                var p=point+up*t;
                var delta=p-bounds.ClosestPoint(p);
                if (Vector3.Dot(delta,up)>0) right=t;
                else left=t;
            }
            return bounds.SqrDistance(point+up*((left+right)*.5f)) <= .34f*.34f;
        }
        public bool Observed(M1Seat runner)
        {
            var officer = seats[IndexOf(hunter.Value)];
            var eye = officer.position + Vector3.up * ShotOriginHeight;
            var target = Center(runner,runner.position);
            var offset = target - eye;
            if (offset.sqrMagnitude > 144) return false;
            offset.y = 0;
            if (offset.sqrMagnitude > .0001f && Vector3.Dot(Quaternion.Euler(0,officer.yaw,0) * Vector3.forward,offset.normalized) < .5f) return false;
            if (!Physics.Linecast(eye,target,out var hit,ShotLayers,QueryTriggerInteraction.Ignore)) return true;
            return runner.Possessing && hit.rigidbody == props[runner.possessedProp-1];
        }

        bool Contact(M1Seat runner,M1Seat officer)
        {
            float low = Mathf.Max(runner.position.y,officer.position.y);
            float high = Mathf.Min(runner.position.y + 2*HalfHeight(runner.pose,Size(runner)),officer.position.y + Size(officer).y);
            return low <= high && TouchesOfficer(runner,officer,low,high);
        }

        bool StrikeContact(M1Seat before,M1Seat after,M1Seat officer,Vector3 direction)
        {
            // Hold the officer still: only displacement contributed by the dash can score.
            var step = after.position - before.position;
            step.y = 0;
            var toward = officer.position - before.position;
            return Vector3.Dot(step,direction) > .0001f && Vector3.Dot(step,toward) > 0 &&
                !Contact(before,officer) && Contact(after,officer) &&
                !Physics.Linecast(Center(after,after.position),Center(officer,officer.position),Scenery);
        }

        readonly HashSet<ulong> alreadyTouchingAtCount = new();

        void RememberInitialContacts()
        {
            alreadyTouchingAtCount.Clear();
            var officer = seats[IndexOf(hunter.Value)];
            foreach (var runner in seats)
                if (runner.id != officer.id && !runner.captured && Contact(runner,officer)) alreadyTouchingAtCount.Add(runner.id);
        }

        bool TouchEndsMatch()
        {
            if (phase.Value != M1Phase.Count || (InTutorial && Lesson != TutorialStep.Reach)) return false;
            var officer = seats[IndexOf(hunter.Value)];
            foreach (var runner in seats)
            {
                if (runner.id == hunter.Value || runner.captured) continue;
                if (alreadyTouchingAtCount.Contains(runner.id))
                {
                    if (!Contact(runner,officer)) alreadyTouchingAtCount.Remove(runner.id);
                    continue;
                }
                var size = Size(runner);
                float low = Mathf.Max(runner.position.y, officer.position.y);
                float high = Mathf.Min(runner.position.y + 2*HalfHeight(Rotation(runner),size), officer.position.y + Size(officer).y);
                if (low > high) continue;
                if ((runner.position-officer.position).sqrMagnitude>8) continue;
                if (!TouchesOfficer(runner,officer,low,high)) continue;
                var a = officer.position;
                var b = runner.position;
                a.y = b.y = (low + high) / 2;
                if (Physics.Linecast(a,b,Scenery)) continue;
                Finish(true,runner.id);
                return true;
            }
            return false;
        }

        ulong SelectSuccessor(ulong excluded = ulong.MaxValue)
        {
            var eligible = new List<ulong>();
            ulong nearest = ulong.MaxValue;
            float best = float.PositiveInfinity;
            var officer = seats[IndexOf(hunter.Value)];
            foreach (var s in seats)
            {
                if (s.id == excluded || s.id == hunter.Value ||
                    (!IsSolo && !NetworkManager.ConnectedClients.ContainsKey(s.id))) continue;
                eligible.Add(s.id);
                float distance = (s.position - officer.position).sqrMagnitude;
                if (s.captured || distance >= best) continue;
                best = distance;
                nearest = s.id;
            }
            if (nearest != ulong.MaxValue || eligible.Count == 0) return nearest;
            return eligible[Random.Range(0,eligible.Count)];
        }

        void Finish(bool touched, ulong next)
        {
            for (int i = 0; i < scores.Count; i++)
            {
                var score = scores[i];
                int seat = IndexOf(score.id);
                score.last = 0;
                if (seat >= 0)
                {
                    var player = seats[seat];
                    if (player.id == hunter.Value) score.last = captureSerial.Value;
                    else if (touched && player.id == next) score.last = 5;
                    else if (!player.captured) score.last = ProgressPoints(player.position);
                }
                score.total += score.last;
                scores[i] = score;
            }
            completedGames.Value++;
            touchWin.Value = touched;
            if (!touched && Lesson == TutorialStep.Defend)
            {
                Lesson = TutorialStep.Complete;
                RecordLessonCompletion(OfficerCompleteKey);
            }
            if (touched && Lesson == TutorialStep.Reach) RecordLessonCompletion(TouchCompleteKey);
            if (touched && Lesson == TutorialStep.StrikeWon) RecordLessonCompletion(RunnerCompleteKey);
            successor.Value = next;
            SetPhase(M1Phase.Result,0);
            Debug.Log($"M1 result touch={touched} successor={next}");
        }

        Vector3 RespawnPosition(M1Seat seat)
        {
            for (int row = 0; row < 8; row++)
                for (int slot = 0; slot < 9; slot++)
                {
                    int column = (slot + 1) / 2 * (slot % 2 == 0 ? -1 : 1);
                    var point = new Vector3(column * 1.3f, 0, StartZ - row * 1.4f);
                    if (!Fits(seat,point)) continue;
                    bool free = true;
                    foreach (var other in seats)
                        if (other.id != seat.id && !other.captured && (other.position-point).sqrMagnitude < 1.4f)
                        { free = false; break; }
                    if (free) return point;
                }
            return new Vector3(0,0,StartZ);
        }


    }
}
