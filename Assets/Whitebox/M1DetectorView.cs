using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HideAndSeek
{
    public sealed partial class M1View
    {
        const float WorldSweepDuration = .62f;
        const float CenterCrossing = .12f, RingInterval = .24f, DisplayDuration = M1GameState.ScanDuration;
        Transform remotePistol, remoteRadio;
        public bool RadarSelected { get; private set; }
        bool predictingEquipment, hadWatchInput;
        float radarRaise;
        AudioClip echoSendCue, echoHitCue, echoMissCue;
        Mesh echoTriangle;
        Material sweepMaterial;
        UniversalAdditionalCameraData echoCameraData;
        CameraOverrideOption savedDepthOption;
        int lastEchoSerial;
        float echoStartedAt = float.NegativeInfinity;
        Vector3 echoOrigin;
        uint radarContacts;
        int nextCrossing;

        static AudioClip EchoSound(string name, float fromHz, float toHz, float seconds)
        {
            const int rate = 22050;
            int toneLength = Mathf.RoundToInt(rate * seconds);
            var samples = new float[toneLength];
            for (int i = 0; i < toneLength; i++)
            {
                float t = (float)i / rate;
                float phase = 2 * Mathf.PI * (fromHz * t + .5f * (toHz - fromHz) * t * t / seconds);
                float envelope = Mathf.Sin(Mathf.PI * t / seconds) * Mathf.Exp(-2f * t / seconds);
                float value = (.87f * Mathf.Sin(phase) + .19f * Mathf.Sin(1.5f * phase)) * envelope;
                samples[i] = value;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void StopEcho()
        {
            echoStartedAt = float.NegativeInfinity;
            ReleaseEchoDepth();
        }

        void ReleaseEchoDepth()
        {
            if (echoCameraData) echoCameraData.requiresDepthOption = savedDepthOption;
            echoCameraData = null;
        }

        void ClearGear()
        {
            if (remotePistol) remotePistol.gameObject.SetActive(false);
            if (remoteRadio) remoteRadio.gameObject.SetActive(false);
            HideRadio();
            RadarSelected = predictingEquipment = false;
            hadWatchInput = false;
            radarRaise = 0;
            lastEchoSerial = 0;
            StopEcho();
        }

        void UpdateRemoteGear(M1GameState game, bool hunter)
        {
            int officerIndex = hunter ? -1 : game.IndexOf(game.hunter.Value);
            if (officerIndex < 0)
            {
                if (remotePistol) remotePistol.gameObject.SetActive(false);
                if (remoteRadio) remoteRadio.gameObject.SetActive(false);
                return;
            }
            if (!remotePistol && policeSidearm)
            {
                remotePistol = PolicePart(policeSidearm).transform;
                remotePistol.SetParent(transform, false);
            }
            if (!remoteRadio) remoteRadio = MakeRemoteRadio();
            var officer = game.seats[officerIndex];
            var rot = M1GameState.Rotation(officer);
            bool radar = game.RadarEquipped;
            if (remotePistol)
            {
                remotePistol.gameObject.SetActive(true);
                Vector3 offset = radar ? new(.22f,.89f,.045f) : new(.112f,1.28f,.346f);
                remotePistol.SetPositionAndRotation(officer.position + rot * offset,
                    radar ? rot * Quaternion.Euler(85,0,-7) : rot);
            }
            remoteRadio.gameObject.SetActive(true);
            Vector3 radioOffset = radar ? new(-.213f,1.24f,.327f) : new(-.22f,.88f,.04f);
            remoteRadio.SetPositionAndRotation(officer.position + rot * radioOffset,
                rot * (radar ? Quaternion.Euler(-12,12,7) : Quaternion.Euler(0,80,-5)));
        }

        bool ReadEquipment(M1GameState game, Keyboard keyboard, Mouse mouse)
        {
            bool selected = RadarSelected;
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) selected = false;
            else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) selected = true;
            else if (mouse != null && mouse.scroll.ReadValue().y != 0) selected = !selected;
            if (RadarSelected == selected) return false;
            RadarSelected = selected;
            // Keep consecutive wheel steps responsive while ordered equip requests travel to the host.
            predictingEquipment = !game.IsServer;
            game.EquipRpc(game.match.Value,game.round.Value,selected);
            return true;
        }

        void UpdateGear(M1GameState game, bool hunter, bool canUse, Keyboard keyboard, Mouse mouse)
        {
            UpdateRemoteGear(game,hunter);
            if (hand) hand.SetActive(hunter);
            var phase = game.phase.Value;
            bool canSelect = hunter && canUse && (phase is M1Phase.Count or M1Phase.Watch);
            if (!canSelect) predictingEquipment = false;
            if (!predictingEquipment) RadarSelected = game.RadarEquipped;
            bool switched = canSelect && ReadEquipment(game,keyboard,mouse);
            bool watchInput = canSelect && phase == M1Phase.Watch;
            bool canClick = watchInput && hadWatchInput && !switched;
            hadWatchInput = watchInput;
            radarRaise = hunter ? Mathf.MoveTowards(radarRaise,RadarSelected ? 1 : 0,Time.unscaledDeltaTime * 7) : 0;
            if (!hunter || phase != M1Phase.Watch)
            {
                lastEchoSerial = game.EchoSerial;
                StopEcho();
                if (hunter && canUse) UpdateRadio(float.PositiveInfinity);
                else HideRadio();
                return;
            }
            if (canClick && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                if (!RadarSelected) game.ShootRpc(game.match.Value,game.round.Value,yaw,pitch);
                else if (game.EchoCooldownRemaining <= 0) game.UseEchoRpc(game.match.Value,game.round.Value,yaw);
            }

            if (lastEchoSerial != game.EchoSerial)
            {
                lastEchoSerial = game.EchoSerial;
                if (game.EchoMatch == game.match.Value && game.EchoRound == game.round.Value)
                {
                    echoStartedAt = Time.unscaledTime;
                    echoOrigin = eye.transform.position - Vector3.up * 1.15f;
                    radarContacts = game.RadarContacts;
                    nextCrossing = 0;
                    Sound(echoSendCue, eye.transform.position, false);
                }
            }
            float elapsed = Time.unscaledTime - echoStartedAt;
            if (elapsed < .82f) DrawWorldSweep(elapsed);
            else ReleaseEchoDepth();
            if (canUse) UpdateRadio(elapsed);
            else HideRadio();
            while (nextCrossing < 4 && elapsed >= CenterCrossing + nextCrossing * RingInterval && elapsed < DisplayDuration)
            {
                var ring = (RadarRing)nextCrossing++;
                uint mask = M1GameState.RadarContactBit(ring) * (ring == RadarRing.Center ? 1u : 255u);
                if ((radarContacts & mask) != 0) Sound(echoHitCue, eye.transform.position, false);
                if (ring == RadarRing.Outer && radarContacts == 0) Sound(echoMissCue, eye.transform.position, false);
            }
        }

        void DrawWorldSweep(float elapsed)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (!echoTriangle)
            {
                var shader = Resources.Load<Shader>("StreetEchoSweep");
                sweepMaterial = new Material(shader);
                echoTriangle = new Mesh { name = "Echo screen triangle" };
                echoTriangle.vertices = new[] { new Vector3(-1,-1), new Vector3(3,-1), new Vector3(-1,3) };
                echoTriangle.triangles = new[] { 0, 1, 2 };
                echoTriangle.UploadMeshData(true);
            }
            if (!echoCameraData)
            {
                echoCameraData = eye.GetUniversalAdditionalCameraData();
                savedDepthOption = echoCameraData.requiresDepthOption;
                echoCameraData.requiresDepthOption = CameraOverrideOption.On;
            }
            sweepMaterial.SetVector("_EchoOrigin", echoOrigin);
            sweepMaterial.SetFloat("_EchoRange", M1GameState.EchoRange);
            sweepMaterial.SetFloat("_EchoRadius", elapsed / WorldSweepDuration * M1GameState.EchoRange);
            sweepMaterial.SetFloat("_EchoOpacity", Mathf.Clamp01((.82f - elapsed) / .17f));
            var draw = new RenderParams(sweepMaterial) { camera = eye, layer = eye.gameObject.layer,
                worldBounds = new Bounds(eye.transform.position, Vector3.one * 16), receiveShadows = false,
                shadowCastingMode = ShadowCastingMode.Off, lightProbeUsage = LightProbeUsage.Off };
            var inFrontOfEye = eye.transform.position + eye.transform.forward;
            Graphics.RenderMesh(draw, echoTriangle, 0, Matrix4x4.Translate(inFrontOfEye));
        }

    }
}
