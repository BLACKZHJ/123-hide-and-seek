using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HideAndSeek
{
    public sealed partial class M1Room
    {
        static readonly Color Ink = new Color32(24,58,53,255);
        static readonly Color Pine = new Color32(25,78,67,255);
        static readonly Color Jade = new Color32(42,101,85,255);
        static readonly Color Paper = new Color32(249,243,222,255);
        static readonly Color Kraft = new Color32(224,213,184,255);
        static readonly Color Orange = new Color32(248,168,81,255);
        static readonly Color Muted = new Color32(72,93,81,255);
        readonly List<Texture2D> swatches = new();
        enum Icon { Pistol, Parcel = 3, Cone, Bin, Crate, Eye, ClosedEye, Lock, Possess,
            Reload, Timer, Flag, Trophy, Mouse, Person, Group, Network, Settings, Volume, Guide,
            Back, Play, Badge, Target, Supply, Wheel, Link, Cross, Unlock, Move }
        Texture2D icons;
        GUIStyle amount, activeAmount;
        GUISkin streetSkin;
        GUIStyle headline, sign, note, creamText, boldInk, clockText, primary, quiet, resultText;
        enum MenuPage { Home, Lessons, Solo, Private, Lan, Settings }
        MenuPage page;
        bool guideOpen;
        Vector2 guideScroll;
        internal void ShowGuide()
        {
            guideOpen=true;
            guideScroll=Vector2.zero;
        }

        Texture2D Swatch(Color color)
        {
            var t=new Texture2D(1,1);
            t.SetPixel(0,0,color);
            t.Apply(false,true);
            swatches.Add(t);
            return t;
        }

        GUIStyle Type(int size, Color color, bool bold=false)
        {
            var style=new GUIStyle {font=font,fontSize=size,alignment=TextAnchor.MiddleLeft,
                fontStyle=bold ? FontStyle.Bold : FontStyle.Normal, wordWrap=true};
            style.normal.textColor=color;
            return style;
        }

        GUIStyle Button(Color fill, Color hover, Color text, int height)
        {
            var style=Type(15,text,true);
            style.alignment=TextAnchor.MiddleCenter;
            style.fixedHeight=height;
            style.stretchWidth=true;
            style.margin=new RectOffset(0,0,3,3);
            style.padding=new RectOffset(8,8,0,0);
            style.normal.background=Swatch(fill);
            style.hover.background=Swatch(hover);
            style.hover.textColor=text;
            style.active.background=Swatch(Orange);
            style.active.textColor=Ink;
            style.onNormal.background=Swatch(Pine);
            style.onNormal.textColor=Paper;
            style.focused=style.hover;
            style.onHover=style.onNormal;
            return style;
        }

        void MakeSkin()
        {
            icons=Resources.Load<Texture2D>("StreetIcons");
            amount=Type(15,Paper,true);
            activeAmount=Type(18,Ink,true);
            amount.alignment=activeAmount.alignment=TextAnchor.MiddleCenter;
            streetSkin=Instantiate(GUI.skin);
            streetSkin.font=font;
            streetSkin.label=Type(15,Ink);
            streetSkin.label.margin=new RectOffset(0,0,2,2);
            streetSkin.button=Button(Kraft,new Color32(206,200,166,255),Ink,35);
            primary=Button(Pine,Jade,Paper,43);
            quiet=Button(Paper,Kraft,Muted,30);
            streetSkin.toggle=Button(new Color32(237,231,209,255),Kraft,Ink,28);
            streetSkin.toggle.fontSize=13;
            streetSkin.textField=new GUIStyle(streetSkin.button);
            streetSkin.textField.normal.background=Swatch(Color.white);
            streetSkin.textField.focused.background=Swatch(new Color32(255,249,225,255));
            streetSkin.textField.alignment=TextAnchor.MiddleLeft;
            streetSkin.settings.cursorColor=Ink;
            streetSkin.settings.selectionColor=Orange;
            streetSkin.horizontalSlider.normal.background=Swatch(Kraft);
            streetSkin.horizontalSlider.border=new RectOffset();
            streetSkin.horizontalSliderThumb.normal.background=Swatch(Jade);
            streetSkin.horizontalSliderThumb.border=new RectOffset();
            headline=Type(35,Paper,true);
            sign=Type(14,Orange,true);
            note=Type(13,Muted);
            boldInk=Type(18,Ink,true);
            creamText=Type(14,Paper,true);
            clockText=Type(30,Paper,true);
            clockText.alignment=TextAnchor.MiddleRight;
            resultText=Type(24,Pine,true);
        }

        void IconAt(Icon icon,Rect rect,Color color)
        {
            int index=(int)icon;
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTextureWithTexCoords(rect,icons,new Rect(index%8/8f,(3-index/8)/4f,1/8f,1/4f));
            GUI.color=old;
        }

        bool Nav(Icon icon,string label,GUIStyle style=null)
        {
            var look=style ?? streetSkin.button;
            bool pressed=GUILayout.Button(label,look);
            var rect=GUILayoutUtility.GetLastRect();
            if (Event.current.type==EventType.Repaint)
                IconAt(icon,new Rect(rect.x+12,rect.center.y-11,22,22),look==primary ? Paper : Pine);
            return pressed;
        }

        void Stat(Icon icon,string value)
        {
            var rect=GUILayoutUtility.GetRect(1,27,GUILayout.ExpandWidth(true));
            IconAt(icon,new Rect(rect.x,rect.y+2,22,22),Jade);
            GUI.Label(new Rect(rect.x+30,rect.y,rect.width-30,27),value,streetSkin.label);
        }

        void OnDestroy()
        {
            if (streetSkin) Destroy(streetSkin);
            foreach (var texture in swatches) Destroy(texture);
        }

        static void Block(Rect rect, Color color)
        {
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=old;
        }

        static void Stroke(Vector2 from,Vector2 to,float weight,Color color)
        {
            var previous=GUI.matrix;
            Vector2 d=to-from;
            GUI.matrix=previous*Matrix4x4.TRS(from,Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);
            Block(new Rect(0,-weight*.5f,d.magnitude,weight),color);
            GUI.matrix=previous;
        }

        static void Parcel(float x,float y)
        {
            var a=new Vector2(x+19,y);
            var b=new Vector2(x+37,y+9);
            var c=new Vector2(x+19,y+18);
            var d=new Vector2(x+1,y+9);
            var down=Vector2.up*21;
            Stroke(a,b,2,Orange); Stroke(b,c,2,Orange); Stroke(c,d,2,Orange); Stroke(d,a,2,Orange);
            Stroke(b,b+down,2,Orange); Stroke(c,c+down,2,Orange); Stroke(d,d+down,2,Orange);
            Stroke(b+down,c+down,2,Orange); Stroke(c+down,d+down,2,Orange);
            Stroke((a+d)/2,(b+c)/2,3,Orange);
        }

        static void Perforation(float x,float y,float width)
        {
            for (float n=0;n<width;n+=9) Block(new Rect(x+n,y,Mathf.Min(5,width-n),1),Muted);
        }

        void OnGUI()
        {
            if (!streetSkin) MakeSkin();
            var previous=GUI.skin;
            var matrix=GUI.matrix;
            float scale=Mathf.Min(Screen.width/880f,Screen.height/620f,1.8f);
            scale=Mathf.Max(.35f,scale);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w=Screen.width/scale, h=Screen.height/scale;
            GUI.skin=streetSkin;
            bool connected=State && State.IsSpawned;
            var phase=connected ? State.phase.Value : M1Phase.Lobby;
            if (connected && State.Waiting) WaitingPanel(w,h);
            else if (connected && phase is M1Phase.Count or M1Phase.Turn or M1Phase.Watch or M1Phase.TurnAway)
            {
                if (State.InTutorial && State.LessonPaused) PausePanel(w,h);
                else if (M1GameState.IsTransition(phase)) Transition(w,h,phase);
                else if (view.Captured || M1Smoke.SimulatedMouse)
                {
                    Hud(w,h,phase);
                    if (State.InTutorial) TutorialHud(w,h,phase);
                }
                else PausePanel(w,h);
            }
            else if (connected && phase==M1Phase.Result && !State.InTutorial) Scoreboard(w,h);
            else MenuPanel(w,h,connected,phase);
            GUI.enabled=true;
            GUI.skin=previous;
            GUI.matrix=matrix;
        }

        void Frame(Rect r,string heading,string place)
        {
            Block(new Rect(r.x+5,r.y+6,r.width,r.height),new Color(0,0,0,.28f));
            Block(r,Paper);
            Block(new Rect(r.x,r.y,r.width,100),Pine);
            Block(new Rect(r.x,r.y+97,r.width,3),Orange);
            Parcel(r.x+20,r.y+19);
            GUI.Label(new Rect(r.x+74,r.y+11,r.width-88,25),place,sign);
            GUI.Label(new Rect(r.x+71,r.y+35,r.width-81,52),heading,headline);
            Perforation(r.x+18,r.yMax-13,r.width-36);
        }

        void MenuPanel(float w,float h,bool connected,M1Phase phase)
        {
            bool entry=!connected && !net.IsListening && session==null;
            string heading=entry ? page switch {
                MenuPage.Lessons=>"新手教程",MenuPage.Solo=>"单机练习",MenuPage.Private=>"私人房间",MenuPage.Lan=>"局域网房间",MenuPage.Settings=>guideOpen ? "操作指南" : "玩法与设置",_=>"一二三，躲猫猫"
            } : phase switch { M1Phase.Result=>State.SeriesFinished ? "大局结算" : "小局结算",M1Phase.Loading=>"准备入场",_=>"房间大厅" };
            bool home=entry && page==MenuPage.Home;
            bool lesson=connected && State.InTutorial;
            if (lesson) heading=State.Lesson==TutorialStep.Complete ? "警察守时获胜" :
                phase==M1Phase.Result ? (State.touchWin.Value ? "拟态者获胜" : "警察守住了") : "新手教程";
            float height=home ? 393 : Mathf.Min(h-44,502);
            var r=new Rect(30,(h-height)*.5f,354,height);
            Frame(r,heading,lesson ? "双身份实战课程" :
                connected && State.match.Value > 0 ? StreetMaps.Title(State.activeMap.Value) : "一 二 三，躲 猫 猫");
            GUILayout.BeginArea(new Rect(r.x+20,r.y+113,r.width-40,r.height-137));
            bool guide=entry && page==MenuPage.Settings && guideOpen;
            if (!guide) menuScroll=GUILayout.BeginScrollView(menuScroll,false,false);
            GUI.enabled=!Busy;
            if (entry) Entry();
            else if (connected && State.IsSolo)
            {
                if (lesson) TutorialMenu(phase);
                else GUILayout.Label("正在加载街区…");
                if (Nav(Icon.Back,"返回主菜单")) { Navigate(MenuPage.Home); _=Leave(); }
            }
            else Multiplayer(connected,phase);
            GUI.enabled=true;
            if (!guide && !string.IsNullOrEmpty(Status)) GUILayout.Label(Status,note);
            if (!guide) GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Navigate(MenuPage next)
        {
            page=next;
            guideOpen=false;
            menuScroll=Vector2.zero;
            GUI.FocusControl(null);
        }

        void Entry()
        {
            if (page==MenuPage.Home)
            {
                bool learning=!M1GameState.RunnerLessonCompleted;
                if (Nav(Icon.Guide,learning ? (M1GameState.TouchLessonCompleted ? "继续拟态者　·　背后突袭" : "新手教程　·　从拟态者开局") : "新手教程　·　选择章节",learning ? primary : null))
                {
                    if (learning && M1GameState.TouchLessonCompleted) StartLocalGame(TutorialStep.AmbushSetup);
                    else if (learning) StartTutorial();
                    else Navigate(MenuPage.Lessons);
                }
                if (Nav(Icon.Person,"单机练习   ·   1 人",learning ? null : primary)) Navigate(MenuPage.Solo);
                if (Nav(Icon.Group,"私人房间")) Navigate(MenuPage.Private);
                if (Nav(Icon.Network,"局域网房间")) Navigate(MenuPage.Lan);
                if (Nav(Icon.Settings,"玩法与设置",quiet)) Navigate(MenuPage.Settings);
                return;
            }
            if (page==MenuPage.Lessons)
            {
                if (Nav(Icon.Possess,"拟态者　·　机动、伪装与触碰")) StartTutorial();
                if (M1GameState.TouchLessonCompleted && Nav(Icon.Move,"拟态者　·　背后突袭")) StartLocalGame(TutorialStep.AmbushSetup);
                if (Nav(Icon.Badge,M1GameState.OfficerLessonCompleted ? "警察　·　再练搜索、抓获与守时" : "继续学警察　·　搜索、抓获与守时",primary)) StartTutorial(true);
            }
            else if (page==MenuPage.Solo)
            {
                ChooseMap();
                ChooseSeriesLength();
                if (Nav(Icon.Play,"进入游戏",primary)) StartSolo();
                if (Nav(Icon.Badge,M1GameState.OfficerLessonCompleted ? "警察实战课　·　已完成" : "警察实战课")) StartTutorial(true);
            }
            else if (page==MenuPage.Settings)
            {
                if (guideOpen) { Guide(); return; }
                Settings();
                developerOptions=GUILayout.Toggle(developerOptions,"开发选项");
            }
            else
            {
                bool cloud=page==MenuPage.Private;
                if (cloud && developerOptions)
                {
                    GUI.enabled=!profileFixed && !Busy;
                    profileB=GUILayout.Toggle(profileB,"使用第二个云端身份");
                    GUI.enabled=!Busy;
                }
                if (Nav(cloud ? Icon.Group : Icon.Network,cloud ? "创建私人房间" : "建房并进入等待大厅",primary))
                    _=Connect(cloud,true,"",profileB);
                GUILayout.Space(15);
                GUILayout.Label(cloud ? "房间码" : "房主 IPv4 地址",boldInk);
                GUILayout.BeginHorizontal();
                if (cloud) joinCode=GUILayout.TextField(joinCode,16);
                else lanAddress=GUILayout.TextField(lanAddress,15);
                GUILayout.Space(5);
                GUI.enabled=!Busy && (cloud ? joinCode : lanAddress).Trim().Length>0;
                if (GUILayout.Button(cloud ? "输码加入" : "按地址加入",GUILayout.Width(90)))
                    _=Connect(cloud,false,cloud ? joinCode : lanAddress,profileB);
                GUI.enabled=!Busy;
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
            if (Nav(Icon.Back,"返回主菜单",quiet)) Navigate(MenuPage.Home);
        }

        void WaitingPanel(float w,float h)
        {
            var map=ExplorationMap;
            if (State.voteOpen.Value && displayedBallot!=State.ballot.Value)
            {
                displayedBallot=State.ballot.Value;
                menuScroll=Vector2.zero;
            }
            if (view.Captured)
            {
                var card=new Rect(18,18,346,76);
                Block(card,Ink);
                GUI.Label(new Rect(30,21,320,28),$"等待大厅　{State.roster.Count}/8　·　{StreetMaps.Title(map)}",creamText);
                GUI.Label(new Rect(30,50,320,37),State.voteOpen.Value ?
                    $"开局申请　{State.consents.Count}/{State.roster.Count} 同意　·　Esc 查看" :
                    "WASD 移动　空格跳跃　Esc 换图或开局",sign);
                return;
            }
            float height=Mathf.Min(h-32,592);
            var rect=new Rect(26,(h-height)/2,378,height);
            Frame(rect,"等待大厅",$"{StreetMaps.Title(map)}　·　{State.roster.Count}/8 人");
            GUILayout.BeginArea(new Rect(rect.x+18,rect.y+112,rect.width-36,height-136));
            menuScroll=GUILayout.BeginScrollView(menuScroll,false,false);
            if (State.voteOpen.Value)
            {
                GUILayout.Label($"开局申请　{State.consents.Count}/{State.roster.Count} 人同意",boldInk);
                GUILayout.Label($"{StreetMaps.Title(State.proposedMap.Value)}　·　警察 P{State.proposedHunter.Value+1}　·　每大局 {State.proposedGames.Value} 小局");
                foreach (var id in State.roster)
                    GUILayout.Label($"P{id+1}　{(State.consents.Contains(id) ? "已同意" : "待回应")}");
                if (!State.consents.Contains(net.LocalClientId) && Nav(Icon.Play,"同意开局",primary))
                    State.VoteRpc(State.ballot.Value,true);
                if (Nav(Icon.Back,net.IsHost ? "撤回申请" : "暂不开局")) State.VoteRpc(State.ballot.Value,false);
            }
            else
            {
                string notice=State.waitingNotice.Value switch {
                    WaitingNotice.Declined=>"有玩家选择继续探索，可以重新申请。",
                    WaitingNotice.Withdrawn=>"房主已撤回开局申请。",
                    WaitingNotice.RosterChanged=>"人数有变，本次申请已取消。", _=>""
                };
                if (notice.Length>0) GUILayout.Label(notice,note);
                if (net.IsHost)
                {
                    GUI.enabled=State.roster.Count>=2;
                    if (Nav(Icon.Play,GUI.enabled ? "申请开始游戏" : "等待至少 2 人到齐",primary))
                        State.RequestStart(State.roster.Contains(Chosen) ? Chosen : net.LocalClientId,FromRound,MapChoice,GamesPerSeries);
                    GUI.enabled=true;
                }
                GUILayout.Label("大厅成员",boldInk);
                foreach (var player in State.explorers)
                    GUILayout.Label($"P{player.id+1}{(player.id==0 ? "（房主）" : "")}　{StreetMaps.Title(player.map)}");
            }
            if (Nav(Icon.Play,"继续探索")) view.Resume();
            var other=map==StreetMap.Market ? StreetMap.ParcelStreet : StreetMap.Market;
            if (Nav(Icon.Flag,"探索"+StreetMaps.Title(other))) { State.ExploreMapRpc(State.waitingSession.Value,other); view.Resume(); }
            if (net.IsHost && !State.voteOpen.Value)
            {
                GUILayout.Label("正式对局",boldInk);
                ChooseMap();
                if (State.CanSetSeriesLength) ChooseSeriesLength();
                if (State.phase.Value!=M1Phase.Result || State.SeriesFinished || State.successor.Value==ulong.MaxValue)
                {
                    var ids=net.ConnectedClientsIds.OrderBy(id=>id).ToArray();
                    if (ids.Length>0)
                    {
                        GUILayout.Label("首局警察");
                        int selected=GUILayout.SelectionGrid(Mathf.Max(0,System.Array.IndexOf(ids,Chosen)),
                            ids.Select(id=>"P"+(id+1)).ToArray(),4);
                        Chosen=ids[selected];
                    }
                }
                if (developerOptions)
                {
                    GUILayout.Label("测试起始回合　"+FromRound);
                    FromRound=Mathf.RoundToInt(GUILayout.HorizontalSlider(FromRound,1,M1Rules.MaxStartingRound));
                }
            }
            if (Code.Length>0 && GUILayout.Button("复制房间码　"+Code)) GUIUtility.systemCopyBuffer=Code;
            else if (net.IsHost && Code.Length==0) GUILayout.Label("局域网地址　"+hostAddresses,note);
            if (Nav(Icon.Back,"离开房间",quiet)) _=Leave();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        int displayedBallot;

        void TutorialMenu(M1Phase phase)
        {
            if (phase==M1Phase.Loading) { GUILayout.Label("正在前往灯棚里市集…"); return; }
            if (phase==M1Phase.Aborted) { GUILayout.Label("果摊未能载入，请返回主菜单重进。"); return; }
            if (State.Lesson==TutorialStep.Complete)
            {
                Stat(Icon.Badge,"警察篇完成：守到倒数终点");
                GUILayout.Label($"抓获每次得 1 分，但不会立刻获胜。你守满了累计 {M1Rules.CountGoalSeconds:0} 秒，赢下小局。大局按各小局总分排名。");
                GUILayout.Space(12);
                if (Nav(Icon.Play,"进入单机练习",primary)) State.PracticeAfterTutorial(MapChoice,GamesPerSeries);
                if (Nav(Icon.Reload,"再练一次警察搜查")) State.BeginTutorial(true);
            }
            else if (State.Lesson==TutorialStep.StrikeWon)
            {
                Stat(Icon.Trophy,"拟态者篇完成：背后突袭命中");
                if (Nav(Icon.Badge,"下一章　·　警察搜查",primary)) State.BeginTutorialHunt();
                if (Nav(Icon.Reload,"重练背刺专项")) State.BeginAmbushLesson();
                if (Nav(Icon.Play,"进入单机练习")) State.PracticeAfterTutorial(MapChoice,GamesPerSeries);
            }
            else if (State.touchWin.Value)
            {
                Stat(Icon.Trophy,"你主动碰到了警察。");
                GUILayout.Label("有效触碰得 5 分，并接任下局警察。其他未被抓的拟态者按推进距离得 0～3 分。");
                GUILayout.Label("警察回头时会自动锁定宿主。背身时，你也能按 F 提前锁定。",note);
                GUILayout.Space(12);
                if (Nav(Icon.Move,"继续拟态者篇　·　背后突袭",primary)) State.BeginAmbushLesson();
                if (Nav(Icon.Play,"进入单机练习")) State.PracticeAfterTutorial(MapChoice,GamesPerSeries);
            }
            else
            {
                GUILayout.Label("警察守到了倒数终点。重试时会回到你上次选的藏点。");
                if (Nav(Icon.Reload,"从上次藏点重试",primary)) State.RetryTutorialReach();
            }
        }

        void TutorialHud(float w,float h,M1Phase phase)
        {
            if (Event.current.type!=EventType.Repaint) return;
            var step=State.Lesson;
            int index=State.IndexOf(State.ControlledSeat);
            if (index<0) return;
            var me=State.seats[index];
            bool officer=me.id==State.hunter.Value;
            bool find=step is TutorialStep.Approach or TutorialStep.Possess;
            bool placing=step is TutorialStep.Dash or TutorialStep.Recover or TutorialStep.LockHide;
            bool ready=find && view.TargetForm==(int)StreetForm.Watermelon;
            bool waiting=find || placing || step is TutorialStep.Jump or TutorialStep.Observe or TutorialStep.Blocked or TutorialStep.Ambush or TutorialStep.StrikeWon or TutorialStep.Scan or TutorialStep.Shoot ||
                (step==TutorialStep.Count && State.CanEndCount);
            bool scanned=State.EchoMatch==State.match.Value && State.EchoRound==State.round.Value;
            float distance=find ? Vector3.Distance(me.position,State.MelonPosition) : 0;
            string instruction=step switch
            {
                TutorialStep.Jump when me.locked => "按 F 解锁，再按空格跳跃。",
                TutorialStep.Jump => $"警察背身时，主动碰到他就赢；累计背身 {M1Rules.CountGoalSeconds:0} 秒则他赢。先用 WASD 移动，按空格跳一次。",
                _ when find && me.locked => "提篮锁住了。按 F 解锁，再去找路边的西瓜。",
                _ when ready => "瞄准了。按 E 变成这颗西瓜。",
                _ when find && distance>M1Rules.PossessRange => "瓜还太远。用 WASD 向标记靠近。",
                _ when find && State.LessonMelonBlocked(me,view.eye.transform.position) => "视线被挡住了。往旁边挪一步，看见整颗瓜。",
                TutorialStep.Approach => "趁他背身，用 WASD 靠近路边的西瓜，移动鼠标看向它。",
                TutorialStep.Possess => "把准心对准路边的西瓜。瓜亮起时，按 E 变身。",
                TutorialStep.Recharge => $"旧宿主留下了灰壳。观察附身冷却：{State.PossessionCooldownRemaining(me):0.0} 秒。只有背身倒数会消耗它。",
                TutorialStep.Dash when me.locked => "按 F 解锁宿主，再准备冲刺。",
                TutorialStep.Dash => "朝空地按住移动键，点左 Shift 冲刺。没有方向输入时会向前冲。",
                TutorialStep.Recover when me.locked => "先按 F 解锁，再按 R 扶正。",
                TutorialStep.Recover => "按 R 刹住并扶正宿主。若旁边有障碍，移到空地再试。",
                TutorialStep.LockHide => "用 WASD 自选藏点，空格可以跳跃。准备好后按 F 锁定，迎接第一次巡查。",
                TutorialStep.Hidden => $"F 只固定自己。看左上倒数：满 {M1Rules.MinCountSeconds:0} 秒后，警察可以随时回头。观察他何时转身。",
                TutorialStep.Patrol => "警察正在巡查。保持伪装，等他再次背身后靠近触碰。",
                TutorialStep.Observe when !view.WatchBodyView => "近身演练：警察正看着你。按 F 切回本体，再尝试冲刺。",
                TutorialStep.Observe => "在警察视野内点左 Shift，观察冲刺栏和本轮次数。",
                TutorialStep.Blocked => "冲刺被视线阻止。没有进入冷却，本轮机会仍在。观察警察转身。",
                TutorialStep.Ambush when !view.WatchBodyView => "警察已转开视线。按 F 切至本体，准备偷袭。",
                TutorialStep.Ambush => (State.AmbushRetries>0 ? "未撞中，已回到偷袭起点。" : "现在不在视野内。") + "面向警察，松开方向键，点左 Shift 主动撞中他。",
                TutorialStep.Reach when phase==M1Phase.Watch => "他又回头了。等他背过去，再从这里出发。",
                TutorialStep.Reach when me.locked => "警察正背身。按 F 解锁西瓜，靠近并碰到他。",
                TutorialStep.Reach => "他背过去了！用 WASD 靠近。主动碰到警察拿 5 分，比推进最多 3 分更高。",
                TutorialStep.Count => State.CanEndCount ? "按空格回头。回头后不再回能，开枪和扫描共用倒数时攒下的能量。" : $"现在你是警察。背身倒数每秒恢复 {M1GameState.CountRecharge} 点能量，至少倒数 {M1Rules.MinCountSeconds:0} 秒才能回头。抓人得分，守到倒数终点才算赢。",
                TutorialStep.Scan when !view.RadarSelected => "按 2 举起雷达。回头后 WASD 巡逻，按住左 Shift 可疾跑。",
                TutorialStep.Scan when !State.EchoDetected && State.EchoCooldownRemaining>0 => $"本次未探到人。冷却剩 {State.EchoCooldownRemaining:0.0} 秒；先向果摊靠近。",
                TutorialStep.Scan when scanned && !State.EchoDetected => "没有信号。往果摊走一段，等雷达就绪再点左键。",
                TutorialStep.Scan => "点左键扫描。盘面上方是正前方，越靠近中心代表目标越近。",
                TutorialStep.Shoot when Time.time<State.ShellHintUntil => "这是换宿主留下的灰壳。看看它附近的货物。",
                TutorialStep.Shoot when view.RadarSelected && (State.RadarContacts&1u)!=0 => "红点到中心了。按 1 换手枪，搜查身边的货物。",
                TutorialStep.Shoot when view.RadarSelected && !State.EchoDetected => "没有信号。往果摊靠近，等雷达就绪再扫。",
                TutorialStep.Shoot when view.RadarSelected => "沿红点方向走，点左键再扫。红点到中心时按 1 换手枪。",
                TutorialStep.Shoot when !view.RadarSelected && State.attackCooldown.Value>0 => $"枪口恢复中：{State.attackCooldown.Value:0.0} 秒。调整准心，准备下一枪。",
                TutorialStep.Shoot when State.energy.Value < M1GameState.ShotCost => "回头后不会回能。能量不足且未命中时，将重新练习倒数。",
                TutorialStep.Shoot => "瞄准可疑货物，点左键开枪。按 2 可以再扫一次。",
                TutorialStep.Caught => "抓获得 1 分，不是胜利。接下来快进到最后一次背身。",
                TutorialStep.Defend => $"对手在新一轮从起点复活。守住最后 {Mathf.CeilToInt(M1Rules.CountGoalSeconds-State.TotalCount)} 秒，累计背身达标即胜。",
                _ => ""
            };

            if (Focus==LessonFocus.Clock) FocusBox(new Rect(18,18,250,99));
            if (Focus==LessonFocus.World && find && !ready) LessonMarker(State.MelonPosition,w,h,"路边的西瓜",distance);
            else if (Focus==LessonFocus.World && step==TutorialStep.Ambush)
            {
                var at=State.seats[State.IndexOf(State.hunter.Value)].position;
                LessonMarker(at+Vector3.up*1.9f,w,h,step==TutorialStep.Ambush ? "冲刺目标" : "警察视线",Vector3.Distance(me.position,at));
            }
            else if (Focus==LessonFocus.World && step==TutorialStep.Reach && phase==M1Phase.Count)
            {
                var officerPosition=State.seats[State.IndexOf(State.hunter.Value)].position;
                LessonMarker(officerPosition+Vector3.up*1.7f,w,h,"背身的警察",Vector3.Distance(me.position,officerPosition));
            }

            string topic = step switch
            {
                TutorialStep.Jump => "开局  认清目标与移动",
                TutorialStep.Approach or TutorialStep.Possess => $"01  附身　·　瞄准 {M1Rules.PossessRange:0} 米内可见物件",
                TutorialStep.Recharge => $"02  附身 CD　·　按距离 {M1Rules.MinPossessCooldown:0}～{M1Rules.PossessRange:0} 秒",
                TutorialStep.Dash or TutorialStep.Recover => $"03  冲刺与扶正　·　冲刺 CD {M1GameState.DashCooldown:0} 秒",
                TutorialStep.LockHide or TutorialStep.Hidden or TutorialStep.Patrol => "04  躲过回头　·　观察警察的朝向",
                TutorialStep.Observe or TutorialStep.Blocked => "近身演练  1 / 2　·　视野内禁止冲刺",
                TutorialStep.Ambush or TutorialStep.StrikeWon => "近身演练  2 / 2　·　视野外冲刺偷袭",
                TutorialStep.Reach => "05  拟态者胜利　·　主动触碰",
                TutorialStep.Count => $"06  分配倒数　·　每秒充能 {M1GameState.CountRecharge:0}，巡查时长 ×{M1Rules.WatchMultiplier:0}",
                TutorialStep.Scan => $"07  雷达　·　耗能 {M1GameState.ScanCost}，CD {M1GameState.ScanDuration:0.##} 秒",
                TutorialStep.Shoot => $"08  手枪　·　耗能 {M1GameState.ShotCost}，CD {State.rules.shotCooldown:0.##} 秒",
                _ => $"09  警察胜利　·　累计背身 {M1Rules.CountGoalSeconds:0} 秒"
            };
            var panel=new Rect(w-358,16,340,146);
            Block(panel,Ink);
            Block(new Rect(panel.x,panel.y,4,panel.height),Orange);
            string role=officer ? "警察搜查" : "拟态者　·　"+StreetForms.Names[me.form];
            GUI.Label(new Rect(panel.x+15,21,315,22),waiting ? role+"　｜　练习计时暂停" : role,sign);
            GUI.Label(new Rect(panel.x+15,46,310,25),topic,sign);
            GUI.Label(new Rect(panel.x+15,76,310,82),instruction,creamText);
        }

        void LessonMarker(Vector3 at,float w,float h,string label,float distance)
        {
            Vector3 p=view.eye.WorldToViewportPoint(at);
            const float width=148;
            float x=Mathf.Clamp(p.x*w,width/2+12,w-width/2-12);
            float y=Mathf.Clamp((1-p.y)*h-40,122,h-67);
            string arrow="↓";
            if (p.z<=0)
            {
                bool left=view.eye.transform.InverseTransformPoint(at).x<0;
                x=left ? width/2+12 : w-width/2-12;
                y=h*.5f;
                arrow=left ? "←" : "→";
            }
            else if (p.x<0 || p.x>1) arrow=p.x<0 ? "←" : "→";
            else if (p.y>1 || p.y<0) arrow=p.y>1 ? "↑" : "↓";
            var rect=new Rect(x-width/2,y,width,25);
            Block(rect,Pine);
            GUI.Label(rect,$"{arrow} {label}　{Mathf.RoundToInt(distance)} 米",amount);
        }

        M1GameState boardGame;
        int boardMatch=-1;
        float revealAt;
        Vector2 boardScroll;
        GUIStyle boardNumber,boardStamp,boardRank;
        static readonly Color Stock=new Color32(248,248,240,255), Mint=new Color32(219,238,225,255),
            Rule=new Color32(207,218,205,255), Gold=new Color32(255,199,96,255);
        void Scoreboard(float w,float h)
        {
            if (boardGame!=State || boardMatch!=State.match.Value)
            {
                boardGame=State; boardMatch=State.match.Value;
                boardScroll=Vector2.zero; revealAt=Time.unscaledTime;
            }
            bool final=State.SeriesFinished;
            bool Eligible(ulong id) => State.IsSolo || (final ? State.IndexOf(id)>=0 : State.roster.Contains(id));
            var ranking = Enumerable.Range(0, State.scores.Count).Select(i => State.scores[i])
                .OrderByDescending(s=>Eligible(s.id)).ThenByDescending(s => s.total).ThenBy(s => s.id).ToArray();
            if (boardNumber==null)
            {
                boardNumber=Type(26,Ink,true); boardNumber.alignment=TextAnchor.MiddleRight;
                boardStamp=Type(38,Gold,true); boardStamp.alignment=TextAnchor.MiddleCenter;
                boardRank=Type(15,Ink,true); boardRank.alignment=TextAnchor.MiddleCenter;
            }
            float header=final ? 132 : 108;
            float actions=State.IsSolo ? (final ? 245 : 94) : final ? 94 : State.voteOpen.Value && net.IsHost ?
                46+34*(State.roster.Count-State.consents.Count) : 62;
            float width=Mathf.Min(w-48,640), height=Mathf.Min(h-40,header+68+ranking.Length*49+actions);
            var panel=new Rect((w-width)/2,(h-height)/2,width,height);
            Block(new Rect(0,0,w,h),new Color(0,0,0,final ? .65f : .4f));
            Block(new Rect(panel.x+4,panel.y+6,width,height),new Color(0,0,0,.26f));
            Block(panel,Stock);
            float x=panel.x,y=panel.y,stub=panel.xMax-122;
            Block(new Rect(x,y,width,header),Ink);
            Block(new Rect(stub,y,122,header),Pine);
            for (float d=4;d<header-4;d+=8) Block(new Rect(stub,y+d,1,4),Mint);
            IconAt(final ? Icon.Trophy : Icon.Flag,new Rect(x+22,y+16,22,22),Gold);
            GUI.Label(new Rect(x+50,y+13,width-200,26),final ? "个人积分赛   /   最终成绩" : "个人积分赛   /   轮间结算",sign);
            var leaders=ranking.TakeWhile(s=>Eligible(s.id) && s.total==ranking[0].total).Select(s=>"P"+(s.id+1)).ToArray();
            string title=final ? (leaders.Length>1 ? "并列冠军" : "全场冠军") : "本轮成绩";
            bool single=final && leaders.Length==1;
            GUI.Label(new Rect(x+22,y+36,width-170,49),single ? title+"  "+leaders[0] : title,headline);
            if (final && !single) GUI.Label(new Rect(x+24,y+78,width-172,40),string.Join("  /  ",leaders),creamText);
            int rounds=State.seriesLength.Value, done=State.completedGames.Value;
            for (int k=0;k<rounds;k++) Block(new Rect(x+24+k*26,y+header-14,21,3),k<done ? Gold : Jade);
            GUI.Label(new Rect(stub+4,y+header/2-39,114,25),final ? "冠军积分" : $"轮次 / {rounds:00}",amount);
            float t=Mathf.SmoothStep(0,1,(Time.unscaledTime-revealAt)/.5f);
            GUI.Label(new Rect(stub+4,y+header/2-14+(1-t)*7,114,51),
                final && ranking.Length>0 ? ranking[0].total.ToString() : done.ToString("00"),boardStamp);
            GUILayout.BeginArea(new Rect(panel.x+20,panel.y+header+8,width-40,height-header-18));
            boardScroll=GUILayout.BeginScrollView(boardScroll);
            var columns=GUILayoutUtility.GetRect(1,24,GUILayout.ExpandWidth(true));
            void Cell(Rect row,float offset,float span,string text,GUIStyle style) =>
                GUI.Label(new Rect(row.x+row.width*offset+8,row.y,row.width*span-8,row.height),text,style);
            Cell(columns,0,.15f,"排名",note); Cell(columns,.15f,.35f,"玩家",note);
            Cell(columns,.55f,.22f,"本轮得分",note);
            GUI.Label(new Rect(columns.xMax-68,columns.y,65,columns.height),"累计积分",note);
            int rank = 0;
            for (int i = 0; i < ranking.Length; i++)
            {
                var score = ranking[i];
                if (i == 0 || score.total != ranking[i - 1].total) rank = i + 1;
                bool mine=score.id==State.ControlledSeat, active=Eligible(score.id);
                var row=GUILayoutUtility.GetRect(1,49,GUILayout.ExpandWidth(true));
                if (mine) { Block(row,Mint); Block(new Rect(row.x,row.y,3,row.height),Jade); }
                Block(new Rect(row.x,row.yMax-1,row.width,1),Rule);
                Rect medal=new Rect(row.x+8,row.center.y-13,29,26);
                if (active && rank<=3) Block(medal,rank==1 ? Gold : rank==2 ? new Color32(210,219,225,255) : new Color32(232,209,188,255));
                GUI.Label(medal,active ? rank.ToString("00") : "-",boardRank);
                Cell(row,.15f,.38f,$"P{score.id+1}"+(mine ? "   ·   你" : !active ? "   已离场" : ""),active ? boldInk : note);
                Cell(row,.55f,.22f,$"+{score.last}",boldInk);
                GUI.Label(new Rect(row.xMax-100,row.y,87,row.height),score.total.ToString(),boardNumber);
            }
            GUILayout.Space(8);
            if (State.IsSolo)
            {
                if (final) { ChooseMap(); ChooseSeriesLength(); }
                if (Nav(Icon.Play,final ? "开始新比赛" : "进入下一轮",primary)) State.BeginSolo(MapChoice,GamesPerSeries);
            }
            else if (final)
            {
                if (net.IsHost && Nav(Icon.Play,"回大厅筹备新比赛",primary)) State.OpenWaiting();
            }
            else RoundInvitation();
            if ((final || State.IsSolo) && Nav(Icon.Back,State.IsSolo ? "返回主菜单" : "离开房间",quiet)) _=Leave();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void RoundInvitation()
        {
            if (!State.voteOpen.Value)
            {
                if (!net.IsHost) GUILayout.Label("等待房主邀请下一轮",note);
                else
                {
                    GUI.enabled=State.roster.Count>=2;
                    if (Nav(Icon.Play,GUI.enabled ? $"邀请进入第 {State.completedGames.Value+1} 轮" : "等待至少 2 人",primary))
                        State.RequestStart(net.LocalClientId,1,MapChoice,State.seriesLength.Value);
                    GUI.enabled=true;
                }
                return;
            }
            GUILayout.Label($"已确认   {State.consents.Count} / {State.roster.Count}"+(State.roster.Count<2 ? "　等待至少 2 人" : ""),boldInk);
            if (!State.consents.Contains(net.LocalClientId) && Nav(Icon.Play,"接受下一轮",primary)) State.VoteRpc(State.ballot.Value,true);
            if (!net.IsHost) return;
            foreach (var id in State.roster)
                if (!State.consents.Contains(id) && GUILayout.Button($"移出未确认玩家 P{id+1}",quiet))
                { State.KickUnconfirmed(id); break; }
        }

        void ChooseSeriesLength()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("比赛轮数");
            GamesPerSeries=3+2*GUILayout.SelectionGrid((GamesPerSeries-3)/2,new[]{"3 轮","5 轮","7 轮"},3);
            GUILayout.EndHorizontal();
        }

        void ChooseMap()
        {
            GUILayout.Label("选择地图",boldInk);
            MapChoice = (StreetMap)GUILayout.SelectionGrid((int)MapChoice, StreetMaps.Choices, 3);
            GUILayout.Label(MapChoice switch {
                StreetMap.Market => "穿过灯棚下的摊市，也可以登上雨棚，或下到分拣店后的货场。",
                StreetMap.ParcelStreet => "从村口经过井台和砖窑，沿屋檐下的小路走到晒场。",
                _ => "每局开始时，从两张地图中随机抽取一张。"
            }, note);
        }

        void Settings()
        {
            if (Nav(Icon.Guide,"操作指南",primary)) ShowGuide();
            GUILayout.Space(6);
            Stat(Icon.Mouse,$"{Sensitivity:0.00}");
            float next=GUILayout.HorizontalSlider(Sensitivity,.04f,.32f);
            if (!Mathf.Approximately(next,Sensitivity))
            {
                Sensitivity=next;
                PlayerPrefs.SetFloat("lookSensitivity",next);
            }
            Stat(Icon.Volume,$"{Mathf.RoundToInt(AudioListener.volume*100)}%");
            float volume=GUILayout.HorizontalSlider(AudioListener.volume,0,1);
            if (!Mathf.Approximately(volume,AudioListener.volume))
            {
                AudioListener.volume=volume;
                PlayerPrefs.SetFloat("masterVolume",volume);
            }
        }

        void GuideRow(string keys,string action)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(keys,boldInk,GUILayout.Width(94));
            GUILayout.Label(action);
            GUILayout.EndHorizontal();
        }

        void Guide()
        {
            guideScroll=GUILayout.BeginScrollView(guideScroll);
            GUILayout.Label("通用",resultText);
            GuideRow("鼠标","环视或瞄准");
            GuideRow("Esc / Tab","打开设置 / 单机切换身份");
            GUILayout.Space(8);
            GUILayout.Label("拟态者",resultText);
            GuideRow("WASD","倒数时移动，观察镜头中自由飞行");
            GuideRow("空格 / 左 Shift","倒数时空格跳跃。点按左 Shift 沿移动方向翻滚，原地时朝前冲。共享冷却 2 秒。自由镜头中空格升高、Shift 降低");
            GuideRow("R","倒数时冲刺后，按 R 停止翻滚、扶正宿主，即可用 WASD 继续移动");
            GuideRow("F","背身时锁定或解锁宿主。检查时切换自由镜头与本体视角");
            GuideRow("E",$"倒数时瞄准 {M1Rules.PossessRange:0} 米内可见的空闲物件并附身。3 米内冷却 3 秒，更远时每米对应 1 秒。冷却只在倒数时走");
            GUILayout.Label("开局和复活从本图物品池抽取。菜、树上的柿子、门窗和串灯笼要到现场附身，移动或跳跃即可离开原位。");
            GUILayout.Label("背身时主动触碰警察即获胜。追查时按 F 切到本体，在视野外可发动一次冲刺；主动撞中即胜，被碰到不算。");
            GUILayout.Space(8);
            GUILayout.Label("警察",resultText);
            GUILayout.Label($"各回合背身时间累计达到 {M1Rules.CountGoalSeconds:0} 秒，警察立即获胜。");
            GuideRow("空格",$"倒数满 {M1Rules.MinCountSeconds} 秒后按下回头，也可继续倒数。追查时间是实际倒数的 {M1Rules.WatchMultiplier} 倍。追查时按下跳跃");
            GuideRow("WASD","回头后巡逻，按住左 Shift 持续疾跑，无体力限制");
            GuideRow("1 / 2 / 滚轮","1 选右手手枪，2 选左手雷达。滚轮向前或向后均可切换。");
            GuideRow("鼠标左键",$"追查时使用选中的装备。手枪点射。雷达扫完才能再次扫描，表盘上方是正前。");
            GUILayout.Label($"枪和雷达共用 450 点能量，开局为空。倒数每秒恢复 {M1GameState.CountRecharge}，回头后不再恢复。每枪 15 点，每扫 50 点。");
            GUILayout.Label($"5 米内红点落在中心。超过 5 米至 10 米落在内圈，超过 10 米且不足 20 米落在中圈，20 至 {M1GameState.EchoRange:0} 米落在外圈。相同圈、相同方向的信号合为一个点。");
            GUILayout.Label("警察每次抓获得 1 分，拟态者按结算位置得 0～3 分，有效触碰得 5 分。");
            GUILayout.EndScrollView();
            if (Nav(Icon.Back,"返回设置",quiet)) guideOpen=false;
        }

        void PausePanel(float w,float h)
        {
            Block(new Rect(0,0,w,h),new Color(.02f,.08f,.07f,.45f));
            bool lesson=State.InTutorial;
            float height=Mathf.Min(lesson ? 508 : 472,h-32);
            var r=new Rect((w-370)/2,(h-height)/2,370,height);
            Frame(r,guideOpen ? "操作指南" : lesson ? "教程已暂停" : "玩法与设置",StreetMaps.Title(State.activeMap.Value));
            GUILayout.BeginArea(new Rect(r.x+22,r.y+110,r.width-44,r.height-136));
            if (guideOpen) Guide();
            else
            {
                if (lesson)
                {
                    if (Nav(Icon.Play,"继续当前步骤",primary)) view.Resume();
                    GUILayout.Space(5);
                }
                Settings();
                GUILayout.Space(9);
                if (!lesson && Nav(Icon.Play,"继续游戏",primary)) view.Resume();
                if (Nav(Icon.Back,State.IsSolo ? "返回主菜单" : "离开房间"))
                {
                    if (State.IsSolo) Navigate(MenuPage.Home);
                    _=Leave();
                }
            }
            GUILayout.EndArea();
        }

        void Hud(float w,float h,M1Phase phase)
        {
            int index=State.IndexOf(State.ControlledSeat);
            if (index<0) return;
            var me=State.seats[index];
            bool officer=me.id==State.hunter.Value;
            int round=State.round.Value;
            Clock(phase,round);
            if (!State.InTutorial)
            {
                int total=0;
                foreach (var score in State.scores) if (score.id==me.id) { total=score.total; break; }
                Block(new Rect(18,119,250,48),Ink);
                GUI.Label(new Rect(26,119,234,23),$"第 {State.completedGames.Value+1}/{State.seriesLength.Value} 轮　·　累计 {total} 分",creamText);
                GUI.Label(new Rect(26,142,234,22),officer ? $"抓获 +1 / 次　本轮 +{State.captureSerial.Value}" :
                    $"推进暂计 +{(me.captured ? 0 : M1GameState.ProgressPoints(me.position))}　·　触碰获胜得 5 分",sign);
            }
            if (officer)
            {
                EquipmentHud(w,h);
                if (phase==M1Phase.Watch)
                {
                    if (!view.RadarSelected) Reticle(w/2,h/2,view.Firing);
                    if (!view.RadarSelected && view.Firing && State.bullet.Value.stage==BulletStage.Capture)
                        IconAt(Icon.Target,new Rect(w/2+14,h/2-12,24,24),Orange);
                }
                else if (State.CanEndCount)
                {
                    var key=new Rect(18,h-154,100,30);
                    Block(key,Ink);
                    IconAt(Icon.Eye,new Rect(key.x+5,key.y+3,24,24),Orange);
                    GUI.Label(new Rect(key.x+32,key.y,62,30),"Space",amount);
                }
                return;
            }

            float x=18, y=h-65;
            void Chip(Icon symbol,string value,Color color)
            {
                float width=string.IsNullOrEmpty(value) ? 46 : Mathf.Max(66,46+value.Length*8);
                Block(new Rect(x,y,width,46),Ink);
                IconAt(symbol,new Rect(x+6,y+6,34,34),color);
                if (!string.IsNullOrEmpty(value))
                    GUI.Label(new Rect(x+39,y,width-41,46),value,amount);
                x+=width+4;
            }
            void FormLabel(int form, bool preview)
            {
                string label = (preview ? "下次 " : "") + StreetForms.Names[form];
                float width = Mathf.Ceil(amount.CalcSize(new GUIContent(label)).x) + 20;
                var rect = new Rect(x,y,width,46);
                Block(rect,Ink);
                GUI.Label(rect,label,amount);
                x += width + 4;
            }
            if (me.captured)
            {
                Chip(Icon.Reload,"",Orange);
                FormLabel(me.preview,true);
                return;
            }
            FormLabel(me.form,false);
            Chip(phase==M1Phase.Watch ? (view.WatchBodyView ? Icon.Person : Icon.Eye) :
                (me.locked ? Icon.Lock : Icon.Unlock),"F",Paper);
            float bearing = view.GoalBearing;
            string direction = Mathf.Abs(bearing) < 24 ? "前方" : Mathf.Abs(bearing) > 150 ? "后方" : bearing > 0 ? "右侧" : "左侧";
            GUI.Label(new Rect(18,y-58,340,26),$"终点在{direction}　·　推进 {M1GameState.Progress(me.position):P0}",creamText);
            int cooldown = Mathf.CeilToInt(State.PossessionCooldownRemaining(me));
            string target = view.TargetForm >= 0 ? StreetForms.Names[view.TargetForm] : $"瞄准 {M1Rules.PossessRange:0} 米内的物件";
            if (phase == M1Phase.Count && !me.locked)
            {

                Reticle(w/2,h/2,view.TargetForm >= 0 && cooldown == 0);
                GUI.Label(new Rect(w/2+14,h/2-14,210,28),view.TargetForm >= 0 ? target : "",creamText);
            }
            RunnerAbilityHud(w,h,me,phase);
            string hint = phase == M1Phase.Count && cooldown > 0 ? $"附身冷却　{cooldown} 秒{(phase == M1Phase.Count ? "" : "（暂停）")}" :
                phase == M1Phase.Watch ? (me.watchDashSpent ? "本轮冲刺已用" : !view.WatchBodyView ? "F 切至本体准备冲刺" : State.Observed(me) ? "警察视野内" : net.ServerTime.Time < me.dashReadyAt ? "冲刺恢复中" : "点按 Shift 冲刺") : me.locked ? "按 F 解锁宿主" : "E 附身　·　" + target;
            GUI.Label(new Rect(18,y-30,340,26),hint,creamText);
        }

        void FocusBox(Rect r)
        {
            Color c=Color.Lerp(Orange,Paper,.25f+.25f*Mathf.Sin(Time.unscaledTime*5));
            Block(new Rect(r.x-3,r.y-3,r.width+6,3),c);
            Block(new Rect(r.x-3,r.yMax,r.width+6,3),c);
            Block(new Rect(r.x-3,r.y,3,r.height),c);
            Block(new Rect(r.xMax,r.y,3,r.height),c);
        }

        enum LessonFocus { None, World, Possess, Dash, Clock, Radar, Pistol }
        LessonFocus Focus => State.Lesson switch
        {
            TutorialStep.Approach or TutorialStep.Reach or TutorialStep.Ambush => LessonFocus.World,
            TutorialStep.Possess when view.TargetForm!=(int)StreetForm.Watermelon => LessonFocus.World,
            TutorialStep.Possess or TutorialStep.Recharge => LessonFocus.Possess,
            TutorialStep.Dash or TutorialStep.Recover or TutorialStep.Observe or TutorialStep.Blocked => LessonFocus.Dash,
            TutorialStep.Hidden or TutorialStep.Count => LessonFocus.Clock,
            TutorialStep.Scan => LessonFocus.Radar,
            TutorialStep.Shoot when view.RadarSelected && (State.RadarContacts&1u)==0 => LessonFocus.Radar,
            TutorialStep.Shoot => LessonFocus.Pistol,
            _ => LessonFocus.None
        };

        void RunnerAbilityHud(float w,float h,M1Seat me,M1Phase phase)
        {
            const float radius=30, inner=radius-2, iconSize=36, margin=18, spacing=76;
            const float labelHeight=22, focusRadius=radius+3;
            float right=w-margin-focusRadius, y=h-margin-labelHeight-focusRadius;
            bool watch=phase==M1Phase.Watch;
            float possess=State.PossessionCooldownRemaining(me);
            float dash=Mathf.Max(0,(float)(me.dashReadyAt-net.ServerTime.Time));
            void Dial(float x,Icon icon,string key,float remaining,float duration,bool unavailable,LessonFocus target)
            {
                var center=new Vector2(x,y);
                if (Focus==target) Disc(center,focusRadius,Color.Lerp(Orange,Paper,.25f+.25f*Mathf.Sin(Time.unscaledTime*5)));
                Disc(center,radius,Muted);
                Disc(center,inner,Ink);
                IconAt(icon,new Rect(x-iconSize/2,y-iconSize/2,iconSize,iconSize),unavailable ? Muted : Paper);
                if (remaining>0 && duration>0)
                {
                    float fraction=Mathf.Clamp01(remaining/duration);
                    // Reveal from twelve o'clock clockwise; the grey sector covers time remaining.
                    var matrix=GUI.matrix;
                    GUIUtility.RotateAroundPivot(360*(1-fraction),center);
                    Disc(center,inner,new Color(.46f,.46f,.46f,.78f),fraction);
                    GUI.matrix=matrix;
                }
                GUI.Label(new Rect(x-focusRadius,y+focusRadius,2*focusRadius,labelHeight),key,amount);
            }
            Dial(right-spacing,Icon.Possess,"E",possess,me.possessCooldownDuration,watch || me.locked,LessonFocus.Possess);
            Dial(right,Icon.Move,"Shift",dash,M1GameState.DashCooldown,watch ? me.watchDashSpent || State.Observed(me) : me.locked,LessonFocus.Dash);
        }

        void EquipmentHud(float w,float h)
        {
            const float width=91, height=57;
            var pistol=new Rect(w-18-width,h-18-height,width,height);
            var radar=new Rect(pistol.x-width-4,pistol.y,width,height);
            float energy=State.energy.Value;
            bool watching=State.phase.Value==M1Phase.Watch;
            float cooldown=State.EchoCooldownRemaining;
            string radarState=watching ? (cooldown>0 ? $"CD {cooldown:0.0}s" : energy >= M1GameState.ScanCost ? "可扫描" : "能量不足") : "待追查";
            void Slot(Rect slot,string key,string name,string status,bool selected)
            {
                Block(slot,selected ? Paper : Ink);
                Block(new Rect(slot.x,slot.y,width,3),selected ? Orange : Jade);
                var keycap=new Rect(slot.x+6,slot.y+8,19,19);
                Block(keycap,selected ? Pine : Muted);
                GUI.Label(keycap,key,amount);
                GUI.Label(new Rect(slot.x+31,slot.y+4,width-36,26),name,selected ? boldInk : creamText);
                GUI.Label(new Rect(slot.x+7,slot.y+28,width-14,24),status,selected ? activeAmount : amount);
            }
            Slot(radar,"2","雷达",radarState,view.RadarSelected);
            Slot(pistol,"1","手枪",State.attackCooldown.Value>0 ? $"CD {State.attackCooldown.Value:0.0}s" : energy >= M1GameState.ShotCost ? "可用" : "能量不足",!view.RadarSelected);
            if (Focus==LessonFocus.Radar) FocusBox(radar);
            else if (Focus==LessonFocus.Pistol) FocusBox(pistol);
            var bar=new Rect(radar.x,radar.y-24,width*2+4,22);
            Block(bar,Ink);
            Block(new Rect(bar.x,bar.yMax-4,bar.width*energy/M1GameState.EnergyCapacity,4),Jade);
            GUI.Label(bar,$"共用能量  {Mathf.FloorToInt(energy)} / {M1GameState.EnergyCapacity}",amount);
        }

        // The sector starts at twelve o'clock. The same white masks tint the clock face and dash dial.
        const int DialSteps=64;
        readonly Texture2D[] sectors=new Texture2D[DialSteps+1];
        void Disc(Vector2 center,float radius,Color tint,float fill=1)
        {
            int step=Mathf.RoundToInt(Mathf.Clamp01(fill)*DialSteps);
            if (step==0 || Event.current.type!=EventType.Repaint) return;
            if (!sectors[step])
            {
                const int size=72;
                var pixels=new Color32[size*size];
                for (int y=0;y<size;y++)
                for (int x=0;x<size;x++)
                {
                    var offset=new Vector2(x+.5f-size/2f,y+.5f-size/2f);
                    float coverage=Mathf.Clamp01(size/2f-offset.magnitude);
                    float angle=Mathf.Repeat(Mathf.Atan2(offset.x,offset.y)/(2*Mathf.PI),1);
                    if (angle>step/(float)DialSteps) coverage=0;
                    pixels[y*size+x]=new Color32(255,255,255,(byte)(255*coverage));
                }
                var mask=new Texture2D(size,size,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
                mask.SetPixels32(pixels);
                mask.Apply(false,true);
                swatches.Add(mask);
                sectors[step]=mask;
            }
            Color old=GUI.color;
            GUI.color=tint;
            GUI.DrawTexture(new Rect(center.x-radius,center.y-radius,radius*2,radius*2),sectors[step]);
            GUI.color=old;
        }

        void Clock(M1Phase phase,int round)
        {
            float left=State.remaining.Value;
            bool countingUp=phase==M1Phase.Count;
            float shown=countingUp ? State.CountElapsed : left;
            int seconds=countingUp ? Mathf.FloorToInt(shown) : Mathf.CeilToInt(shown);
            bool warning=left<=5;
            float beat=Mathf.Clamp01(1-Mathf.Abs(shown-seconds)*3);
            Color accent=warning ? Orange : new Color32(160,207,173,255);
            Block(new Rect(18,18,250,71),Ink);
            Block(new Rect(18,18,4,71),accent);
            var center=new Vector2(53,54);
            var previous=GUI.matrix;
            float tilt=Mathf.Sin(Time.unscaledTime*(warning ? 32 : 4))*(warning ? 13*beat : 2);
            GUI.matrix=previous*Matrix4x4.TRS(center,Quaternion.Euler(0,0,tilt),Vector3.one);
            Stroke(new Vector2(-17,-13),new Vector2(-9,-20),5,accent);
            Stroke(new Vector2(9,-20),new Vector2(17,-13),5,accent);
            Stroke(new Vector2(-9,10),new Vector2(-13,19),3,accent);
            Stroke(new Vector2(9,10),new Vector2(13,19),3,accent);
            Disc(Vector2.zero,16,accent);
            Disc(Vector2.zero,13,Ink);
            float angle=(countingUp ? shown : -left)*Mathf.PI/5;
            Stroke(Vector2.zero,new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*11,2,Paper);
            Stroke(Vector2.zero,new Vector2(-6,-4),2,Paper);
            GUI.matrix=previous;
            IconAt(Icon.Flag,new Rect(80,23,21,21),Paper);
            GUI.Label(new Rect(108,22,38,23),round.ToString(),creamText);
            IconAt(countingUp ? Icon.ClosedEye : Icon.Eye,new Rect(80,48,30,30),Orange);
            var anchor=new Vector2(251,54);
            float zoom=warning ? 1.08f+.12f*beat : 1;
            GUI.matrix=previous*Matrix4x4.TRS(anchor,Quaternion.identity,new Vector3(zoom,zoom,1));
            clockText.normal.textColor=warning ? Orange : Paper;
            GUI.Label(new Rect(-78,-24,78,48),$"{seconds/60}:{seconds%60:00}",clockText);
            GUI.matrix=previous;
            float total=State.TotalCount;
            Block(new Rect(18,89,250,25),Pine);
            IconAt(Icon.Badge,new Rect(30,91,21,21),Orange);
            GUI.Label(new Rect(58,89,140,24),$"{Mathf.FloorToInt(total)} / {M1Rules.CountGoalSeconds:0} s",creamText);
            Block(new Rect(18,114,250,3),Muted);
            Block(new Rect(18,114,250*total/M1Rules.CountGoalSeconds,3),Orange);
        }

        void Transition(float w,float h,M1Phase phase)
        {
            bool toWatch=phase==M1Phase.Turn;
            float progress=1-Mathf.Clamp01(State.remaining.Value/Mathf.Max(.01f,State.rules.turnSeconds));
            float slide=(1-Mathf.SmoothStep(0,1,progress*5))*32;
            var panel=new Rect((w-332)/2-slide,(h-94)/2,332,94);
            Block(new Rect(0,0,w,h),new Color(.02f,.08f,.07f,.35f));
            Block(new Rect(panel.x+4,panel.y+5,panel.width,panel.height),Ink);
            Block(panel,Pine);
            IconAt(toWatch ? Icon.Eye : Icon.ClosedEye,new Rect(panel.x+15,panel.y+22,55,55),Orange);
            int destinationRound=State.round.Value+(toWatch ? 0 : 1);
            GUI.Label(new Rect(panel.x+78,panel.y+8,246,25),$"第 {destinationRound} 回合",sign);
            GUI.Label(new Rect(panel.x+76,panel.y+32,246,51),toWatch ? "警察回头" : "警察转身",headline);
            Block(new Rect(panel.x,panel.yMax-4,panel.width,4),Muted);
            Block(new Rect(panel.x,panel.yMax-4,panel.width*progress,4),Orange);
        }

        static void Reticle(float x,float y,bool impact)
        {
            var color=impact ? Orange : Paper;
            foreach (var d in new[]{Vector2.left,Vector2.right,Vector2.up,Vector2.down})
            {
                var center=new Vector2(x,y);
                Stroke(center+d*4,center+d*9,3,Ink);
                Stroke(center+d*4,center+d*9,1.3f,color);
            }
        }
    }
}
