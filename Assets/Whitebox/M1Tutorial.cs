using System.Collections.Generic;
using UnityEngine;

namespace HideAndSeek
{
    public enum TutorialStep { None, Jump, Approach, Possess, Recharge, Dash, Recover, LockHide, Hidden, Patrol, AmbushSetup, Observe, Blocked, Ambush, StrikeWon, Reach, Count, Scan, Shoot, Caught, Defend, Complete }

    public sealed partial class M1GameState
    {
        // The street-side display beside the north fruit stall in LanternMarket.
        static readonly Vector3 FruitDisplay = new(7.6f, 0, 30.4f);
        static readonly Vector3 BasketStart = new(4.2f, 0, 21.6f);
        static readonly Vector3 LooseMelonStart = new(4.2f, 0, 27.4f);
        static readonly Vector3 CounterMelon = new(-.35f, 1.08f, 25.85f);
        public Vector3 HidePosition => new(3.7f, 0, 30.6f);
        
        const string TouchCompleteKey = "matchCourseRunnerV3";
        const string RunnerCompleteKey = "matchCourseRunnerAmbush";
        public static bool TouchLessonCompleted => PlayerPrefs.GetInt(TouchCompleteKey) == 1;
        const string OfficerCompleteKey = "matchCourseOfficerV2";
        public static bool RunnerLessonCompleted => PlayerPrefs.GetInt(RunnerCompleteKey) == 1;
        public static bool OfficerLessonCompleted => PlayerPrefs.GetInt(OfficerCompleteKey) == 1;
        // Open lane within the outer radar ring of each fruit-stall candidate.
        static readonly Vector3 PracticeScanStart = new(2.1f, 0, -2.7f);
        public TutorialStep Lesson { get; private set; }
        public bool InTutorial => Lesson != TutorialStep.None;
        public bool DirectOfficerPractice { get; private set; }
        bool lessonPaused;
        public bool LessonPaused
        {
            get => lessonPaused;
            set
            {
                if (lessonPaused == value) return;
                lessonPaused = value;
                if (IsServer) PauseTutorialDash(value);
            }
        }
        readonly List<int> lessonGoods = new();
        int lessonMelon;
        M1Seat droppedBasket;
        M1Seat hiddenRunner;
        float hiddenCount, turnAt, drillTime;
        public int AmbushRetries { get; private set; }
        // Rehearse on the clear counting lane irrespective of the player's chosen hiding spot.
        void StageAmbush(bool facing)
        {
            int i = IndexOf(SoloRunner);
            var s = hiddenRunner;
            s.position = Mark + Vector3.back * 2;
            s.pose = Quaternion.identity;
            s.yaw = 0;
            s.locked = true;
            s.watchDashSpent = false;
            s.dashReadyAt = 0;
            seats[i] = s;
            DriveProp(s);
            PlaceHunter(false);
            int h = IndexOf(hunter.Value);
            var officer = seats[h];
            officer.position = Mark;
            officer.yaw = facing ? 180 : 0;
            officer.pose = Quaternion.Euler(0, officer.yaw, 0);
            seats[h] = officer;
            inputs.Remove(officer.id);
            Physics.SyncTransforms();
        }
        float caughtTime;
        public float ShellHintUntil { get; private set; }
        public Vector3 MelonPosition => props[lessonMelon].worldCenterOfMass;

        public void BeginTutorial(bool startAsOfficer = false)
        {
            if (!IsSolo || phase.Value is not (M1Phase.Lobby or M1Phase.Result)) return;
            DirectOfficerPractice = startAsOfficer;
            hiddenRunner = default;
            turnAt = 0;
            AmbushRetries = 0;
            ShellHintUntil = 0;
            Lesson = startAsOfficer ? TutorialStep.Count : TutorialStep.Jump;
            LessonPaused = false;
            soloControlled = startAsOfficer ? SoloHunter : SoloRunner;
            if (startAsOfficer)
                droppedBasket = new M1Seat { position = BasketStart, pose = Quaternion.identity };
            BeginMatch(new[] { SoloRunner, SoloHunter }, SoloHunter, 1, StreetMap.Market, 2);
        }

        public void BeginAmbushLesson()
        {
            if (!IsSolo || phase.Value is not (M1Phase.Lobby or M1Phase.Result)) return;
            if (phase.Value == M1Phase.Result) SetPhase(M1Phase.Lobby, 0);
            DirectOfficerPractice = false;
            LessonPaused = false;
            Lesson = TutorialStep.AmbushSetup;
            AmbushRetries = 0;
            drillTime = 0;
            soloControlled = SoloRunner;
            BeginMatch(new[] { SoloRunner, SoloHunter }, SoloHunter, 1, StreetMap.Market, 1);
        }

        public void BeginTutorialHunt()
        {
            if (Lesson != TutorialStep.StrikeWon || phase.Value != M1Phase.Result || !touchWin.Value) return;
            Lesson = TutorialStep.Count;
            LessonPaused = false;
            soloControlled = successor.Value;
            BeginMatch(new[] { SoloRunner, SoloHunter }, soloControlled, 1, StreetMap.Market, 2);
        }

        void RestartOfficerCount()
        {
            Lesson = TutorialStep.Count;
            ShellHintUntil = 0;
            BeginMatch(new[] { SoloRunner, SoloHunter }, soloControlled, 1, StreetMap.Market, 2);
        }

        public void RetryTutorialReach()
        {
            if (Lesson != TutorialStep.Reach || phase.Value != M1Phase.Result || touchWin.Value || !hiddenRunner.Possessing) return;
            LessonPaused = false;
            SetPhase(M1Phase.Lobby, 0);
            BeginMatch(new[] { SoloRunner, SoloHunter }, SoloHunter, 2, StreetMap.Market, 2);
            bankedCount.Value = hiddenCount;
        }

        static void RecordLessonCompletion(string key)
        {
            if (PlayerPrefs.GetInt(key) == 1) return;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }

        public void PracticeAfterTutorial(StreetMap map, int games)
        {
            if (phase.Value != M1Phase.Result || (Lesson != TutorialStep.Complete && Lesson != TutorialStep.StrikeWon &&
                !(Lesson == TutorialStep.Reach && touchWin.Value))) return;
            DirectOfficerPractice = false;
            Lesson = TutorialStep.None;
            soloControlled = SoloRunner;
            // Start an independent series with fresh scores.
            SetPhase(M1Phase.Lobby, 0);
            BeginSolo(map, games);
        }

        void PrepareLesson()
        {
            lessonGoods.Clear();
            lessonMelon = -1;
            for (int i = 0; i < props.Count; i++)
            {
                if (propKinds[i] == (int)StreetForm.Watermelon &&
                    (startingPoses[i].position - CounterMelon).sqrMagnitude < .02f)
                {
                    PlaceLessonProp(i, HidePosition + new Vector3(.96f, 0, .25f));
                    lessonGoods.Add(i);
                    continue;
                }
                if ((startingPoses[i].position - FruitDisplay).sqrMagnitude > 4f) continue;
                if ((StreetForm)propKinds[i] is not (StreetForm.Watermelon or StreetForm.DialScale)) continue;
                lessonGoods.Add(i);
                if (lessonMelon < 0 && propKinds[i] == (int)StreetForm.Watermelon) lessonMelon = i;
                Vector3 at;
                if (i == lessonMelon) at = Lesson == TutorialStep.Count ? HidePosition : LooseMelonStart;
                else if (propKinds[i] == (int)StreetForm.Watermelon) at = HidePosition + new Vector3(-.96f, 0, .25f);
                else at = HidePosition + new Vector3(1.45f, 0, 1.2f);
                PlaceLessonProp(i, at);
            }
            if (lessonMelon < 0)
            {
                Debug.LogError("Tutorial fruit display is missing its watermelon.");
                SetPhase(M1Phase.Aborted, 0);
                return;
            }
            int index = IndexOf(hunter.Value == SoloHunter ? SoloRunner : SoloHunter);
            Physics.SyncTransforms();
            var runner = seats[index];
            runner.form = (int)StreetForm.WickerBasket;
            runner.position = BasketStart;
            seats[index] = runner;
            if (Lesson is TutorialStep.Count or TutorialStep.Reach)
            {
                runner.position = droppedBasket.position;
                runner.pose = droppedBasket.pose;
                runner.yaw = droppedBasket.yaw;
                if (Lesson == TutorialStep.Reach)
                {
                    var restored = hiddenRunner;
                    restored.ready = runner.ready;
                    restored.possessedProp = lessonMelon + 1;
                    restored.locked = false;
                    restored.dashReadyAt = 0;
                    shells.Add(runner);
                    seats[index] = restored;
                    DriveProp(restored);
                }
                else
                {
                    int target = lessonGoods[Random.Range(0, lessonGoods.Count)];
                    CommitPossession(index, runner, PossessionAt(runner, target));
                }
            }
        }

        void PlaceLessonProp(int index, Vector3 at)
        {
            var body = props[index];
            body.position = at;
            body.transform.position = at;
            body.Sleep();
            propPoses[index] = new StreetPose(at, body.rotation);
        }

        bool LessonAllowsProp(int i) => !InTutorial || (Lesson is (TutorialStep.Approach or TutorialStep.Possess) && i == lessonMelon);

        void PatrolFruitStall()
        {
            var officer = seats[IndexOf(hunter.Value)];
            bool inspectShell = remaining.Value > watchDuration * .5f;
            var subject = inspectShell ? droppedBasket.position : hiddenRunner.position;
            // Stay in the open aisle, even if the player possessed the melon from behind the counter.
            Vector3 destination = inspectShell
                ? new Vector3(Mathf.Clamp(subject.x, 3.4f, 4.4f), 0, Mathf.Clamp(subject.z, 21.8f, 29.2f))
                : HidePosition + new Vector3(0, 0, -1.25f);
            if (inspectShell && officer.position.z > 32.3f) destination = new Vector3(3.5f, 0, 31.7f);
            var delta = destination - officer.position;
            bool walking = delta.x * delta.x + delta.z * delta.z > .09f;
            if (!walking) delta = subject - officer.position;
            float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            inputs[hunter.Value] = (walking ? Vector2.up : Vector2.zero, yaw, Time.unscaledTimeAsDouble);
        }

        // Return true while a teaching action owns the clock. Movement, projectiles
        // and detection still use the ordinary fixed-step simulation above this hook.
        bool TickLesson()
        {
            var stage = phase.Value;
            switch (Lesson)
            {
                case TutorialStep.Jump:
                    return true;
                case TutorialStep.Approach:
                case TutorialStep.Possess:
                    var runner = seats[IndexOf(SoloRunner)];
                    if (runner.possessedProp == lessonMelon + 1) Lesson = TutorialStep.Recharge;
                    else if ((runner.position - MelonPosition).sqrMagnitude < 4.6f * 4.6f)
                        Lesson = TutorialStep.Possess;
                    return true;
                case TutorialStep.Recharge:
                    if (PossessionCooldownRemaining(seats[IndexOf(SoloRunner)]) > 0) return false;
                    Lesson = TutorialStep.Dash;
                    return true;
                case TutorialStep.Dash:
                    if (motion[SoloRunner].canRecoverDash) Lesson = TutorialStep.Recover;
                    return true;
                case TutorialStep.Recover:
                    if (!motion[SoloRunner].canRecoverDash) Lesson = TutorialStep.LockHide;
                    return true;
                case TutorialStep.LockHide:
                case TutorialStep.Hidden:
                    if (stage == M1Phase.Count)
                    {
                        var melon = seats[IndexOf(SoloRunner)];
                        if (!melon.locked) Lesson = TutorialStep.LockHide;
                        else
                        {
                            Lesson = TutorialStep.Hidden;
                            if (turnAt == 0) turnAt = Mathf.Max(CountElapsed, M1Rules.MinCountSeconds) + Random.Range(8f, 11f);
                            if (CountElapsed >= turnAt)
                            {
                                hiddenRunner = melon;
                                droppedBasket = shells[0];
                                hiddenCount = TotalCount;
                                endCountRequested = true;
                            }
                        }
                        return Lesson != TutorialStep.Hidden;
                    }
                    if (stage == M1Phase.Watch)
                    {
                        Lesson = TutorialStep.Patrol;
                        PatrolFruitStall();
                    }
                    break;
                case TutorialStep.AmbushSetup:
                    int i = IndexOf(SoloRunner);
                    var trainee = seats[i];
                    CommitPossession(i, trainee, PossessionAt(trainee, lessonMelon));
                    hiddenRunner = seats[i];
                    watchDuration = M1Rules.MinCountSeconds * M1Rules.WatchMultiplier;
                    SetPhase(M1Phase.Watch, watchDuration);
                    StageAmbush(true);
                    Lesson = TutorialStep.Observe;
                    return true;
                case TutorialStep.Observe:
                    return true;
                case TutorialStep.Blocked:
                    drillTime += Time.fixedDeltaTime;
                    if (drillTime >= 1.4f) { StageAmbush(false); Lesson = TutorialStep.Ambush; }
                    return true;
                case TutorialStep.Ambush:
                    if (seats[IndexOf(SoloRunner)].watchDashSpent && !motion[SoloRunner].dashBody)
                    {
                        AmbushRetries++;
                        StageAmbush(false);
                    }
                    return true;
                case TutorialStep.Patrol:
                case TutorialStep.Reach:
                    if (stage == M1Phase.Watch) PatrolFruitStall();
                    if (stage == M1Phase.Count) Lesson = TutorialStep.Reach;
                    break;
                case TutorialStep.Count:
                    if (stage == M1Phase.Watch) Lesson = TutorialStep.Scan;
                    if (CanEndCount && !endCountRequested) return true;
                    break;
                case TutorialStep.Scan:
                    if (EchoMatch == match.Value && EchoRound == round.Value && EchoDetected)
                        Lesson = TutorialStep.Shoot;
                    else if (energy.Value < ScanCost) RestartOfficerCount();
                    return true;
                case TutorialStep.Shoot:
                    if (captureSerial.Value == 0 && energy.Value < ShotCost && bullet.Value.stage != BulletStage.Flying && !queuedAim.HasValue)
                    {
                        RestartOfficerCount();
                        return true;
                    }
                    if (captureSerial.Value > 0)
                    {
                        Lesson = TutorialStep.Caught;
                        caughtTime = 0;
                    }
                    return true;
                case TutorialStep.Caught:
                    caughtTime += Time.fixedDeltaTime;
                    if (caughtTime >= 1.5f)
                    {
                        // Fast-forward empty patrol time; use the normal respawn and win checks.
                        bankedCount.Value = M1Rules.CountGoalSeconds - M1Rules.MinCountSeconds;
                        Lesson = TutorialStep.Defend;
                        SetPhase(M1Phase.TurnAway, rules.turnSeconds);
                    }
                    return true;
            }
            return false;
        }

        void CheckLessonShell(Vector3 origin, Vector3 direction, float reach)
        {
            if (Lesson != TutorialStep.Shoot || shells.Count == 0) return;
            var shell = shells[0];
            Quaternion inverse = Quaternion.Inverse(shell.pose);
            var ray = new Ray(inverse * (origin - Center(shell, shell.position)), inverse * direction);
            if (new Bounds(Vector3.zero, Size(shell)).IntersectRay(ray, out float distance) && distance <= reach)
                ShellHintUntil = Time.time + 3;
        }
    }
}
