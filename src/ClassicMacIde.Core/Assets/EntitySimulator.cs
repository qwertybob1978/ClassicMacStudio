namespace ClassicMacIde.Core.Assets;

/// <summary>A live entity inside the simulator.</summary>
public sealed class SimEntity
{
    public int Id { get; init; }
    public required EntityType Type { get; init; }
    public double X { get; set; }
    public double Y { get; set; }
    public double BaseX { get; set; }
    public double BaseY { get; set; }
    public int HitPoints { get; set; }
    public int Age { get; set; }
    /// <summary>Direction of travel in degrees (0 = right, 90 = down).</summary>
    public double Heading { get; set; }
    public EntityBehaviour Behaviour { get; set; }
    public int FireInterval { get; set; }
    public string? PatrolName { get; init; }
    public PatrolRoute? Patrol { get; init; }
    public bool Alerted { get; set; }
    internal List<(double X, double Y)>? Route { get; set; }
    internal List<double>? RouteSpeed { get; set; }
    internal List<int>? RouteWait { get; set; }
    internal int RouteIndex { get; set; }
    internal int RouteDirection { get; set; } = 1;
    internal int WaitLeft { get; set; }
    internal bool RouteClosed { get; set; }
}

/// <summary>A shot fired by a turret or boss.</summary>
public sealed class SimBullet
{
    public double X { get; set; }
    public double Y { get; set; }
    public double VX { get; init; }
    public double VY { get; init; }
}

/// <summary>
/// Steps an <see cref="EntityDocument"/> forward one tick at a time, deterministically (no clock, no random numbers),
/// so the editor's playback preview and the unit tests see the same thing every time.
/// </summary>
public sealed class EntitySimulator
{
    private const double Margin = 64;
    private const double BulletSpeed = 2;
    private const double HomingTurnRate = 3;

    private readonly EntityDocument _document;
    private readonly List<SimEntity> _entities = [];
    private readonly List<SimBullet> _bullets = [];
    private readonly List<(int Due, WaveSpawn Spawn, int Index, int Count)> _pending = [];
    private readonly HashSet<(string, int)> _firedWaves = [];
    private readonly HashSet<(int, string)> _firedPhases = [];
    private int _nextId = 1;

    public EntitySimulator(EntityDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        _document = document;
        TargetX = document.LevelWidth / 2.0;
        TargetY = document.LevelHeight - 24;
        foreach (var patrol in document.Patrols)
        {
            if (document.FindType(patrol.Type) is { } type && document.FindPath(patrol.Path) is { } path && path.Points.Count >= 2)
            {
                var entity = NewEntity(type, path.Points[0].X, path.Points[0].Y, path, patrol);
                entity.Behaviour = EntityBehaviour.PatrolPath;
            }
        }
    }

    public int Tick { get; private set; }

    public double Scroll => Tick * _document.ScrollSpeed;

    /// <summary>The player (or target) position that chase, flee, homing, aimed shots and vision use.</summary>
    public double TargetX { get; set; }

    public double TargetY { get; set; }

    public int AlertCount { get; private set; }

    public void Target(double x, double y) { TargetX = x; TargetY = y; }

    public IReadOnlyList<SimEntity> Entities => _entities;

    public IReadOnlyList<SimBullet> Bullets => _bullets;

    public void Run(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            Step();
        }
    }

    public void Step()
    {
        Tick++;
        TriggerWaves();
        ReleasePending();
        foreach (var entity in _entities.ToArray())
        {
            entity.Age++;
            Move(entity);
            CheckPhases(entity);
            Fire(entity);
            CheckVision(entity);
        }

        foreach (var bullet in _bullets)
        {
            bullet.X += bullet.VX;
            bullet.Y += bullet.VY;
        }

        _bullets.RemoveAll(b => Outside(b.X, b.Y));
        _entities.RemoveAll(e => e.Patrol is null && e.HitPoints >= 0 && Outside(e.X, e.Y) && e.Age > 1);
    }

    /// <summary>Removes an entity as if destroyed.</summary>
    public void Kill(SimEntity entity) => _entities.Remove(entity);

    /// <summary>True when the entity sees the target: inside its vision range and cone (patrols only).</summary>
    public bool Sees(SimEntity entity)
    {
        if (entity.Patrol is not { } patrol)
        {
            return false;
        }

        var dx = TargetX - entity.X;
        var dy = TargetY - entity.Y;
        if (Math.Sqrt((dx * dx) + (dy * dy)) > patrol.VisionRange)
        {
            return false;
        }

        var toTarget = Math.Atan2(dy, dx) * 180 / Math.PI;
        var difference = Math.Abs(((toTarget - entity.Heading + 540) % 360) - 180);
        return difference <= patrol.VisionHalfAngle;
    }

    private bool Outside(double x, double y) => x < -Margin || y < -Margin || x > _document.LevelWidth + Margin || y > _document.LevelHeight + Margin;

    private void TriggerWaves()
    {
        foreach (var wave in _document.Waves)
        {
            for (var repeat = 0; repeat <= wave.Repeat; repeat++)
            {
                var at = wave.At + (repeat * wave.RepeatInterval);
                var reached = wave.Trigger == WaveTrigger.Time ? Tick >= at : Scroll >= at;
                if (reached && _firedWaves.Add((wave.Name, repeat)))
                {
                    QueueWave(wave);
                }
            }
        }
    }

    private void QueueWave(SpawnWave wave)
    {
        foreach (var spawn in wave.Spawns)
        {
            for (var index = 0; index < Math.Max(1, spawn.Count); index++)
            {
                _pending.Add((Tick + (index * spawn.Spacing), spawn, index, Math.Max(1, spawn.Count)));
            }
        }
    }

    private void ReleasePending()
    {
        foreach (var item in _pending.Where(p => p.Due <= Tick).ToArray())
        {
            _pending.Remove(item);
            if (_document.FindType(item.Spawn.Type) is not { } type)
            {
                continue;
            }

            var (ox, oy) = FormationOffset(item.Spawn, item.Index, item.Count);
            var path = item.Spawn.Path.Length > 0 ? _document.FindPath(item.Spawn.Path) : null;
            var entity = NewEntity(type, item.Spawn.X + ox, item.Spawn.Y + oy, path is { Points.Count: >= 2 } ? path : null, null);
            if (entity.Route is not null)
            {
                entity.Behaviour = EntityBehaviour.PatrolPath;
            }
        }
    }

    internal static (double X, double Y) FormationOffset(WaveSpawn spawn, int index, int count)
    {
        var s = spawn.FormationSpacing;
        var centered = index - ((count - 1) / 2.0);
        return spawn.Formation switch
        {
            Formation.Line => (centered * s, 0),
            Formation.Column => (0, -index * s),
            Formation.Vee => (centered * s, -Math.Abs(centered) * s),
            Formation.Circle => (Math.Cos(2 * Math.PI * index / count) * s, Math.Sin(2 * Math.PI * index / count) * s),
            _ => (0, 0),
        };
    }

    private SimEntity NewEntity(EntityType type, double x, double y, EntityPath? path, PatrolRoute? patrol)
    {
        var entity = new SimEntity
        {
            Id = _nextId++,
            Type = type,
            X = x,
            Y = y,
            BaseX = x,
            BaseY = y,
            HitPoints = type.HitPoints,
            Heading = type.Direction,
            Behaviour = type.Behaviour,
            FireInterval = type.FireInterval,
            Patrol = patrol,
            PatrolName = patrol?.Name,
        };
        if (path is not null)
        {
            var flat = path.Flatten();
            entity.Route = flat;
            entity.RouteClosed = path.Closed && path.Points.Count > 2;
            // Speeds and waits are per anchor point; the flattened polyline keeps one entry per anchor for polylines.
            entity.RouteSpeed = [];
            entity.RouteWait = [];
            var perAnchor = path.Kind == PathKind.Bezier ? 12 : 1;
            for (var i = 0; i < flat.Count; i++)
            {
                var segment = i == 0 ? 0 : (i - 1) / perAnchor;
                entity.RouteSpeed.Add(path.Points[Math.Min(segment, path.Points.Count - 1)].Speed);
                entity.RouteWait.Add(i % perAnchor == 0 ? path.Points[(i / perAnchor) % path.Points.Count].Wait : 0);
            }

            entity.RouteIndex = 1;
            if (flat.Count > 1)
            {
                entity.Heading = Math.Atan2(flat[1].Y - flat[0].Y, flat[1].X - flat[0].X) * 180 / Math.PI;
            }
        }

        _entities.Add(entity);
        return entity;
    }

    private void Move(SimEntity e)
    {
        if (e.Route is not null)
        {
            FollowRoute(e);
            return;
        }

        var speed = e.Type.Speed;
        var radians = e.Heading * Math.PI / 180;
        switch (e.Behaviour)
        {
            case EntityBehaviour.Static:
                break;
            case EntityBehaviour.Linear:
            case EntityBehaviour.Turret:
                e.Heading = e.Type.Direction;
                e.X += Math.Cos(e.Heading * Math.PI / 180) * speed;
                e.Y += Math.Sin(e.Heading * Math.PI / 180) * speed;
                break;
            case EntityBehaviour.Sine:
            {
                var direction = e.Type.Direction * Math.PI / 180;
                e.BaseX += Math.Cos(direction) * speed;
                e.BaseY += Math.Sin(direction) * speed;
                var offset = e.Type.Amplitude * Math.Sin(2 * Math.PI * e.Age / Math.Max(1, e.Type.Period));
                e.X = e.BaseX - (Math.Sin(direction) * offset);
                e.Y = e.BaseY + (Math.Cos(direction) * offset);
                break;
            }

            case EntityBehaviour.Chase:
            case EntityBehaviour.Flee:
            {
                var dx = TargetX - e.X;
                var dy = TargetY - e.Y;
                var length = Math.Sqrt((dx * dx) + (dy * dy));
                if (length > 0.0001)
                {
                    var sign = e.Behaviour == EntityBehaviour.Chase ? 1 : -1;
                    var step = Math.Min(speed, e.Behaviour == EntityBehaviour.Chase ? length : speed);
                    e.X += sign * dx / length * step;
                    e.Y += sign * dy / length * step;
                    e.Heading = Math.Atan2(sign * dy, sign * dx) * 180 / Math.PI;
                }

                break;
            }

            case EntityBehaviour.Bounce:
            {
                var vx = Math.Cos(radians) * speed;
                var vy = Math.Sin(radians) * speed;
                e.X += vx;
                e.Y += vy;
                if (e.X < 0 || e.X > _document.LevelWidth)
                {
                    e.X = Math.Clamp(e.X, 0, _document.LevelWidth);
                    e.Heading = 180 - e.Heading;
                }

                if (e.Y < 0 || e.Y > _document.LevelHeight)
                {
                    e.Y = Math.Clamp(e.Y, 0, _document.LevelHeight);
                    e.Heading = -e.Heading;
                }

                e.Heading = ((e.Heading % 360) + 360) % 360;
                break;
            }

            case EntityBehaviour.Homing:
            {
                var want = Math.Atan2(TargetY - e.Y, TargetX - e.X) * 180 / Math.PI;
                var diff = ((want - e.Heading + 540) % 360) - 180;
                e.Heading += Math.Clamp(diff, -HomingTurnRate, HomingTurnRate);
                e.X += Math.Cos(e.Heading * Math.PI / 180) * speed;
                e.Y += Math.Sin(e.Heading * Math.PI / 180) * speed;
                break;
            }

            case EntityBehaviour.PatrolPath:
                break;
        }
    }

    private void FollowRoute(SimEntity e)
    {
        var route = e.Route!;
        if (e.WaitLeft > 0)
        {
            e.WaitLeft--;
            return;
        }

        var budget = e.Type.Speed;
        while (budget > 0)
        {
            var (tx, ty) = route[e.RouteIndex];
            var segmentSpeed = e.RouteSpeed![e.RouteIndex];
            var speed = segmentSpeed > 0 ? segmentSpeed : e.Type.Speed;
            var dx = tx - e.X;
            var dy = ty - e.Y;
            var distance = Math.Sqrt((dx * dx) + (dy * dy));
            var step = Math.Min(budget, speed);
            if (distance > 0.0001)
            {
                e.Heading = Math.Atan2(dy, dx) * 180 / Math.PI;
            }

            if (distance > step)
            {
                e.X += dx / distance * step;
                e.Y += dy / distance * step;
                return;
            }

            e.X = tx;
            e.Y = ty;
            budget -= Math.Max(step, 0.0001);
            var wait = e.RouteWait![e.RouteIndex];
            var next = e.RouteIndex + e.RouteDirection;
            if (next >= route.Count)
            {
                if (e.Patrol is null)
                {
                    _entities.Remove(e);
                    return;
                }

                if (e.RouteClosed)
                {
                    next = 1; // the flattened closed path ends on the start point; wrap to its second point
                    e.X = route[0].X;
                    e.Y = route[0].Y;
                }
                else
                {
                    e.RouteDirection = -1;
                    next = route.Count - 2;
                }
            }
            else if (next < 0)
            {
                e.RouteDirection = 1;
                next = 1;
            }

            e.RouteIndex = next;
            if (wait > 0)
            {
                e.WaitLeft = wait;
                return;
            }
        }
    }

    private void CheckPhases(SimEntity e)
    {
        foreach (var phase in _document.BossPhases)
        {
            if (phase.Boss != e.Type.Name || e.Type.HitPoints == 0)
            {
                continue;
            }

            var percent = e.HitPoints * 100.0 / e.Type.HitPoints;
            if (percent <= phase.BelowPercent && _firedPhases.Add((e.Id, phase.Name)))
            {
                e.Behaviour = phase.Behaviour;
                e.FireInterval = phase.FireInterval;
                if (phase.Wave.Length > 0 && _document.Waves.FirstOrDefault(w => w.Name == phase.Wave) is { } wave)
                {
                    QueueWave(wave);
                }
            }
        }
    }

    private void Fire(SimEntity e)
    {
        if (e.FireInterval <= 0 || e.Age % e.FireInterval != 0 || e.Y < 0)
        {
            return;
        }

        var dx = TargetX - e.X;
        var dy = TargetY - e.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 0.0001)
        {
            return;
        }

        _bullets.Add(new SimBullet { X = e.X, Y = e.Y, VX = dx / length * BulletSpeed, VY = dy / length * BulletSpeed });
    }

    private void CheckVision(SimEntity e)
    {
        var sees = Sees(e);
        if (sees && !e.Alerted)
        {
            AlertCount++;
        }

        e.Alerted = sees;
    }
}
