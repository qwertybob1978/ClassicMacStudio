namespace ClassicMacIde.Core.Assets;

/// <summary>A ready-made six-state fighter and a tiny generated sprite sheet for it (used by the editor and tests).</summary>
public static class AnimationSamples
{
    public const int SpriteWidth = 32;
    public const int SpriteHeight = 48;
    public const int FrameCount = 13;

    public static AnimationSet Fighter()
    {
        static AnimFrame F(int sprite, int ticks, int dx = 0, int dy = 0, params HitBox[] boxes) =>
            new() { SpriteFrame = sprite, DurationTicks = ticks, OffsetX = dx, OffsetY = dy, Boxes = [.. boxes] };

        static HitBox Hurt(int x, int y, int w, int h) => new() { Kind = HitBoxKind.Hurt, X = x, Y = y, Width = w, Height = h };
        var push = new HitBox { Kind = HitBoxKind.Push, X = 10, Y = 12, Width = 12, Height = 36 };
        var ground = new HitBox { Kind = HitBoxKind.Ground, X = 8, Y = 46, Width = 16, Height = 2 };
        var body = Hurt(8, 4, 16, 42);

        var strike = F(9, 4, 0, 0, Hurt(8, 4, 16, 42), push, new HitBox { Kind = HitBoxKind.Attack, X = 24, Y = 14, Width = 8, Height = 8 });
        strike.Attack = new AttackData { Damage = 8, KnockbackX = 3, KnockbackY = 0, HitStunTicks = 14 };

        var state = (string name, bool loop, AnimFrame[] frames, AnimTransition[] transitions) =>
            new AnimState { Name = name, Loop = loop, Frames = [.. frames], Transitions = [.. transitions] };

        static AnimTransition T(string trigger, string target, int start = 0, int end = -1) =>
            new() { Trigger = trigger, Target = target, WindowStart = start, WindowEnd = end };

        var fighter = new AnimCharacter
        {
            Name = "fighter",
            Sprite = "fighter",
            InitialState = "idle",
            States =
            [
                state("idle", true, [F(0, 8, 0, 0, body, push, ground), F(1, 8, 0, 0, body, push, ground)],
                [T("input:left", "walk"), T("input:right", "walk"), T("input:up", "jump"), T("input:punch", "attack1"), T("input:guard", "block"), T("cond:hit", "hurt")]),
                state("walk", true, [F(2, 5, 1, 0, body, push, ground), F(3, 5, 1, 0, body, push, ground), F(4, 5, 1, 0, body, push, ground), F(5, 5, 1, 0, body, push, ground)],
                [T("cond:stopped", "idle"), T("input:up", "jump"), T("input:punch", "attack1"), T("cond:hit", "hurt")]),
                state("jump", false, [F(6, 6, 0, -6, body, push), F(7, 12, 0, -14, body, push), F(6, 6, 0, -6, body, push)],
                [T("end", "idle"), T("cond:hit", "hurt")]),
                state("attack1", false, [F(8, 4, 0, 0, body, push, ground), strike, F(10, 8, 0, 0, body, push, ground)],
                [T("end", "idle"), T("input:punch", "attack1", 8, 16), T("cond:hit", "hurt")]),
                state("hurt", false, [F(11, 14, -2, 0, Hurt(8, 6, 16, 40), push, ground)], [T("end", "idle")]),
                state("block", true, [F(12, 6, 0, 0, Hurt(6, 6, 20, 40), push, ground)], [T("cond:released", "idle")]),
            ],
            Moves =
            [
                new AnimMove { Name = "Punch", Inputs = ["punch"], State = "attack1" },
                new AnimMove { Name = "Jump", Inputs = ["up"], State = "jump" },
                new AnimMove { Name = "Dash punch", Inputs = ["right", "right", "punch"], State = "attack1" },
            ],
        };
        return new AnimationSet { SpriteDataset = "fighter.cmsprites", Characters = [fighter] };
    }

    /// <summary>A small 4-colour sprite sheet: a stick figure whose limbs move with the frame number.</summary>
    public static SpriteDataset FighterSprites()
    {
        var dataset = new SpriteDataset { PlatformId = "generic" };
        dataset.Palette.AddRange(RetroPalette.GrayRamp(4).Colors);
        var sprite = new DatasetSprite("fighter", SpriteWidth, SpriteHeight, "indexed-4", 4);
        for (var f = 0; f < FrameCount; f++)
        {
            var frame = sprite.AddFrame();
            var lean = f == 11 ? -2 : 0;
            var crouch = f is 6 or 7 ? 10 : 0;
            Rect(frame, 12 + lean, 4 + crouch, 8, 8, 3);
            Rect(frame, 10 + lean, 12 + crouch, 12, 18, 2);
            var stride = f is >= 2 and <= 5 ? ((f % 2) == 0 ? 3 : -3) : 0;
            Rect(frame, 10 + stride, 30, 5, 16 - crouch, 1);
            Rect(frame, 17 - stride, 30, 5, 16 - crouch, 1);
            var reach = f == 9 ? 10 : f == 8 ? -2 : 0;
            Rect(frame, 20, f == 12 ? 12 : 16, 6 + reach, 4, 3);
        }

        dataset.Sprites.Add(sprite);
        return dataset;
    }

    private static void Rect(IndexedBitmap bitmap, int x, int y, int w, int h, int color)
    {
        for (var yy = y; yy < y + h; yy++)
        {
            for (var xx = x; xx < x + w; xx++)
            {
                if (bitmap.Contains(xx, yy))
                {
                    bitmap.Set(xx, yy, color);
                }
            }
        }
    }
}
