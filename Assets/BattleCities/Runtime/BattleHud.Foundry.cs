#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using BattleCities.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BattleCities
{
    public sealed partial class BattleHud
    {
        internal bool Foundry, FoundryTouch;
        static readonly Color copper = new Color32(230,132,71,255);
        static readonly Color slate = new Color32(19,33,51,255);
        static readonly Color mint = new Color32(117,255,111,255);
        CopperFoundryAssets foundryArt;
        Material greenEagle;
        float RightInset => Mathf.Max(0,Screen.width-Screen.safeArea.xMax)/layout.Scale;
        BattleSimulation hudRound;
        float reveal;
        string scoreText,clockText;
        int shownScore=-1,shownSecond=-1;
        static readonly string[] slots = {"P1","P2","P3","P4"};
        static readonly string[] counts = {"0","1","2","3","4","5","6","7","8","9"};
        static string Count(int n) => n>=0&&n<counts.Length ? counts[n] : n.ToString();

        Material[] playerIcons;

        internal void BeginFoundry(CopperFoundryAssets art)
        {
            Foundry=true;
            foundryArt=art;
            var iconShader=art.playerIcon;
            greenEagle=new Material(iconShader){name="Foundry Green HQ"};
            greenEagle.SetVector("_Paint",mint);
            playerIcons=new Material[4];
            for(int slot=0;slot<playerIcons.Length;slot++)
            {
                var paint=new Material(iconShader){name="Foundry HUD "+slots[slot]};
                paint.SetVector("_Paint",BattleTankAppearance.PlayerPrimary(slot));
                playerIcons[slot]=paint;
            }
        }

        void PaintFoundryTanks(BattleSimulation state)
        {
            // Reinforcements share team slot numbers. Only human tanks get player markers.
            foreach(var tank in state.Tanks)
                if(tank.Alive && !tank.Player)
                    PaintMapRect(state,new Box(tank.X-12,tank.Y-12,24,24),BattleTankAppearance.Primary(tank,state));
            foreach(var tank in state.Tanks)
            {
                if(!tank.Player || !tank.Alive)continue;
                int x=Mathf.FloorToInt(tank.X*MinimapPixels/state.Width);
                int y=MinimapPixels-1-Mathf.FloorToInt(tank.Y*MinimapPixels/state.Height);
                bool local=tank.Slot==state.LocalPlayerSlot;
                Color32 paint=BattleTankAppearance.PlayerPrimary(tank.Slot);
                Color32 rim=local?Color.white:Color.black;
                // The white local ring leaves the owner's colour visible, even at spawn.
                for(int dy=-4;dy<=4;dy++)
                for(int dx=-4;dx<=4;dx++)
                {
                    int d=dx*dx+dy*dy;
                    if(d>(local?20:16) || x+dx<0 || x+dx>=MinimapPixels || y+dy<0 || y+dy>=MinimapPixels)continue;
                    minimapPixels[(y+dy)*MinimapPixels+x+dx]=d<=10?paint:rim;
                }
            }
        }

        internal void ResetFoundry()
        {
            if(!Foundry)return;
            foreach(var graphic in elements)
                if(graphic && graphic is RawImage)graphic.material=null;
            foreach(var paint in playerIcons)BattleVisualLifetime.Release(paint);
            BattleVisualLifetime.Release(greenEagle);
            greenEagle=null;
            foundryArt=null;
            playerIcons=null;
            Foundry=false;
            hudRound=null;
            minimapTick=-1;
        }

        // The shared sheet is in top-left pixel coordinates. All values are live UI text.
        void HudDetail(Rect rect,Rect source,Material paint=null,bool dim=false)
        {
            var image=Element<RawImage>(rect,paint);
            image.texture=foundryArt.hud;
            image.uvRect=new Rect(source.x/512,1-source.yMax/256,source.width/512,source.height/256);
            image.color=dim?new Color(.42f,.42f,.42f,.74f):Color.white;
        }

        void Divider(float center)
        {
            HudDetail(new Rect(center-4,0,8,48),new Rect(310,104,16,96));
        }

        void Headquarters(float x,float width,bool green,bool alive)
        {
            bool badgeOnly=width<76;
            float eagleWidth=Mathf.Min(58,badgeOnly?width-5:width*(width<117?.35f:.41f));
            float gap=badgeOnly?0:Mathf.Min(6,width*.03f);
            float label=badgeOnly?0:Mathf.Min(86,width-eagleWidth-gap-6);
            float left=x+(width-eagleWidth-gap-label)*.5f;
            Icon(new Rect(left,2,eagleWidth,44),foundryArt.eagle,false,green?greenEagle:null);
            if(!alive)elements[cursor-1].color=Color.gray;
            if(badgeOnly)return;
            Text(new Rect(left+eagleWidth+gap,11,label,26),!alive?"HQ DOWN":green?"GREEN HQ":"GOLD HQ",
                !alive?Color.gray:green?mint:gold,false,TextAnchor.MiddleCenter,21);
        }

        void RosterPlayer(float x,float width,BattleSimulation state,int slot)
        {
            var owner=state.Participants[slot];
            int lives=owner.Connected?owner.Lives:0;
            var name=slot==state.LocalPlayerSlot?"YOU":slots[slot];
            var ink=lives>0?Color.white:Color.gray;
            bool compact=width<68;
            float size=compact?22:Mathf.Min(40,width*.41f);
            float gap=compact?0:Mathf.Min(11,width*.07f);
            float label=compact?width:Mathf.Min(45,width*.45f);
            float left=compact?x+(width-size)*.5f:x+(width-size-gap-label)*.5f;
            float height=size*144/124;
            HudDetail(new Rect(left,compact?0:(48-height)*.5f,size,height),new Rect(384,106,124,144),playerIcons[slot],lives==0);
            if(compact)
            {
                float unit=Mathf.Min(14,(width-4)*.30f);
                float start=x+(width-unit*3.33f)*.5f;
                Text(new Rect(start,24,unit*1.6f,22),name,ink,false,TextAnchor.MiddleCenter,Mathf.RoundToInt(unit*1.12f));
                HudDetail(new Rect(start+unit*1.6f,35-unit*.5f,unit,unit),new Rect(330,107,48,48),null,lives==0);
                Text(new Rect(start+unit*2.6f,24,unit*.73f,22),Count(lives),ink,false,TextAnchor.MiddleCenter,Mathf.RoundToInt(unit*1.25f));
                return;
            }
            float center=left+size+gap+label*.5f;
            Text(new Rect(center-label*.5f,0,label,23),name,ink,false,TextAnchor.MiddleCenter,21);
            float heart=Mathf.Min(19,label*.48f);
            float number=label-heart-1;
            HudDetail(new Rect(center-label*.5f,34-heart*.5f,heart,heart),new Rect(330,107,48,48),null,lives==0);
            Text(new Rect(center+label*.5f-number,22,number,24),Count(lives),ink,false,TextAnchor.MiddleCenter,20);
        }

        void TeamHeader(BattleSimulation state)
        {
            // Keep the timer on the screen centreline even with an asymmetric camera cutout.
            float inset=Mathf.Max(Screen.safeArea.xMin/layout.Scale,RightInset);
            float span=Width-2*inset;
            float clock=Mathf.Clamp(span*.116f,Mathf.Min(102,span*.19f),156);
            float half=(span-clock)*.5f;
            float hq=half*(span<620?.18f:.264f),stats=Mathf.Min(half*.35f,Mathf.Max(64,half*.207f));
            float cell=(half-hq-stats)*.5f;
            float mid=Width*.5f;
            HudDetail(new Rect(0,0,Width,48),new Rect(1,1,510,94));
            Headquarters(inset,hq,false,state.BaseAlive);
            Headquarters(Width-inset-hq,hq,true,state.RivalBaseAlive);
            float home=inset+hq,away=Width-inset-hq-2*cell;
            for(int i=0;i<3;i++)
            {
                Divider(home+i*cell);
                Divider(away+i*cell);
            }
            for(int i=0;i<2;i++)
            {
                RosterPlayer(home+i*cell,cell,state,i*2);
                RosterPlayer(away+i*cell,cell,state,i*2+1);
            }
            int rivals=0;
            for(int i=0;i<4;i++)
                if(!state.AreAllies(i,state.LocalPlayerSlot)&&state.Participants[i].Connected&&state.Participants[i].Lives>0)rivals++;
            Metric(mid-clock*.5f-stats,stats,"SCORE",scoreText);
            Metric(mid+clock*.5f,stats,"RIVALS",Count(rivals));
            Text(new Rect(mid-clock*.4f,2,clock*.8f,43),clockText,Color.white,true,TextAnchor.MiddleCenter,38);
        }

        void Metric(float x,float width,string caption,string value)
        {
            Text(new Rect(x+3,0,width-6,21),caption,Color.white,false,TextAnchor.MiddleCenter,19);
            Text(new Rect(x+3,18,width-6,28),value,gold,false,TextAnchor.MiddleCenter,26);
        }

        // Same row and hit areas for equipped slots on touch and keyboard. Leave room for the map.
        internal static Rect FoundrySlot(BattleHudLayout viewport,float safeWidth,int index)
        {
            float step=Mathf.Clamp((safeWidth-170*viewport.OverlayScale-12)/4,32,56);
            return new Rect(6+step*index,viewport.TopHeight+6,step-4,48);
        }

        void DrawFoundry(BattleSimulation state, EconomyClient economy,Texture2D atlas,bool pending,
            bool show,SecondaryAttack? special,bool touch)
        {
            touch |= FoundryTouch;
            if(hudRound!=state)
            {
                hudRound=state;reveal=Time.unscaledTime;minimapTick=-1;
            }
            int second=state.Tick/60;
            if(shownSecond!=second){shownSecond=second;clockText=(second/60).ToString("D2")+":"+(second%60).ToString("D2");}
            if(shownScore!=state.Score){shownScore=state.Score;scoreText=state.Score.ToString("D6");}
            TeamHeader(state);
            Minimap(state);
            if(special.HasValue && !touch)SpecialIndicator(state,special.Value,true);
            bool equipped=false;
            if(show && !touch && economy && atlas)
            {
                for(int i=0;i<4;i++)
                    if(!string.IsNullOrEmpty(economy.SlotType(i))){equipped=true;break;}
                if(equipped)WebPowerups(economy,atlas,pending);
            }
            var train=state.Train;
            if(train.Warning && !state.Won && !state.Lost)
            {
                // Keep the lookout readable even when the crossing is off camera.
                float w=Mathf.Min(196,Width*.38f);
                var alert=new Rect((Width-w)*.5f,54,w,32);
                var edge=(state.Tick/15)%2==0?new Color(1,.28f,.11f):gold;
                RoundedFrame(alert,edge,new Color(.14f,.018f,.053f,.95f),2);
                Text(alert,train.Seconds==3?"TRAIN IN 3":train.Seconds==2?"TRAIN IN 2":"TRAIN IN 1",
                    Color.white,false,TextAnchor.MiddleCenter,22);
            }
            float age=Time.unscaledTime-reveal;
            if((age<2.4f || !state.MatchStarted) && !touch)
            {
                float opacity=state.MatchStarted?Mathf.Clamp01((2.4f-age)*3):1;
                float w=Mathf.Min(214,Width*.6f);
                var badge=new Rect(Screen.safeArea.xMin/layout.Scale+9,equipped?108:58,w,28);
                RoundedFrame(badge,new Color(1,.59f,.19f,opacity),new Color(.06f,.1f,.16f,.92f*opacity),1.5f);
                Text(badge,state.MatchStarted?"2V2   /   DEFEND YOUR HQ":"FOUNDRY   /   WAITING",new Color(1,.88f,.59f,opacity),false,TextAnchor.MiddleCenter,16);
            }
        }
    }
}
#endif
