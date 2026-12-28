namespace BattleCities.Core
{
    public sealed partial class BattleSimulation
    {
        // A compact tactical preview for reviewers. Full input and state checkpoints
        // remain in the recording and can be reproduced independently.
        public int[] CompeteFrame()
        {
            var frame = new int[18];
            frame[0] = BaseAlive ? 1 : 0;
            frame[1] = RivalBaseAlive ? 1 : 0;
            for (int i = 0; i < 4; i++)
            {
                int j = 2 + i * 4;
                frame[j] = frame[j + 1] = -1;
                frame[j + 3] = ResultStats[i].EnemyPlayerKills;
            }
            foreach (var t in Tanks)
            {
                if (!t.Player || !t.Alive || t.Slot < 0 || t.Slot >= 4) continue;
                int j = 2 + t.Slot * 4;
                frame[j] = (int)t.X;
                frame[j + 1] = (int)t.Y;
                frame[j + 2] = t.Health;
            }
            return frame;
        }
    }
}
