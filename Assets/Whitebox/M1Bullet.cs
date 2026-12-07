using Unity.Netcode;
using UnityEngine;

namespace HideAndSeek
{
    public enum BulletStage : byte { None, Flying, Surface, Prop, Capture, Miss }

    public struct StreetBullet : INetworkSerializable
    {
        public BulletStage stage;
        public Vector3 origin, direction, position, normal, localPoint, localNormal;
        public int prop;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref stage); s.SerializeValue(ref origin); s.SerializeValue(ref direction);
            s.SerializeValue(ref position); s.SerializeValue(ref normal); s.SerializeValue(ref prop);
            s.SerializeValue(ref localPoint); s.SerializeValue(ref localNormal);
        }
    }

    public sealed partial class M1GameState
    {
        public const float BulletSpeed = 160f;
        const int ShotLayers = Scenery | (1 << 0); // Road surface is on Default.

        bool NearestHit(Vector3 from, Vector3 dir, float reach, out RaycastHit scenery,
            out ulong target, out float distance)
        {
            bool hit = Physics.Raycast(from,dir,out scenery,reach,ShotLayers,QueryTriggerInteraction.Ignore);
            distance = hit ? scenery.distance : reach;
            target = ulong.MaxValue;
            foreach (var candidate in seats)
            {
                if (candidate.id == hunter.Value || candidate.captured) continue;
                var inverse = Quaternion.Inverse(Rotation(candidate));
                var ray = new Ray(inverse * (from - Center(candidate,candidate.position)),inverse * dir);
                Vector3 size = Size(candidate);
                if (new Bounds(Vector3.zero,size).IntersectRay(ray,out float d) && d >= 0 && d < distance)
                {
                    distance = d;
                    target = candidate.id;
                    hit = true;
                }
            }
            return hit;
        }

        void LaunchBullet(Vector2 aim)
        {
            var look = Quaternion.Euler(Mathf.Clamp(aim.y,-65,65),aim.x,0);
            var eye = seats[IndexOf(hunter.Value)].position + Vector3.up * ShotOriginHeight;
            var forward = look * Vector3.forward;
            NearestHit(eye,forward,ShotMaxDistance,out _,out _,out float aimDistance);
            if (InTutorial) CheckLessonShell(eye, forward, aimDistance);
            var muzzle = eye + look * new Vector3(.13f,-.08f,.55f);
            var toMuzzle = muzzle-eye;
            // In tight cover, start the sweep at the eye so the muzzle cannot reach through a wall.
            if (aimDistance < toMuzzle.magnitude ||
                NearestHit(eye,toMuzzle.normalized,toMuzzle.magnitude,out _,out _,out _)) muzzle=eye;
            bullet.Value = new StreetBullet {
                origin=muzzle, position=muzzle, direction=(eye + forward*aimDistance - muzzle).normalized,
                stage=BulletStage.Flying, prop=-1
            };
            lastShotTarget.Value = ulong.MaxValue;
            energy.Value -= ShotCost;
            attackCooldown.Value = rules.shotCooldown;
            shotSerial.Value++;
        }

        void AdvanceBullet()
        {
            var b = bullet.Value;
            float remainingRange = ShotMaxDistance - Vector3.Distance(b.origin,b.position);
            float step = Mathf.Min(remainingRange,BulletSpeed * Time.fixedDeltaTime);
            if (NearestHit(b.position,b.direction,step,out var hit,out var target,out float distance))
            {
                b.position += b.direction * distance;
                if (target != ulong.MaxValue)
                {
                    Capture(target);
                    b.stage = BulletStage.Capture;
                    b.normal = -b.direction;
                }
                else
                {
                    b.normal = hit.normal;
                    b.prop = hit.rigidbody ? props.IndexOf(hit.rigidbody) : -1;
                    b.stage = b.prop >= 0 ? BulletStage.Prop : BulletStage.Surface;
                    if (b.prop >= 0)
                    {
                        var body = props[b.prop];
                        b.localPoint=body.transform.InverseTransformPoint(hit.point);
                        b.localNormal=body.transform.InverseTransformDirection(hit.normal);
                        if (!body.isKinematic)
                            body.AddForceAtPosition((b.direction + Vector3.up * .24f) * 6.5f,
                                hit.point,ForceMode.Impulse);
                    }
                }
            }
            else
            {
                b.position += b.direction * step;
                if (step >= remainingRange) b.stage = BulletStage.Miss;
            }
            bullet.Value = b;
        }
    }
}
