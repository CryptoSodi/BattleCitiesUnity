#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
namespace BattleCities.Core
{
    // Pure tick lookup shared with the metro. Never advance the combat RNG
    // when seeking, rendering, resuming a checkpoint or running a flight.
    static class ArenaEvents
    {
        public static uint Roll(uint seed,int cycle)
        {
            unchecked
            {
                uint roll=seed+0x9e3779b9u*(uint)(1+cycle);
                roll=(roll^(roll>>16))*0x7feb352du;
                roll=(roll^(roll>>15))*0x846ca68bu;
                return roll^(roll>>16);
            }
        }
    }

    public readonly struct SleighPass
    {
        public const int CycleTicks=1200, FallTicks=49;
        const int Margin=320, Width=832;
        public const int Speed=5;
        public readonly int Direction,Elapsed,DropX,DropY,Release;
        public readonly string Power;
        public bool Active => Direction!=0;
        public int Land => Release+FallTicks;
        public int X => Direction>0 ? Elapsed*Speed-Margin : Width+Margin-Elapsed*Speed;

        SleighPass(uint roll,int elapsed,int direction)
        {
            Direction=direction;
            Elapsed=elapsed;
            // Three matched pairs of clear sites. The ponds have no solid
            // walls and both snow lanes have space for the full pickup box.
            int lane=(int)((roll>>12)%3);
            int x=lane==0?192:352;
            DropX=(roll&0x80000000u)==0?x:Width-x;
            DropY=lane==0?416:lane==1?272:560;
            // Keep a little forward momentum as the parcel leaves the sleigh.
            Release=(Margin+(direction>0?DropX:Width-DropX))/Speed-7;
            switch((roll>>24)&3)
            {
                case 0:Power="shield";break;
                case 1:Power="rapid";break;
                case 2:Power="speed";break;
                default:Power="upgrade";break;
            }
        }

        public static SleighPass At(uint seed,int tick)
        {
            if(seed==0||tick<0)return default;
            int cycle=tick/CycleTicks;
            uint roll=ArenaEvents.Roll(seed,cycle);
            int elapsed=tick%CycleTicks-150-(int)(roll%241);
            if(elapsed<0||elapsed*Speed>Width+2*Margin)return default;
            return new SleighPass(roll,elapsed,((seed^(uint)cycle)&1)==0?1:-1);
        }
    }

    public sealed partial class BattleSimulation
    {
        public bool HasSleigh { get; private set; }
        public uint ArenaEventSeed { get; internal set; }
        public SleighPass Sleigh => HasSleigh && Mode==BattleMode.TeamBattle && MatchStarted && !Won && !Lost
            ? SleighPass.At(ArenaEventSeed,Tick) : default;

        void StepSleigh()
        {
            var pass=Sleigh;
            if(!pass.Active || pass.Elapsed!=pass.Land || PickupType!=null)return;
            PickupX=pass.DropX;
            PickupY=pass.DropY;
            PickupType=pass.Power;
            PickupTime=11;
            PickupClaim=null;
        }
    }
}
#endif
