using System;

namespace BattleCities.Core
{
    public sealed partial class BattleSimulation
    {
        // Only the host generates pilot commands. Replays record them like player input.
        struct PilotDrive
        {
            public int TankId, RerouteAt, TargetId;
            public Facing? Move;
            public float TurnAt;

            public bool AtTurn(TankState tank)
            {
                if (!Move.HasValue) return false;
                Vector(Move.Value, out float x, out float y);
                // A tick can carry us past a grid line. Turn on the closest tick,
                // leaving final alignment to the same movement assist players get.
                return TurnAt - (x * tank.X + y * tank.Y) <= tank.Speed * tank.TerrainSpeedMultiplier * StepSeconds * .5f;
            }
        }

        readonly PilotDrive[] pilotDrives = new PilotDrive[MaxPlayers];

        internal Command PilotCommand(int slot)
        {
            if (!MatchStarted || Won || Lost) return default;
            TankState tank = null;
            foreach (var t in Tanks)
                if (t.Player && t.Alive && t.Slot == slot) { tank = t; break; }
            if (tank == null) return default;

            var goal = TeamForSlot(slot) == 0 ? RivalBaseBounds : BaseBounds;
            float gx = goal.X + 32, gy = goal.Y + 32;
            ref var drive = ref pilotDrives[slot];
            if (drive.TankId != tank.Id || Tick >= drive.RerouteAt || drive.AtTurn(tank)
                || (drive.Move.HasValue && !tank.Moving))
            {
                // Route to a firing position, never to a moving tank's occupied center.
                var rival = PilotRival(tank, drive.TankId == tank.Id ? drive.TargetId : 0, gx, gy);
                drive = RoutePilot(tank, gx, gy, rival);
                drive.TankId = tank.Id;
                drive.RerouteAt = Tick + (drive.Move.HasValue ? 30 : 12) + slot;
            }

            // The hull follows the route even when the gun tracks a passing rival.
            Facing aim = drive.Move ?? Cardinal(gx - tank.X, gy - tank.Y);
            float nearest = Math.Min(280 * 280, DistanceSquared(gx, gy, tank.X, tank.Y));
            foreach (var other in Tanks)
            {
                if (!other.Alive || AreAllies(slot, other.Slot)) continue;
                float dx = other.X - tank.X, dy = other.Y - tank.Y;
                float distance = dx*dx + dy*dy;
                if (distance >= nearest || (Math.Abs(dx) >= 26 && Math.Abs(dy) >= 26)) continue;
                nearest = distance;
                aim = Cardinal(dx, dy);
            }

            var input = new Command { Move = drive.Move, Aim = aim };
            if ((Tick + 7 * slot) % 23 == 0)
            {
                // Don't shell our own defensive wall while leaving the spawn lane.
                var home = TeamForSlot(slot) == 0 ? BaseBounds : RivalBaseBounds;
                float x = home.X + 32 - tank.X, y = home.Y + 32 - tank.Y;
                Vector(aim, out float vx, out float vy);
                input.Fire = vx*x + vy*y <= 0 || Math.Abs(vx*y - vy*x) > 96;
            }
            return input;
        }

        // Hold a target through a short detour without switching between similar
        // distances on every turn. A new tank (including a respawn) starts fresh.
        TankState PilotRival(TankState tank, int target, float gx, float gy)
        {
            float goal = DistanceSquared(gx, gy, tank.X, tank.Y);
            float nearest = Math.Min(280 * 280, goal);
            TankState rival = null;
            foreach (var other in Tanks)
            {
                if (!other.Alive || AreAllies(tank.Slot, other.Slot)) continue;
                float distance = DistanceSquared(other.X, other.Y, tank.X, tank.Y);
                if (other.Id == target && distance < 336 * 336 && distance < goal) return other;
                if (distance >= nearest) continue;
                nearest = distance;
                rival = other;
            }
            return rival;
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

            internal PilotDrive Find(TankState tank, float x, float y, TankState rival)
            {
                int sx = Math.Clamp((int)Math.Round((tank.X - Radius) / Cell), 0, columns - 1);
                int sy = Math.Clamp((int)Math.Round((tank.Y - Radius) / Cell), 0, rows - 1);
                int start = sy * columns + sx, best = start, end = 1;
                cells[start] = Source;
                queue[0] = start;
                float distance = float.MaxValue;
                int target = 0, depth = 0, nextLayer = 1;
                for (int i = 0; i < end; ++i)
                {
                    int index = queue[i], col = index % columns, row = index / columns;
                    float dx = x - (Radius + Cell * col), dy = y - (Radius + Cell * row);
                    float score = dx*dx + dy*dy;
                    if (score < distance) { best = index; distance = score; }
                    if (i == nextLayer) { ++depth; nextLayer = end; }
                    // Only break off the advance for a firing lane close by.
                    // The rival need not sit exactly on the navigation grid.
                    if (rival != null && depth <= 16)
                    {
                        float rx = Math.Abs(rival.X - (Radius + Cell * col));
                        float ry = Math.Abs(rival.Y - (Radius + Cell * row));
                        if (Math.Min(rx, ry) <= Cell && Math.Max(rx, ry) <= 80)
                        {
                            best = index;
                            target = rival.Id;
                            break;
                        }
                    }
                    // A defended eagle is surrounded by a full 32-unit wall.
                    if ((Math.Abs(dx) <= Cell || Math.Abs(dy) <= Cell) &&
                        Math.Max(Math.Abs(dx), Math.Abs(dy)) <= 96)
                    {
                        best = index;
                        break;
                    }
                    if (row > 0) Visit(index - columns, Facing.Up, ref end);
                    if (row + 1 < rows) Visit(index + columns, Facing.Down, ref end);
                    if (col > 0) Visit(index - 1, Facing.Left, ref end);
                    if (col + 1 < columns) Visit(index + 1, Facing.Right, ref end);
                }
                if (best == start) return new PilotDrive { TargetId = target };

                // Follow the parent links back to the first straight leg. Keep its
                // endpoint so a new decision cannot overshoot a narrow opening.
                int corner = best;
                Facing direction = default;
                for (int node = best; node != start;)
                {
                    var step = (Facing)(cells[node] - DirectionOffset);
                    if (step != direction) { corner = node; direction = step; }
                    node += step == Facing.Up ? columns : step == Facing.Down ? -columns :
                            step == Facing.Left ? 1 : -1;
                }
                Vector(direction, out float vx, out float vy);
                return new PilotDrive {
                    Move = direction, TargetId = target,
                    TurnAt = vx * (Radius + Cell * (corner % columns)) + vy * (Radius + Cell * (corner / columns))
                };
            }

            void Visit(int next, Facing dir, ref int end)
            {
                if (cells[next] != Open) return;
                cells[next] = (byte)(DirectionOffset + (int)dir);
                queue[end++] = next;
            }
        }

        PilotRoutes pilotRoutes;
        PilotDrive RoutePilot(TankState tank, float x, float y, TankState rival)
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
            return pilotRoutes.Find(tank, x, y, rival);
        }
    }
}
