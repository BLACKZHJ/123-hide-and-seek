using UnityEngine;

namespace HideAndSeek
{
    public sealed partial class M1GameState
    {
        public const float DashCooldown = 2f;
        const float DashImpulse = 10f;
        // Keep the owner's camera, aiming and touch queries clear of its own physics collider.
        const int DashingBodyLayer = 9;

        // The solo tutorial has one runner. PhysX keeps stepping while its lesson clock is paused.
        Vector3 lessonLinearVelocity, lessonAngularVelocity, lessonPendingForce, lessonPendingTorque;
        bool lessonBodyWasSleeping;

        void PauseTutorialDash(bool pause)
        {
            int index = IndexOf(hunter.Value == SoloRunner ? SoloHunter : SoloRunner);
            if (index < 0) return;
            var seat = seats[index];
            if (!motion.TryGetValue(seat.id, out var motor) || !motor.dashBody) return;
            var body = motor.dashBody;
            if (pause)
            {
                ReadDashPose(ref seat, body);
                seats[index] = seat;
                lessonLinearVelocity = body.linearVelocity;
                lessonAngularVelocity = body.angularVelocity;
                // A dash requested since the last physics step has an impulse still waiting to be applied.
                lessonPendingForce = body.GetAccumulatedForce();
                lessonPendingTorque = body.GetAccumulatedTorque();
                lessonBodyWasSleeping = body.IsSleeping();
                body.isKinematic = true;
            }
            else
            {
                body.isKinematic = false;
                body.linearVelocity = lessonLinearVelocity;
                body.angularVelocity = lessonAngularVelocity;
                body.AddForce(lessonPendingForce - body.GetAccumulatedForce());
                body.AddTorque(lessonPendingTorque - body.GetAccumulatedTorque());
                if (lessonBodyWasSleeping) body.Sleep();
            }
        }

        void LaunchDash(M1Seat seat, Vector2 move, float yaw)
        {
            var motor = motion[seat.id];
            motor.canRecoverDash = true;
            var body = motor.dashBody;
            if (!body)
            {
                if (seat.Possessing) body = props[seat.possessedProp - 1];
                else
                {
                    var source = models[seat.form].GetComponent<BoxCollider>();
                    var proxy = new GameObject("Mimic physics");
                    var box = proxy.AddComponent<BoxCollider>();
                    box.center = source.center;
                    box.size = source.size;
                    box.sharedMaterial = source.sharedMaterial;
                    body = proxy.AddComponent<Rigidbody>();
                    ConfigureBody(body, seat.form);
                }

                motor.dashBody = body;
                motor.originalLayer = body.gameObject.layer;
                motor.mounted = false;
                body.gameObject.layer = DashingBodyLayer;
                body.position = ModelOrigin(seat);
                body.rotation = seat.pose;
                body.GetComponent<Collider>().enabled = true;
                body.detectCollisions = true;
                body.isKinematic = false;
                body.linearVelocity = Vector3.up * motor.rise;
                body.angularVelocity = Vector3.zero;
                motor.rise = 0;
            }

            var input = move.sqrMagnitude > .001f ? move.normalized : Vector2.up;
            var forward = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y);
            var local = Quaternion.Inverse(body.rotation) * forward;
            var collider = body.GetComponent<BoxCollider>();
            var halfSize = collider.size * .5f;
            var offset = Vector3.Scale(halfSize, Random.insideUnitSphere * .45f);
            // Strike the trailing face off centre so the host rolls according to its shape.
            int axis = 0;
            for (int i = 1; i < 3; i++)
                if (Mathf.Abs(local[i]) > Mathf.Abs(local[axis])) axis = i;
            offset[axis] = -Mathf.Sign(local[axis]) * halfSize[axis];
            var point = body.position + body.rotation * (collider.center + offset);
            float angle = Random.Range(15f, 30f) * Mathf.Deg2Rad;
            var direction = forward * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            body.AddForceAtPosition(direction * (DashImpulse * Mathf.Sqrt(body.mass)), point, ForceMode.Impulse);
            motor.strikeDirection = forward;
            motor.strikeUntil = NetworkManager.ServerTime.Time + .72f;
        }

        void ReadDashPose(ref M1Seat seat, Rigidbody body)
        {
            seat.pose = body.rotation;
            var size = Size(seat);
            seat.position = body.position + seat.pose * (Vector3.up * size.y * .5f)
                - Vector3.up * HalfHeight(seat.pose, size);
            var bounded = seat.position;
            bounded.x = Mathf.Clamp(bounded.x, -WalkLimit, WalkLimit);
            bounded.z = Mathf.Clamp(bounded.z, 2 - StreetHalfLength, StreetHalfLength - 2);
            if (bounded.y < LowestFloor - .06f) bounded.y = LowestFloor;
            if (bounded == seat.position) return;

            var correction = bounded - seat.position;
            var velocity = body.linearVelocity;
            for (int i = 0; i < 3; i++)
                if (correction[i] * velocity[i] < 0) velocity[i] = 0;
            body.linearVelocity = velocity;
            body.position += correction;
            seat.position = bounded;
        }

        void StopDash(ref M1Seat seat)
        {
            if (!motion.TryGetValue(seat.id, out var motor) || !motor.dashBody) return;
            var body = motor.dashBody;
            ReadDashPose(ref seat, body);
            motor.dashBody = null;
            body.gameObject.layer = motor.originalLayer;
            if (seat.Possessing)
            {
                DriveProp(seat);
                return;
            }
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
        }

        void RecoverDash(ref M1Seat seat, float yaw)
        {
            StopDash(ref seat);
            var upright = seat;
            upright.yaw = Mathf.Repeat(yaw, 360);
            upright.pose = Quaternion.Euler(0, upright.yaw, 0);
            // In a tight space the runner can move clear and press R again.
            if (!Fits(upright, upright.position)) return;
            seat = upright;
            motion[seat.id].canRecoverDash = false;
            if (seat.Possessing) DriveProp(seat);
        }

        void StopAllDashes()
        {
            foreach (var member in seats)
            {
                var seat = member;
                StopDash(ref seat);
            }
        }
    }
}
