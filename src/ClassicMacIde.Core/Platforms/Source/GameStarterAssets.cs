using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Starter assets that go with a game template beyond its code and sprites, so the editors the game's profile shows
/// open on real content (the real-time game gets actors, an animation and a sound effect).
/// </summary>
internal static class GameStarterAssets
{
    public static IReadOnlyDictionary<string, string> For(string templateId)
    {
        if (PortableGameTemplate.BaseId(templateId) == PortableGameTemplate.RaceBaseId)
        {
            var engine = SoundProject.CreateDefault();
            engine.Name = "race";
            return new Dictionary<string, string> { ["race.cmsound"] = engine.ToJson() };
        }

        if (PortableGameTemplate.BaseId(templateId) == PortableGameTemplate.PinballBaseId)
        {
            return new Dictionary<string, string> { ["pinball.cmsound"] = PinballStarterAssets.CreateSound().ToJson() };
        }

        if (PortableGameTemplate.BaseId(templateId) != "cellar-chase")
        {
            return new Dictionary<string, string>();
        }

        var entities = new EntityDocument
        {
            Name = "maze",
            LevelWidth = 216,
            LevelHeight = 136,
            Types =
            [
                new EntityType { Name = "ghost_red", Sprite = "ghost_a0", HitBoxWidth = 8, HitBoxHeight = 8, Speed = 0.9, Behaviour = EntityBehaviour.PatrolPath },
                new EntityType { Name = "ghost_blue", Sprite = "ghost_b0", HitBoxWidth = 8, HitBoxHeight = 8, Speed = 0.8, Behaviour = EntityBehaviour.PatrolPath },
            ],
            Paths =
            [
                new EntityPath
                {
                    Name = "cellar_loop",
                    Closed = true,
                    Points =
                    [
                        new PathPoint { X = 24, Y = 24 },
                        new PathPoint { X = 192, Y = 24 },
                        new PathPoint { X = 192, Y = 112 },
                        new PathPoint { X = 24, Y = 112 },
                    ],
                },
            ],
            Patrols =
            [
                new PatrolRoute { Name = "red1", Type = "ghost_red", Path = "cellar_loop", VisionRange = 60, VisionHalfAngle = 45 },
                new PatrolRoute { Name = "blue1", Type = "ghost_blue", Path = "cellar_loop", VisionRange = 40, VisionHalfAngle = 60 },
            ],
        };

        static AnimFrame Frame(int sprite, int ticks) => new() { SpriteFrame = sprite, DurationTicks = ticks };
        var keeper = new AnimCharacter
        {
            Name = "keeper",
            Sprite = "keeper",
            InitialState = "chomp",
            States = [new AnimState { Name = "chomp", Loop = true, Frames = [Frame(0, 6), Frame(1, 6)] }],
        };
        var animation = new AnimationSet { SpriteDataset = "maze.cmsprites", Characters = [keeper] };

        var sound = SoundProject.CreateDefault();
        sound.Name = "maze";
        return new Dictionary<string, string>
        {
            ["maze.cments"] = entities.ToJson(),
            ["maze.cmanim"] = animation.ToJson(),
            ["maze.cmsound"] = sound.ToJson(),
        };
    }
}
