using UnityEngine;

public enum RuneKind
{
    Anchor, Bait, Banish, Beacon, Blood, Bounce, Chain, Conduit, Crowd, Cursed,
    Debt, Echo, Eclipse, Fading, Fire, Frenzy, Frost, Gale, Gravity, Grudge,
    Harvest, Hollow, Hunger, Hush, Inverse, Kindred, LastBreath, Linger, LoneWolf, Magnet,
    Mimic, Mirror, Name, Oath, Omen, Orbit, Overflow, Parasite, Phoenix, Pierce,
    Plague, Repulse, Rhythm, Rot, Sacrifice, Scavenger, Seek, Shatter, Split, Stampede,
    Static, Stone, Swift, Thorns, Thunder, Tide, Time, Venom, Void, Volatile,
    Wake, Wild
}

public struct RuneEffect
{
    public int level;
    public float strength;
}

public class RuneDef
{
    public RuneKind kind;
    public string name;
    public string[] levels;
    public Color color;
}

public class RuneItem
{
    public RuneKind kind;
    public int level;

    public int uses;
    public bool fed;
    public string namedType;

    public RuneItem(RuneKind kind, int level = 1)
    {
        this.kind = kind;
        this.level = level;
    }
    public RuneDef Def => RuneLibrary.Get(kind);
    public string Name => Def.name;
    public string Text => Def.levels[Mathf.Clamp(level, 1, RuneLibrary.MaxLevel) - 1];
}

public static class RuneLibrary
{
    public const int MaxLevel = 3;
    public static readonly int KindCount = System.Enum.GetValues(typeof(RuneKind)).Length;

    static Color C(int hex)
    {
        return new Color32((byte)((hex >> 16) & 255), (byte)((hex >> 8) & 255), (byte)(hex & 255), 255);
    }

    static RuneDef R(RuneKind kind, string name, Color color, string l1, string l2, string l3)
    {
        return new RuneDef { kind = kind, name = name, color = color, levels = new[] { l1, l2, l3 } };
    }

    static readonly RuneDef[] table = Build();

    static RuneDef[] Build()
    {
        RuneDef[] list =
        {
            R(RuneKind.Anchor, "Anchor", C(0x6FA8DC),
                "+50% power while you stand still",
                "+100% power while standing still, and you take 20% less damage",
                "+150% power while standing still, and the sigil casts a second time"),
            R(RuneKind.Bait, "Bait", C(0xE6B450),
                "Each cast leaves a lure that pulls nearby enemies toward it",
                "Bigger lure, and lured enemies move 20% slower",
                "Huge lure, and enemies are stunned when they reach it"),
            R(RuneKind.Banish, "Banish", C(0x9B7EDE),
                "Hits have a 5% chance to teleport the enemy far offscreen",
                "10% chance, and banished enemies come back weakened",
                "15% chance, and bosses are shoved back instead"),
            R(RuneKind.Beacon, "Beacon", C(0xFFE066),
                "Marks the nearest enemy, and all your sigils aim at marked enemies first",
                "The mark lasts longer, and marked enemies take 20% more damage",
                "Marks two enemies, and killing a marked enemy takes 1s off every cooldown"),
            R(RuneKind.Blood, "Blood", C(0xC0392B),
                "+40% power, but every cast costs 3% of your max health",
                "+70% power, same health cost",
                "+100% power, and kills heal you for 5% of max health"),
            R(RuneKind.Bounce, "Bounce", SygilPalette.Sky,
                "Projectile sigils only: shots ricochet once",
                "Shots ricochet 3 times",
                "Shots ricochet 5 times and gain power with every bounce"),
            R(RuneKind.Chain, "Chain", SygilPalette.Butter,
                "After this sigil casts, the next sigil in your bar casts too",
                "Triggered sigils get +25% power",
                "Triggers the next two sigils"),
            R(RuneKind.Conduit, "Conduit", SygilPalette.Mint,
                "Lends this sigil's runes to the sigil on its right at half strength",
                "Lends them to both neighbors at 65% strength",
                "Lends them to every sigil at full strength"),
            R(RuneKind.Crowd, "Crowd", SygilPalette.Coral,
                "+5% power for each enemy near you, up to 5 enemies, but -10% power when almost alone",
                "+8% power per enemy, up to 8 enemies",
                "+10% power per enemy, up to 12 enemies, and no penalty when alone"),
            R(RuneKind.Cursed, "Cursed", C(0x7B2D8E),
                "+40% power, and once equipped it cannot be removed",
                "+70% power, still cannot be removed",
                "+100% power, and enemies you hit take 15% more damage"),
            R(RuneKind.Debt, "Debt", C(0xB8860B),
                "Casts alternate: one with almost no cooldown, then one with double cooldown",
                "The slow cast only has 1.5x cooldown",
                "One free cast now, and you repay 1.5x cooldown 10 seconds later"),
            R(RuneKind.Echo, "Echo", C(0x7FD1D9),
                "Repeats every cast 0.5s later at 50% power",
                "The repeat is at 75% power",
                "Repeats twice, both at 75% power"),
            R(RuneKind.Eclipse, "Eclipse", C(0x4B3F72),
                "Each cast leaves a dark zone for 4s, and enemies inside lose track of you and wander",
                "Bigger zone, and enemies inside move 15% slower",
                "Huge zone, and enemies inside take 30% more damage"),
            R(RuneKind.Fading, "Fading", C(0xBFC9D9),
                "+10% power for every cast, and the rune vanishes after 10 casts",
                "+15% power per cast, and it vanishes after 12 casts",
                "+20% power per cast, and when it vanishes it explodes in a huge blast"),
            R(RuneKind.Fire, "Fire", C(0xFF6A3D),
                "Hits set enemies on fire for 3 seconds",
                "Burns for 5 seconds and deals more damage",
                "Burning enemies also set fire to enemies next to them"),
            R(RuneKind.Frenzy, "Frenzy", C(0xE8505B),
                "Hit enemies attack each other for 2s",
                "Lasts 4s, and frenzied enemies deal 30% more damage",
                "Lasts 6s, and frenzied enemies explode when they die"),
            R(RuneKind.Frost, "Frost", C(0x9AD9FF),
                "Hits slow enemies by 20%",
                "Slows by 35%, and enough hits freeze an enemy for 1s",
                "Slows by 50%, and frozen enemies take 50% more damage"),
            R(RuneKind.Gale, "Gale", C(0xB5EAD7),
                "Projectiles fly 20% faster, and hits shove enemies back a little",
                "40% faster, and a stronger shove",
                "60% faster, and shoved enemies take damage when they crash into another enemy"),
            R(RuneKind.Gravity, "Gravity", C(0x5E4B8B),
                "Each cast leaves a vortex that drags nearby enemies toward its center",
                "Bigger vortex and a stronger pull",
                "Huge vortex, and enemies at its center take damage"),
            R(RuneKind.Grudge, "Grudge", C(0x8C3B3B),
                "+30% power against the enemy type that last hurt you",
                "+60% power against that type",
                "+100% power against that type, and they drop extra XP"),
            R(RuneKind.Harvest, "Harvest", C(0xD4A017),
                "Every kill stores a charge, up to 5. Your next cast spends them all for +10% power each",
                "Up to 8 charges, +15% power each",
                "Up to 10 charges, +20% each, and a full stack triggers a free cast"),
            R(RuneKind.Hollow, "Hollow", C(0xDADADA),
                "While you are at full health this sigil has almost no cooldown",
                "Works while you are above 80% health",
                "Works above 60% health, and +30% power at full health"),
            R(RuneKind.Hunger, "Hunger", C(0xD64F7A),
                "Every hit heals you for 1% of your max health",
                "Heals 2% per hit",
                "Heals 3% per hit, and healing past full becomes a temporary shield"),
            R(RuneKind.Hush, "Hush", C(0x6C7A89),
                "The sigil turns invisible and only fires at enemies that have not noticed you, for +50% damage",
                "+100% damage, and it also fires at enemies that lost sight of you",
                "+200% damage, and kills reset the sigil's cooldown"),
            R(RuneKind.Inverse, "Inverse", C(0xA0A0FF),
                "Instead of attacking, the sigil buffs you with 12% more move speed and 8% less damage taken for 3s",
                "Stronger buff for 5s: 20% more speed and 15% less damage taken",
                "Same buff, and it also gives neighboring sigils +25% power"),
            R(RuneKind.Kindred, "Kindred", C(0xF4A6C0),
                "+15% power for each other sigil that carries one of the same runes",
                "+25% power per matching sigil",
                "+35% power per matching sigil, and matching sigils share cooldowns"),
            R(RuneKind.LastBreath, "Last Breath", C(0xFF3B3B),
                "Below 30% health your power is doubled",
                "Below 40% health, 2.5x power",
                "Below 50% health, 3x power, and you take 15% less damage"),
            R(RuneKind.Linger, "Linger", C(0xC9A66B),
                "Each cast leaves a field on the ground that damages enemies standing in it for 2 seconds",
                "The field lasts 4s and is bigger",
                "The field lasts 6s and hurts twice as often"),
            R(RuneKind.LoneWolf, "Lone Wolf", C(0x8A9BA8),
                "+20% power for every empty sigil slot",
                "+30% power per empty slot",
                "+40% power per empty slot, and you move 15% faster"),
            R(RuneKind.Magnet, "Magnet", C(0xE06C75),
                "Hits pull nearby XP gems toward you",
                "Bigger pull radius",
                "Pulls every XP gem on screen, and you gain 10% more XP"),
            R(RuneKind.Mimic, "Mimic", C(0xB39DDB),
                "Copies the strongest rune of the next sigil onto this one at Lv 1",
                "Copies it at Lv 2",
                "Copies it one level higher than the original"),
            R(RuneKind.Mirror, "Mirror", C(0xCFE8F3),
                "Hits reflect 20% of their damage onto one other nearby enemy",
                "Reflects 40% onto two enemies",
                "Reflects 60% onto three enemies"),
            R(RuneKind.Name, "Name", C(0xE9C46A),
                "Locks onto the most common enemy type: +100% power against it and -30% against all others",
                "+200% power against it, no penalty against others",
                "+300% power against it, and it drops bonus XP"),
            R(RuneKind.Oath, "Oath", C(0xF7E7A1),
                "+5% power for every 5s you go without being hit, up to +30%",
                "+8% per 5s, up to +50%",
                "+10% per 5s, up to +80%, and getting hit releases a burst"),
            R(RuneKind.Omen, "Omen", C(0x9D5CFF),
                "The sigil stops casting on its own and fires whenever you take damage",
                "Fires at 150% power",
                "Fires at 200% power, and you are briefly invulnerable"),
            R(RuneKind.Orbit, "Orbit", C(0x6EC6FF),
                "Each cast spawns a blade that circles you and damages enemies it touches",
                "Wider orbit and faster spin",
                "Two blades, and enemies they hit are knocked back"),
            R(RuneKind.Overflow, "Overflow", C(0x4FC3A1),
                "Damage beyond a kill carries over to the nearest enemy at half value",
                "Carries over to the two nearest enemies at full value",
                "Carries over to three enemies, and carried damage can chain again"),
            R(RuneKind.Parasite, "Parasite", C(0x7CB342),
                "Steals 10% power from your other sigils, then repays it as a burst when this sigil casts",
                "Steals 15%, and the burst is 150% of what was taken",
                "Steals 20%, the burst is 200%, and the stolen power returns after the burst"),
            R(RuneKind.Phoenix, "Phoenix", C(0xFF9F1C),
                "Once per run you revive at 30% health, and this sigil is destroyed",
                "Revive at 50% health with a screen-wide blast",
                "Same revive, but the sigil is only disabled for 60s"),
            R(RuneKind.Pierce, "Pierce", C(0xF2F2F2),
                "Projectile sigils only: shots pass through 2 extra enemies",
                "Shots pass through 4 extra enemies",
                "Shots pass through everything and gain 10% damage for each enemy hit"),
            R(RuneKind.Plague, "Plague", C(0x9ACD32),
                "When an enemy dies its burn, poison and curse pass to the nearest enemy",
                "They pass to two enemies",
                "They pass to three enemies, and spread again when those die"),
            R(RuneKind.Repulse, "Repulse", C(0xFFB3A7),
                "Each cast shoves nearby enemies away",
                "Bigger radius and a harder shove",
                "Shoved enemies are stunned and take damage when they collide"),
            R(RuneKind.Rhythm, "Rhythm", C(0xFF8FB1),
                "Every 4th cast is free and deals double power",
                "Every 3rd cast is free and deals double power",
                "Every 3rd cast is free and double, and also triggers a random neighboring sigil"),
            R(RuneKind.Rot, "Rot", C(0x8B7355),
                "Hits on the same enemy deal 5% more for every second it has been rotting",
                "8% more per second",
                "12% more per second, and rot spreads to nearby enemies when one dies"),
            R(RuneKind.Sacrifice, "Sacrifice", C(0xA61E4D),
                "Consumes the neighboring sigil forever for +60% power",
                "+100% power",
                "+150% power, and you keep the best rune of the consumed sigil"),
            R(RuneKind.Scavenger, "Scavenger", C(0xA1887F),
                "The sigil waits for a kill, then fires at once with that enemy's burn, poison and curse",
                "Fires at 125% power",
                "Fires twice at 150% power"),
            R(RuneKind.Seek, "Seek", C(0x66E0C2),
                "Projectile sigils only: shots home in gently",
                "Strong homing and a longer flight",
                "Perfect homing, aimed at the weakest enemy"),
            R(RuneKind.Shatter, "Shatter", C(0xBDE0FE),
                "Enemies this sigil kills burst into 5 shards that hit nearby enemies",
                "8 shards that fly farther",
                "Shards pierce, and elite kills drop 6 extra shards"),
            R(RuneKind.Split, "Split", C(0xFFC4A3),
                "Hits split into 2 smaller shots at 40% power",
                "Splits into 3 shots at 50% power",
                "Splits into 4 shots at 60% power, and those shots can split once more"),
            R(RuneKind.Stampede, "Stampede", C(0xCD853F),
                "Up to +30% power at full running speed",
                "Up to +60% power",
                "Up to +100% power, and you trample weak enemies you run into"),
            R(RuneKind.Static, "Static", C(0xFFF176),
                "Builds charge while you move, then releases a shockwave when you stop",
                "Charges 50% faster and the shockwave is bigger",
                "Charges twice as fast, and the shockwave arcs to 4 nearby enemies"),
            R(RuneKind.Stone, "Stone", C(0x9E9E9E),
                "Hits knock enemies back harder, and you take 10% less damage",
                "More knockback and 20% less damage taken",
                "Heavy knockback, 30% less damage taken, and impacts cause a shockwave"),
            R(RuneKind.Swift, "Swift", C(0x80DEEA),
                "+15% cast speed",
                "+30% cast speed",
                "+50% cast speed, and kills take 1s off the cooldown"),
            R(RuneKind.Thorns, "Thorns", C(0x558B2F),
                "Enemies that hit you take this sigil's damage",
                "150% damage and a small knockback",
                "200% damage, and a damaging pulse bursts around you"),
            R(RuneKind.Thunder, "Thunder", C(0xFFEE58),
                "Hits arc lightning to 2 nearby enemies",
                "Arcs to 4 enemies and stuns them briefly",
                "Arcs to 6 enemies, and the arc can return to the first target"),
            R(RuneKind.Tide, "Tide", C(0x3F7CAC),
                "+20% power at night and -10% by day. Day and night last 60s each",
                "+35% power at night, no penalty by day",
                "+50% power at night and +20% by day"),
            R(RuneKind.Time, "Time", C(0xE0C3FC),
                "Casts are delayed by 1s but deal +30% power",
                "+60% power, and enemies where it will land are slowed",
                "+100% power, and it casts again if the first cast kills nothing"),
            R(RuneKind.Venom, "Venom", C(0x76C442),
                "Hits poison enemies, stacking up to 3 times",
                "Stacks up to 5 times, and poisoned enemies are slowed slightly",
                "Stacks up to 8 times, and a full stack bursts"),
            R(RuneKind.Void, "Void", C(0x3D2C6B),
                "Power swings randomly by up to 30% in either direction",
                "40% swing, and a 10% chance to deal triple damage",
                "50% swing, a 10% chance of triple damage, and a 20% chance to delete a non-boss enemy outright"),
            R(RuneKind.Volatile, "Volatile", C(0xFF7043),
                "Enemies this sigil kills explode",
                "Bigger explosion",
                "Huge explosion that leaves a burning field"),
            R(RuneKind.Wake, "Wake", C(0x90CAF9),
                "Casts from where you stood 1 second ago",
                "Casts from 2 seconds ago with +30% power",
                "Casts from both places at once"),
            R(RuneKind.Wild, "Wild", C(0xFF80AB),
                "Every cast borrows one random elemental rune at Lv 1: Fire, Frost, Thunder, Venom or Gale",
                "Borrows two random elemental runes at Lv 1",
                "Borrows three: one at Lv 3 and two at Lv 2"),
        };
        RuneDef[] byKind = new RuneDef[KindCount];
        foreach (RuneDef d in list) byKind[(int)d.kind] = d;
        return byKind;
    }

    public static RuneDef Get(RuneKind kind) { return table[(int)kind]; }

    public static int BounceCount(RuneEffect e)
    {
        int b = e.level == 1 ? 1 : e.level == 2 ? 3 : 5;
        return Mathf.Max(1, Mathf.RoundToInt(b * e.strength));
    }
    public static float BounceGain(RuneEffect e) { return e.level >= 3 ? 0.2f * e.strength : 0f; }
    public static int ChainReach(int level) { return level >= 3 ? 2 : 1; }
    public static float ChainPower(RuneEffect e) { return e.level >= 2 ? 0.25f * e.strength : 0f; }
    public static float CrowdPer(int level) { return level == 1 ? 0.05f : level == 2 ? 0.08f : 0.10f; }
    public static int CrowdMax(int level) { return level == 1 ? 5 : level == 2 ? 8 : 12; }
}
