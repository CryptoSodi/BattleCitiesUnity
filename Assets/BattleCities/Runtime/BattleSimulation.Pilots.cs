using System;

namespace BattleCities.Core
{
    public sealed partial class BattleSimulation
    {
        // Steering is input generation, outside the deterministic Step. Replays
        // record the actual commands and never need to run the controller.
        readonly Command[] pilotInputs = new Command[4];
        readonly int[] pilotTankIds = new int[4];

        internal Command PilotCommand(int slot)
        {
            if (!MatchStarted || Won || Lost) return default;
            TankState tank = null;
            foreach (var t in Tanks)
                if (t.Player && t.Alive && t.Slot == slot) { tank = t; break; }
            if (tank == null) return default;

            // Stagger steering updates. Use ordinary drive, aim and fire inputs.
            int phase = Tick + 7 * slot;
            if (pilotTankIds[slot] != tank.Id || phase % 6 == 0)
            {
                pilotTankIds[slot] = tank.Id;
                var goal = TeamForSlot(slot) == 0 ? RivalBaseBounds : BaseBounds;
                float dx = goal.X + 32 - tank.X, dy = goal.Y + 32 - tank.Y;
                float nearest = Math.Min(280 * 280, dx*dx + dy*dy);
                foreach (var other in Tanks)
                {
                    if (!other.Alive || AreAllies(slot, other.Slot)) continue;
                    float x = other.X - tank.X, y = other.Y - tank.Y;
                    float distance = x*x + y*y;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    dx = x;
                    dy = y;
                }

                bool aligned = Math.Abs(dx) < 26 || Math.Abs(dy) < 26;
                var move = RoutePilot(tank, tank.X + dx, tank.Y + dy);
                var aim = Cardinal(dx, dy);
                pilotInputs[slot] = new Command { Move = move, Aim = aligned || move == null ? aim : move };
            }
            var input = pilotInputs[slot];
            if (phase % 23 == 0 && input.Aim.HasValue)
            {
                // Don't shell our own defensive wall while leaving the spawn lane.
                var home = TeamForSlot(slot) == 0 ? BaseBounds : RivalBaseBounds;
                float x = home.X + 32 - tank.X, y = home.Y + 32 - tank.Y;
                Vector(input.Aim.Value, out float vx, out float vy);
                input.Fire = vx*x + vy*y <= 0 || Math.Abs(vx*y - vy*x) > 96;
            }
            return input;
        }

        // Flood the current board on a half-brick grid. Mark blocked tank
        // centers using expanded rectangles, avoiding a complete physics query
        // per cell. The navigator suggests inputs only. Move enforces collisions.
        sealed class PilotRoutes
        {
            const int Cell = 16, Radius = 32;
            const byte Open = 0, Blocked = 1, Source = 2, DirectionOffset = 3;
            readonly int columns, rows;
            readonly int[] queue;
            readonly byte[] cells;

            internal PilotRoutes(int width, int height)
            {
                columns = (width - 2 * Radius) / Cell + 1;
                rows = (height - 2 * Radius) / Cell + 1;
                cells = new byte[columns * rows];
                queue = new int[cells.Length];
            }

            internal void Clear() => Array.Clear(cells, 0, cells.Length);

            internal void Block(Box b)
            {
                int left = Math.Max(0, (int)Math.Floor((b.X - 2 * Radius) / Cell) + 1);
                int top = Math.Max(0, (int)Math.Floor((b.Y - 2 * Radius) / Cell) + 1);
                int right = Math.Min(columns, (int)Math.Ceiling(b.Right / Cell));
                int bottom = Math.Min(rows, (int)Math.Ceiling(b.Bottom / Cell));
                for (int y = top; y < bottom; ++y)
                    for (int x = left; x < right; ++x) cells[y * columns + x] = Blocked;
            }

            internal Facing? Find(TankState tank, float x, float y)
            {
                int sx = Math.Clamp((int)Math.Round((tank.X - Radius) / Cell), 0, columns - 1);
                int sy = Math.Clamp((int)Math.Round((tank.Y - Radius) / Cell), 0, rows - 1);
                int best = sy * columns + sx, end = 1;
                cells[best] = Source;
                queue[0] = best;
                float distance = float.MaxValue;
                for (int i = 0; i < end; ++i)
                {
                    int index = queue[i], col = index % columns, row = index / columns;
                    float dx = x - (Radius + Cell * col), dy = y - (Radius + Cell * row);
                    float score = dx*dx + dy*dy;
                    if (score < distance) { best = index; distance = score; }
                    if (distance <= 64 * 64) break;
                    byte prior = cells[index];
                    if (row > 0) Visit(index - columns, Facing.Up, prior, ref end);
                    if (row + 1 < rows) Visit(index + columns, Facing.Down, prior, ref end);
                    if (col > 0) Visit(index - 1, Facing.Left, prior, ref end);
                    if (col + 1 < columns) Visit(index + 1, Facing.Right, prior, ref end);
                }
                if (cells[best] == Source) return null;
                return (Facing)(cells[best] - DirectionOffset);
            }

            void Visit(int next, Facing dir, byte prior, ref int end)
            {
                if (cells[next] != Open) return;
                cells[next] = prior == Source ? (byte)(DirectionOffset + (int)dir) : prior;
                queue[end++] = next;
            }
        }

        PilotRoutes pilotRoutes;
        Facing? RoutePilot(TankState tank, float x, float y)
        {
            pilotRoutes ??= new PilotRoutes(Width, Height);
            pilotRoutes.Clear();
            pilotRoutes.Block(BaseBounds);
            pilotRoutes.Block(RivalBaseBounds);
            foreach (var wall in Terrain)
                if (wall.Alive && wall.Solid) pilotRoutes.Block(wall.Bounds);
            foreach (var turret in Turrets)
                if (turret.BlocksPath) pilotRoutes.Block(turret.BlockingBounds);
            foreach (var t in Tanks)
                if (t.Alive && t.Id != tank.Id) pilotRoutes.Block(t.MovementBounds);
            foreach (var d in LandDrones)
                if (d.Alive) pilotRoutes.Block(d.Bounds);
            return pilotRoutes.Find(tank, x, y);
        }
    }
}
