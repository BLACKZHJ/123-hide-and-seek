using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace HideAndSeek
{
    public enum WaitingNotice : byte { None, Declined, Withdrawn, RosterChanged }

    public struct WaitingExplorer : INetworkSerializable, IEquatable<WaitingExplorer>
    {
        public ulong id;
        public StreetMap map;
        public Vector3 feet;
        public float yaw;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref id);
            s.SerializeValue(ref map);
            s.SerializeValue(ref feet);
            s.SerializeValue(ref yaw);
        }
        public bool Equals(WaitingExplorer other) => id == other.id && map == other.map &&
            feet.Equals(other.feet) && yaw.Equals(other.yaw);
    }

    public sealed partial class M1GameState
    {
        public readonly NetworkVariable<bool> waitingOpen = new(), voteOpen = new();
        public readonly NetworkVariable<int> waitingSession = new(), ballot = new();
        public readonly NetworkVariable<WaitingNotice> waitingNotice = new();
        public readonly NetworkVariable<StreetMap> proposedMap = new();
        public readonly NetworkVariable<ulong> proposedHunter = new();
        public readonly NetworkVariable<int> proposedGames = new();
        public NetworkList<WaitingExplorer> explorers;
        public NetworkList<ulong> consents;
        int proposedRound;
        public bool Intermission => !IsSolo && phase.Value==M1Phase.Result && !SeriesFinished;
        public static int MatchLength(int games) => games is 5 or 7 ? games : 3;
        public bool Waiting => waitingOpen.Value && phase.Value is (M1Phase.Lobby or M1Phase.Result or M1Phase.Aborted);

        public int ExplorerIndex(ulong id)
        {
            for (int i=0; i<explorers.Count; i++) if (explorers[i].id==id) return i;
            return -1;
        }
        static WaitingExplorer Arrival(ulong id, StreetMap map) => new() {
            id=id, map=map, feet=new Vector3(((int)(id%4)-1.5f)*.85f,.35f,StartZ-(id/4%2)*1.3f)
        };
        void AddExplorer(ulong id)
        {
            int host=ExplorerIndex(Unity.Netcode.NetworkManager.ServerClientId);
            var map=host>=0 ? explorers[host].map : StreetMap.ParcelStreet;
            explorers.Add(Arrival(id,map));
        }
        public void OpenWaiting()
        {
            if (!IsServer || IsSolo || Waiting || Intermission || phase.Value is not (M1Phase.Lobby or M1Phase.Result or M1Phase.Aborted)) return;
            waitingSession.Value++;
            waitingOpen.Value=true;
            waitingNotice.Value=WaitingNotice.None;
            explorers.Clear();
            foreach (var id in roster) AddExplorer(id);
        }
        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone)]
        public void ExploreMapRpc(int session, StreetMap map, RpcParams rpc=default)
        {
            if (!Waiting || session!=waitingSession.Value || map is not (StreetMap.Market or StreetMap.ParcelStreet)) return;
            int i=ExplorerIndex(rpc.Receive.SenderClientId);
            if (i>=0 && explorers[i].map!=map) explorers[i]=Arrival(rpc.Receive.SenderClientId,map);
        }
        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone, Delivery=RpcDelivery.Unreliable)]
        public void ExplorerPoseRpc(int session, StreetMap map, Vector3 feet, float yaw, RpcParams rpc=default)
        {
            if (!Waiting || session!=waitingSession.Value || !float.IsFinite(yaw) ||
                !float.IsFinite(feet.x) || !float.IsFinite(feet.y) || !float.IsFinite(feet.z) ||
                Mathf.Abs(feet.x)>20 || Mathf.Abs(feet.z)>54 || feet.y is < -3 or > 25) return;
            int i=ExplorerIndex(rpc.Receive.SenderClientId);
            if (i<0 || explorers[i].map!=map) return;
            var player=explorers[i];
            player.feet=feet;
            player.yaw=yaw;
            explorers[i]=player;
        }
        public void RequestStart(ulong chosen,int fromRound,StreetMap map,int games)
        {
            if (!IsServer || (!Waiting && !Intermission) || voteOpen.Value || roster.Count<2 || !roster.Contains(chosen)) return;
            if (phase.Value==M1Phase.Result && !SeriesFinished && roster.Contains(successor.Value)) chosen=successor.Value;
            proposedHunter.Value=chosen;
            if (!Intermission) proposedMap.Value=map;
            proposedRound=fromRound;
            proposedGames.Value=CanSetSeriesLength ? MatchLength(games) : seriesLength.Value;
            waitingNotice.Value=WaitingNotice.None;
            ballot.Value++;
            consents.Clear();
            consents.Add(Unity.Netcode.NetworkManager.ServerClientId);
            voteOpen.Value=true;
        }
        void CancelVote(WaitingNotice why)
        {
            if (!voteOpen.Value) return;
            voteOpen.Value=false;
            consents.Clear();
            waitingNotice.Value=why;
        }
        public void KickUnconfirmed(ulong id)
        {
            if (!IsServer || !Intermission || !voteOpen.Value || id==NetworkManager.LocalClientId ||
                !roster.Contains(id) || consents.Contains(id)) return;
            NetworkManager.DisconnectClient(id,"房主已将你移出本场比赛");
        }
        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone)]
        public void VoteRpc(int request,bool agree,RpcParams rpc=default)
        {
            ulong id=rpc.Receive.SenderClientId;
            if ((!Waiting && !Intermission) || !voteOpen.Value || ballot.Value!=request || !roster.Contains(id)) return;
            if (!agree)
            {
                if (!Intermission) CancelVote(id==Unity.Netcode.NetworkManager.ServerClientId ? WaitingNotice.Withdrawn : WaitingNotice.Declined);
                return;
            }
            if (!consents.Contains(id)) consents.Add(id);
            TryStartConfirmed();
        }
        void TryStartConfirmed()
        {
            if (consents.Count!=roster.Count || roster.Count<2) return;
            var ids=NetworkManager.ConnectedClientsIds.OrderBy(x=>x).ToArray();
            if (ids.Length!=roster.Count || !ids.All(consents.Contains))
            {
                if (!Intermission) CancelVote(WaitingNotice.RosterChanged);
                return;
            }
            voteOpen.Value=false;
            waitingOpen.Value=false;
            consents.Clear();
            explorers.Clear();
            var chosen=ids.Contains(proposedHunter.Value) ? proposedHunter.Value :
                ids.Contains(successor.Value) ? successor.Value : ids[0];
            BeginMatch(ids,chosen,proposedRound,proposedMap.Value,proposedGames.Value);
        }
    }
}
