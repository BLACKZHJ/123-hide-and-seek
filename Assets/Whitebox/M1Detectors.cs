using Unity.Netcode;
using UnityEngine;

namespace HideAndSeek
{
    public enum RadarRing : byte { Center, Inner, Middle, Outer }

    public sealed partial class M1GameState
    {
        public const int EnergyCapacity = 450, ShotCost = 15, ScanCost = 50;
        public const float CountRecharge = 30, WatchRecharge = 6, ScanDuration = 2.45f;
        public const float EchoRange = 36f;
        public readonly NetworkVariable<float> energy = new();
        readonly NetworkVariable<float> echoCooldown = new();
        readonly NetworkVariable<bool> radarEquipped = new();
        public bool RadarEquipped => radarEquipped.Value;
        public float EchoCooldownRemaining => echoCooldown.Value;

        // The hunter receives only the occupied cells, as a snapshot at scan time.
        uint lastRadarContacts;
        public uint RadarContacts => IsSpawned && phase.Value == M1Phase.Watch &&
            EchoMatch == match.Value && EchoRound == round.Value && ControlledSeat == hunter.Value
            ? lastRadarContacts : 0u;
        public bool EchoDetected => RadarContacts != 0;
        public int EchoSerial { get; private set; }
        public int EchoMatch { get; private set; }
        public int EchoRound { get; private set; }

        // Bit zero covers the entire centre. The other rings have eight bits each,
        // starting at world +Z and proceeding clockwise in 45 degree steps.
        public static uint RadarContactBit(RadarRing ring, int sector = 0)
        {
            if (ring == RadarRing.Center) return 1u;
            return 1u << (1 + ((int)ring - 1) * 8 + sector);
        }

        static uint RadarContact(Vector3 offset)
        {
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared > EchoRange * EchoRange) return 0;
            if (distanceSquared <= 5f * 5f) return RadarContactBit(RadarRing.Center);
            RadarRing ring = distanceSquared <= 10f * 10f ? RadarRing.Inner :
                distanceSquared < 20f * 20f ? RadarRing.Middle : RadarRing.Outer;
            float bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            int sector = (Mathf.FloorToInt(bearing / 45f + .5f) + 8) % 8;
            return RadarContactBit(ring, sector);
        }

        bool CurrentHunterRequest(int epoch, int cycle, ulong sender) =>
            epoch == match.Value && cycle == round.Value && (IsSolo ? ControlledSeat : sender) == hunter.Value;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void EquipRpc(int epoch, int cycle, bool radar, RpcParams rpc = default)
        {
            if (CurrentHunterRequest(epoch, cycle, rpc.Receive.SenderClientId) &&
                phase.Value is (M1Phase.Count or M1Phase.Watch) && !(InTutorial && LessonPaused))
                radarEquipped.Value = radar;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void UseEchoRpc(int epoch, int cycle, float yaw, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!CurrentHunterRequest(epoch, cycle, sender) || phase.Value != M1Phase.Watch ||
                !RadarEquipped || EchoCooldownRemaining > 0 || energy.Value < ScanCost || queuedAim.HasValue ||
                !float.IsFinite(yaw) || (InTutorial && (LessonPaused || Lesson is not (TutorialStep.Scan or TutorialStep.Shoot)))) return;

            energy.Value -= ScanCost;
            echoCooldown.Value = ScanDuration;
            var origin = seats[IndexOf(hunter.Value)].position;
            uint contacts = 0;
            foreach (var seat in seats)
            {
                if (seat.id == hunter.Value || seat.captured) continue;
                contacts |= RadarContact(seat.position - origin);
            }
            EchoResultRpc(epoch, cycle, contacts, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void EchoResultRpc(int epoch, int cycle, uint contacts, RpcParams rpc = default)
        {
            if (epoch != match.Value || cycle != round.Value || phase.Value != M1Phase.Watch ||
                ControlledSeat != hunter.Value) return;
            EchoMatch = epoch;
            EchoRound = cycle;
            lastRadarContacts = contacts;
            EchoSerial++;
        }
    }
}
