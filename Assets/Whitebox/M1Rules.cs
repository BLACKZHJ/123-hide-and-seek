using UnityEngine;

namespace HideAndSeek
{
    [CreateAssetMenu(menuName = "Hide and Seek/M1 Rules")]
    public sealed class M1Rules : ScriptableObject
    {
        public const float CountGoalSeconds = 60;
        public static int MaxStartingRound => Mathf.CeilToInt(CountGoalSeconds / MinCountSeconds);
        public const float MinCountSeconds = 5;
        public const float SprintMultiplier = 1.6f;
        public const float WatchMultiplier = 3;
        [Min(0.1f)] public float turnSeconds = 1;
        [Min(0.1f)] public float moveSpeed = 4;
        [Min(.1f)] public float hunterMoveSpeed = 4.5f;
        [Min(.1f)] public float jumpSpeed = 8.2f;
        [Min(.1f)] public float gravity = 20;
        public const float PossessRange = 12f;
        public const float MinPossessCooldown = 3f;
        public static float PossessCooldown(float distance) => Mathf.Clamp(distance, MinPossessCooldown, PossessRange);
        [Min(.1f)] public float shotCooldown = .5f;
    }
}
