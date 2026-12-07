using Unity.Netcode;
using UnityEngine;

namespace HideAndSeek
{
    // These soft blinds and suspended loads change the view into a fixed work area.
    public sealed class StreetDisplay : MonoBehaviour
    {
        public Vector3 travel;
        public float shortestHeight = 1;
        public float period = 12;
        public float phaseOffset;
        public float swingDegrees;
        Vector3 origin;

        void Awake() => origin = transform.localPosition;

        void Update()
        {
            var net = NetworkManager.Singleton;
            double clock = net && net.IsListening ? net.ServerTime.Time : Time.timeAsDouble;
            float cycle = (float)((clock / period + phaseOffset) % 1);
            float travelFraction = Mathf.SmoothStep(0, 1, Mathf.PingPong(cycle * 2, 1) * 1.6f - .3f);
            transform.localPosition = origin + travel * travelFraction;
            transform.localScale = new Vector3(1, Mathf.Lerp(1, shortestHeight, travelFraction), 1);
            if (swingDegrees != 0)
                transform.localRotation = Quaternion.AngleAxis(Mathf.Sin(cycle*Mathf.PI*2)*swingDegrees,Vector3.right);
        }
    }
}
