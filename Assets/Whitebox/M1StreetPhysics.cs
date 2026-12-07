using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideAndSeek
{
    public struct StreetPose : INetworkSerializable, IEquatable<StreetPose>
    {
        public Vector3 position;
        public Quaternion rotation;
        public StreetPose(Vector3 at, Quaternion facing) { position = at; rotation = facing; }
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        { s.SerializeValue(ref position); s.SerializeValue(ref rotation); }
        public bool Equals(StreetPose p) => position.Equals(p.position) && rotation.Equals(p.rotation);
    }

    public sealed partial class M1GameState
    {
        public NetworkList<StreetPose> propPoses;
        readonly List<Rigidbody> props = new();
        readonly List<int> propKinds = new();
        readonly List<StreetPose> startingPoses = new();
        readonly List<StreetStock> stockGroups = new();
        MapFormPools formPools;
        Vector3[] formSizes;
        public NetworkList<M1Seat> shells;
        GameObject[] models;
        readonly List<GameObject> shellViews = new();
        Material shellMaterial;
        float nextPoseUpdate;
        public Transform PropTransform(int index) => index >= 0 && index < props.Count ? props[index].transform : null;

        public void ForgetStreet()
        {
            props.Clear();
            propKinds.Clear();
            startingPoses.Clear();
            stockGroups.Clear();
        }

        public void PrepareProps(GameObject[] models, Scene scene)
        {
            if (props.Count == 0)
            {
                this.models = models;
                formPools = StreetMaps.Pools(activeMap.Value);
                var formColliders = Array.ConvertAll(models, model => model.GetComponent<BoxCollider>());
                formSizes = Array.ConvertAll(formColliders, box => box.size);
                var meshes = Array.ConvertAll(models, model => model.GetComponent<MeshFilter>().sharedMesh);
                var roots = scene.GetRootGameObjects();
                Array.Sort(roots,(a,b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
                foreach (var root in roots)
                {
                    stockGroups.AddRange(root.GetComponentsInChildren<StreetStock>(true));
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        int kind = Array.IndexOf(meshes, filter.sharedMesh);
                        if (kind >= 0 && (formPools.Items.Contains((StreetForm)kind) ||
                            formPools.Scenery.Contains((StreetForm)kind))) RegisterProp(filter.gameObject,kind);
                    }
                }
            }
            ResetProps(IsServer);
            if (IsServer)
            {
                for (int i = 0; i < seats.Count; i++)
                {
                    var seat = seats[i];
                    seat.form = NextForm(-1);
                    seat.preview = NextForm(seat.form);
                    seats[i] = seat;
                }
                propPoses.Clear();
                if (!InTutorial) { ShuffleStock(); ScatterLooseProps(); }
                foreach (var body in props) propPoses.Add(new StreetPose(body.position,body.rotation));
                if (InTutorial) PrepareLesson();
            }
        }

        void ShuffleStock()
        {
            foreach (var group in stockGroups)
            {
                var bodies = group.GetComponentsInChildren<Rigidbody>();
                var spare = group.sparePosition;
                var slots = new List<StreetPose> { new(spare.position,spare.rotation) };
                foreach (var body in bodies) slots.Add(new StreetPose(body.position,body.rotation));
                foreach (var body in bodies)
                {
                    int index = UnityEngine.Random.Range(0,slots.Count);
                    var at = slots[index];
                    slots.RemoveAt(index);
                    body.position = at.position;
                    body.rotation = at.rotation;
                    body.transform.SetPositionAndRotation(at.position,at.rotation);
                    body.Sleep();
                }
            }
            Physics.SyncTransforms();
        }

        void ScatterLooseProps()
        {
            for (int i = 0; i < props.Count; i++)
            {
                var body = props[i];
                if (body.isKinematic || UnityEngine.Random.value > .58f || !body.TryGetComponent<BoxCollider>(out var box)) continue;
                var bounds = box.bounds;
                var scale = body.transform.lossyScale;
                var size = Vector3.Scale(box.size,scale);
                var yaw = Quaternion.Euler(0,UnityEngine.Random.Range(0,360),0);
                // Prefer a broad resting face for carts and other already-flat objects.
                var tilt = size.y < Mathf.Min(size.x,size.z) ? Quaternion.identity :
                    Quaternion.AngleAxis(90, size.x < size.z ? Vector3.forward : Vector3.right);
                var pose = yaw * tilt;
                var center = new Vector3(bounds.center.x,bounds.min.y + HalfHeight(pose,size),bounds.center.z);
                box.enabled = false;
                bool fits = !Physics.CheckBox(center, size * .49f, pose, ShotLayers,QueryTriggerInteraction.Ignore);
                for (int x=-1; fits && x<=1; x+=2)
                    for (int z=-1; fits && z<=1; z+=2)
                    {
                        // Sample the footprint in the horizontal resting frame, including tipped boxes.
                        var ext = Quaternion.Inverse(yaw) * (pose * size);
                        var corner = center + yaw * new Vector3(x*Mathf.Abs(ext.x)*.42f,0,z*Mathf.Abs(ext.z)*.42f);
                        corner.y = bounds.min.y + .05f;
                        fits = Physics.Raycast(corner,Vector3.down,out var hit,.11f,ShotLayers,QueryTriggerInteraction.Ignore)
                            && hit.normal.y > .96f;
                    }
                if (fits)
                {
                    var at = center - pose * Vector3.Scale(box.center,scale);
                    body.position = at;
                    body.rotation = pose;
                    body.transform.SetPositionAndRotation(at,pose);
                }
                box.enabled = true;
                body.Sleep();
                Physics.SyncTransforms();
            }
        }

        void RegisterProp(GameObject obj, int kind)
        {
            startingPoses.Add(new StreetPose(obj.transform.position,obj.transform.rotation));
            if (!obj.TryGetComponent<Rigidbody>(out var body)) body = obj.AddComponent<Rigidbody>();
            ConfigureBody(body,kind);
            props.Add(body);
            propKinds.Add(kind);
        }

        static void ConfigureBody(Rigidbody body, int kind)
        {
            body.mass = kind switch { 0 => 1.4f, 1 => .85f, 2 => 3.1f, _ => 1.1f };
            body.linearDamping = .45f;
            body.angularDamping = .75f;
            body.maxAngularVelocity = 9;
        }

        public Vector3 RunnerCamera(M1Seat seat, Quaternion look)
        {
            var pivot = seat.position + Vector3.up * 1.3f;
            var back = look * Vector3.back;
            const float distance = 3.4f;
            float reach = Physics.SphereCast(pivot, .12f, back, out var hit, distance, Scenery)
                ? Mathf.Max(.05f, hit.distance - .05f) : distance;
            return pivot + back * reach;
        }

        public bool FindPossession(M1Seat seat, Quaternion look, out M1Seat candidate)
        {
            candidate = seat;
            if (seat.captured || seat.locked || phase.Value != M1Phase.Count) return false;
            if (!Physics.Raycast(RunnerCamera(seat, look), look * Vector3.forward, out var hit,
                M1Rules.PossessRange + 5f, ShotLayers, QueryTriggerInteraction.Ignore)) return false;
            int index = hit.rigidbody ? props.IndexOf(hit.rigidbody) : -1;
            if (index < 0 || Occupied(index) || !props[index].detectCollisions || !LessonAllowsProp(index)) return false;
            var body = props[index];
            var from = Center(seat, seat.position);
            var center = PossessionTargetCenter(body);
            if ((from - center).sqrMagnitude > M1Rules.PossessRange * M1Rules.PossessRange ||
                BlockedFrom(from, center, body)) return false;

            candidate = PossessionAt(seat, index);
            return candidate.position.y >= LowestFloor - .06f && Mathf.Abs(candidate.position.x) <= WalkLimit &&
                Mathf.Abs(candidate.position.z) <= StreetHalfLength - 2;
        }

        M1Seat PossessionAt(M1Seat candidate, int index)
        {
            var body = props[index];
            candidate.form = propKinds[index];
            candidate.pose = body.rotation;
            candidate.possessedProp = index + 1;
            var size = Size(candidate);
            candidate.position = body.position + body.rotation * (Vector3.up * size.y * .5f)
                - Vector3.up * HalfHeight(body.rotation, size);
            return candidate;
        }

        static Vector3 PossessionTargetCenter(Rigidbody body) =>
            body.transform.TransformPoint(body.GetComponent<BoxCollider>().center);

        static bool BlockedFrom(Vector3 origin, Vector3 center, Rigidbody target) =>
            Physics.Linecast(origin, center, out var hit, ShotLayers, QueryTriggerInteraction.Ignore) &&
            hit.rigidbody != target;

        public bool LessonMelonBlocked(M1Seat seat, Vector3 cameraPosition)
        {
            var melon = props[lessonMelon];
            var center = PossessionTargetCenter(melon);
            return BlockedFrom(Center(seat, seat.position), center, melon) ||
                BlockedFrom(cameraPosition, center, melon);
        }

        bool Occupied(int prop)
        {
            foreach (var seat in seats) if (seat.possessedProp == prop+1) return true;
            return false;
        }

        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone)]
        public void PossessRpc(int epoch, int cycle, int target, float yaw, float pitch, RpcParams rpc = default)
        {
            ulong id = IsSolo ? ControlledSeat : rpc.Receive.SenderClientId;
            int index = IndexOf(id);
            if (match.Value != epoch || round.Value != cycle || index < 0 || id == hunter.Value ||
                !float.IsFinite(yaw) || !float.IsFinite(pitch)) return;
            var old = seats[index];
            if (PossessionCooldownRemaining(old) > 0 || !FindPossession(old, Quaternion.Euler(Mathf.Clamp(pitch,-65,70),yaw,0), out var next)
                || next.possessedProp != target) return;
            CommitPossession(index, old, next);
            TouchEndsMatch();
        }

        void CommitPossession(int index, M1Seat old, M1Seat next)
        {
            ulong id = old.id;
            StopDash(ref old);
            shells.Add(old);
            if (old.Possessing) props[old.possessedProp - 1].gameObject.SetActive(false);
            var target = props[next.possessedProp - 1];
            motion[id].mounted = formPools.Scenery.Contains((StreetForm)next.form) && target.isKinematic;
            float distance = Vector3.Distance(Center(old, old.position), PossessionTargetCenter(target));
            next.possessCooldownDuration = M1Rules.PossessCooldown(distance);
            next.possessReadyAtCount = TotalCount + next.possessCooldownDuration;
            motion[id].rise = 0;
            motion[id].canRecoverDash = false;
            inputs.Remove(id);
            seats[index] = next;
            DriveProp(next);
        }

        void DriveProp(M1Seat seat)
        {
            var body=props[seat.possessedProp-1];
            if (body.detectCollisions)
            {
                body.isKinematic=true;
                body.detectCollisions=false;
                body.GetComponent<Collider>().enabled=false;
            }
            body.transform.SetPositionAndRotation(ModelOrigin(seat),seat.pose);
        }

        void SyncPossessedBodies()
        {
            foreach (var seat in seats)
                if (seat.Possessing && seat.possessedProp<=props.Count &&
                    (!IsServer || !motion[seat.id].dashBody)) DriveProp(seat);
        }

        void ReleaseProp(ref M1Seat seat)
        {
            if (!seat.Possessing) return;
            int i=seat.possessedProp-1;
            DriveProp(seat);
            var body=props[i];
            body.position=ModelOrigin(seat);
            body.rotation=seat.pose;
            body.GetComponent<Collider>().enabled=true;
            body.detectCollisions=true;
            body.isKinematic=motion[seat.id].mounted;
            if (!body.isKinematic) body.WakeUp();
            motion[seat.id].mounted=false;
            propPoses[i]=new StreetPose(body.position,body.rotation);
            seat.possessedProp=0;
        }

        void UpdateShells()
        {
            while (shellViews.Count < shells.Count)
            {
                var seat = shells[shellViews.Count];
                if (seat.Possessing) props[seat.possessedProp - 1].gameObject.SetActive(false);
                var model = models[seat.form];
                var shell = new GameObject("褪色的" + StreetForms.Names[seat.form]);
                shell.transform.SetParent(transform, false);
                shell.transform.SetPositionAndRotation(ModelOrigin(seat), seat.pose);
                shell.AddComponent<MeshFilter>().sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
                if (!shellMaterial)
                {
                    shellMaterial = new Material(model.GetComponent<Renderer>().sharedMaterial);
                    shellMaterial.mainTexture = null;
                    shellMaterial.color = Color.gray;
                }
                shell.AddComponent<MeshRenderer>().sharedMaterial = shellMaterial;
                shellViews.Add(shell);
            }
        }

        void ResetProps(bool simulate)
        {
            foreach (var shell in shellViews) Destroy(shell);
            shellViews.Clear();
            if (shellMaterial) Destroy(shellMaterial);
            for (int i=0;i<props.Count;i++)
            {
                var body = props[i];
                if (!body) continue;
                body.gameObject.SetActive(true);
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.GetComponent<Collider>().enabled=true;
                body.detectCollisions=true;
                body.isKinematic = !simulate || formPools.Scenery.Contains((StreetForm)propKinds[i]);
                var pose = startingPoses[i];
                body.position = pose.position;
                body.rotation = pose.rotation;
                body.transform.SetPositionAndRotation(pose.position,pose.rotation);
                if (!body.isKinematic) body.Sleep();
            }
            Physics.SyncTransforms();
        }

        internal void RestoreStreetForExploration() => ResetProps(false);

        void LateUpdate()
        {
            if (!IsSpawned || Waiting || propPoses.Count != props.Count || props.Count == 0 ||
                phase.Value is M1Phase.Lobby or M1Phase.Loading) return;
            UpdateShells();
            if (IsServer)
            {
                if (Time.time < nextPoseUpdate) return;
                nextPoseUpdate = Time.time + .04f;
                for (int i=0;i<props.Count;i++)
                {
                    var p = props[i];
                    if (!p.detectCollisions || p.gameObject.layer == DashingBodyLayer) continue;
                    var last = propPoses[i];
                    if ((p.position-last.position).sqrMagnitude > .000004f ||
                        Quaternion.Angle(p.rotation,last.rotation) > .2f)
                        propPoses[i] = new StreetPose(p.position,p.rotation);
                }
            }
            else
            {
                SyncPossessedBodies();
                for (int i=0;i<props.Count;i++)
                {
                    if (!props[i].gameObject.activeSelf) continue;
                    if (!props[i].detectCollisions)
                    {
                        if (Occupied(i)) continue;
                        props[i].detectCollisions=true;
                        props[i].GetComponent<Collider>().enabled=true;
                    }
                    var pose=propPoses[i];
                    props[i].transform.SetPositionAndRotation(pose.position,pose.rotation);
                }
            }
        }
    }
}
