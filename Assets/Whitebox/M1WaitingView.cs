using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HideAndSeek
{
    public sealed partial class M1View
    {
        readonly Dictionary<ulong,GameObject> visitors = new();
        CharacterController walker;
        bool exploring;
        StreetMap visitedMap;
        int shownBallot;
        float verticalSpeed, nextPose;

        void EndExploration()
        {
            foreach (var avatar in visitors.Values) Destroy(avatar);
            visitors.Clear();
            if (walker) { walker.enabled=false; Destroy(walker.gameObject); }
            walker=null;
            exploring=false;
            visitedMap=StreetMap.Random;
            shownBallot=0;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        void ExploreWaiting(M1GameState game)
        {
            if (!exploring)
            {
                exploring=true;
                ClearGear();
                ClearShotEffects();
                HighlightProp(null);
                foreach (var body in bodies) if (body) body.SetActive(false);
                if (hand) hand.SetActive(false);
                lastPhase=M1Phase.Lobby;
                if (Application.isFocused) Resume();
            }
            var keyboard=Keyboard.current;
            if ((game.voteOpen.Value && shownBallot!=game.ballot.Value) || keyboard?.escapeKey.wasPressedThisFrame==true)
            {
                shownBallot=game.ballot.Value;
                Cursor.lockState=CursorLockMode.None;
            }
            Cursor.visible=!Captured;
            int i=game.ExplorerIndex(room.net.LocalClientId);
            if (i<0) return;
            var me=game.explorers[i];
            if (!SceneManager.GetSceneByName(StreetMaps.Scene(me.map)).isLoaded) return;
            if (!walker || visitedMap!=me.map)
            {
                if (!walker)
                {
                    walker=new GameObject("Waiting lobby visitor").AddComponent<CharacterController>();
                    walker.radius=.3f;
                    walker.height=1.72f;
                    walker.center=Vector3.up*.86f;
                    walker.stepOffset=.32f;
                }
                walker.enabled=false;
                walker.transform.position=me.feet;
                walker.enabled=true;
                visitedMap=me.map;
                yaw=me.yaw;
                pitch=0;
                verticalSpeed=0;
                nextPose=0;
            }
            bool input=((Captured && Application.isFocused) || M1Smoke.SimulatedMouse) && keyboard!=null;
            Vector3 velocity=Vector3.zero;
            if (input)
            {
                Vector2 look=Mouse.current?.delta.ReadValue() ?? Vector2.zero;
                yaw+=look.x*room.Sensitivity;
                pitch=Mathf.Clamp(pitch-look.y*room.Sensitivity,-75,75);
                var move=new Vector3((keyboard.dKey.isPressed?1:0)-(keyboard.aKey.isPressed?1:0),0,
                    (keyboard.wKey.isPressed?1:0)-(keyboard.sKey.isPressed?1:0));
                velocity=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(move,1)*(keyboard.shiftKey.isPressed?7:4.5f);
            }
            if (walker.isGrounded && verticalSpeed<0) verticalSpeed=-2;
            if (input && walker.isGrounded && keyboard.spaceKey.wasPressedThisFrame) verticalSpeed=7;
            verticalSpeed-=20*Time.deltaTime;
            walker.Move((velocity+Vector3.up*verticalSpeed)*Time.deltaTime);
            var feet=walker.transform.position;
            eye.transform.SetPositionAndRotation(feet+Vector3.up*1.59f,Quaternion.Euler(pitch,yaw,0));
            if (Time.unscaledTime>=nextPose)
            {
                if (Vector3.Distance(me.feet,feet)>.025f || Mathf.Abs(Mathf.DeltaAngle(me.yaw,yaw))>.5f)
                    game.ExplorerPoseRpc(game.waitingSession.Value,me.map,feet,yaw);
                nextPose=Time.unscaledTime+.1f;
            }
            removedVisitors.Clear();
            foreach (var entry in visitors)
                if (game.ExplorerIndex(entry.Key)<0) removedVisitors.Add(entry.Key);
            foreach (var id in removedVisitors)
            {
                Destroy(visitors[id]);
                visitors.Remove(id);
            }
            foreach (var other in game.explorers)
            {
                if (other.id==me.id) continue;
                if (!visitors.TryGetValue(other.id,out var avatar))
                {
                    if (other.map!=me.map) continue;
                    avatar=PolicePart(policeBody);
                    avatar.name="等待大厅 P"+(other.id+1);
                    avatar.transform.position=other.feet;
                    visitors.Add(other.id,avatar);
                }
                avatar.SetActive(other.map==me.map);
                if (!avatar.activeSelf) continue;
                avatar.transform.position=Vector3.Lerp(avatar.transform.position,other.feet,1-Mathf.Exp(-18*Time.deltaTime));
                avatar.transform.rotation=Quaternion.Euler(0,other.yaw,0);
            }
        }
        readonly List<ulong> removedVisitors = new();
    }
}
