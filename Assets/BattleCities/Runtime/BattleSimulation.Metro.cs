#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System;

namespace BattleCities.Core
{
    // Integer simulation units and ticks only. No RNG draws on the combat stream.
    // Each cycle picks its own start time and direction from the original round
    // seed, so a late join, restored host or replay can seek directly to a tick.
    public readonly struct MetroPass
    {
        public const int WarningTicks=180, CycleTicks=1080;
        public const int TrackY=392, TrackHeight=48, Length=320, Speed=8;
        public readonly int Direction, Head, Elapsed;
        public bool Warning => Direction!=0 && Elapsed<0;
        public bool Crossing => Direction!=0 && Elapsed>=0;
        public int Seconds => Warning ? (59-Elapsed)/60 : 0;
        public Box Hull => new Box(Direction>0?Head-Length:Head,TrackY,Length,TrackHeight);

        MetroPass(int direction,int head,int elapsed)
        {
            Direction=direction;Head=head;Elapsed=elapsed;
        }

        public static MetroPass At(uint seed,int tick,int width)
        {
            if(seed==0 || tick<0)return default;
            uint roll=ArenaEvents.Roll(seed,tick/CycleTicks);
            int elapsed=tick%CycleTicks-(300+(int)(roll%361))-WarningTicks;
            if(elapsed < -WarningTicks || elapsed*Speed>=width+Length)return default;
            int direction=(roll & 0x80000000u)==0?1:-1;
            int distance=Math.Max(0,elapsed)*Speed;
            return new MetroPass(direction,direction>0?distance:width-distance,elapsed);
        }
    }

    public sealed partial class BattleSimulation
    {
        public bool HasMetro { get; private set; }
        public MetroPass Train => HasMetro && Mode==BattleMode.TeamBattle && MatchStarted
            ? MetroPass.At(ArenaEventSeed,Tick,Width) : default;

        void StepMetro()
        {
            var pass=Train;
            if(!pass.Crossing)return;
            var hull=pass.Hull;
            // Contact is lethal like sinking. Kill handles the usual life,
            // respawn, explosion, removal and match-result path. No shooter.
            foreach(var tank in Tanks)
            {
                if(!tank.Alive || !hull.Overlaps(tank.Bounds))continue;
                if(tank.Player)Kill(tank);
                else
                {
                    // NPC combat kills award score. A passing train has no owner.
                    tank.Alive=false;
                    TankDestroyed?.Invoke(tank);
                }
            }
        }
    }
}
#endif
