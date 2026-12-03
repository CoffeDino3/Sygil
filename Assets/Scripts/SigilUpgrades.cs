using System;
using System.Collections.Generic;
using UnityEngine;

public struct Mod
{
    public string text;
    public Action<SigilInstance> apply;
}

public class SigilUpgrade
{
    public string title;
    public string description;
    readonly Mod[] mods;

    public SigilUpgrade(string title, params Mod[] mods)
    {
        this.title = title;
        this.mods = mods;
        string[] parts = new string[mods.Length];
        for (int i = 0; i < mods.Length; i++) parts[i] = mods[i].text;
        description = string.Join(", ", parts);
    }

    public void Apply(SigilInstance s)
    {
        foreach (Mod m in mods) m.apply(s);
    }
}

public static class SigilUpgrades
{
    static Mod M(string text, Action<SigilInstance> apply) { return new Mod { text = text, apply = apply }; }

    static Mod Dmg(int p, string what = "damage") { return M("+" + p + "% " + what, s => s.def.damage *= 1f + p / 100f); }
    static Mod Cd(int p) { return M("-" + p + "% cooldown", s => s.def.cooldown *= 1f - p / 100f); }
    static Mod Rad(int p, string what = "size") { return M("+" + p + "% " + what, s => s.def.radius *= 1f + p / 100f); }
    static Mod Dur(int p, string what = "duration") { return M("+" + p + "% " + what, s => s.def.duration *= 1f + p / 100f); }
    static Mod Rng(int p) { return M("+" + p + "% range", s => s.def.range *= 1f + p / 100f); }
    static Mod Spd(int p) { return M("+" + p + "% speed", s => s.def.speed *= 1f + p / 100f); }
    static Mod Cnt(int n, string what) { return M("+" + n + " " + what, s => s.def.count += n); }
    static Mod Prc(int n) { return M("pierces " + n + " more enemy", s => s.def.pierce += n); }
    static Mod Rate(int p) { return M("+" + p + "% fire rate", s => s.def.fireRate *= 1f + p / 100f); }
    static Mod Reach(int p, string what = "reach") { return M("+" + p + "% " + what, s => s.def.reach *= 1f + p / 100f); }
    static Mod Push(int p) { return M("+" + p + "% knockback", s => s.def.knock *= 1f + p / 100f); }
    static Mod Hp(int p) { return M("+" + p + "% health", s => s.def.health *= 1f + p / 100f); }
    static Mod BuffD(int p) { return M("+" + p + "% damage buff", s => s.def.buffDamage += p / 100f); }
    static Mod BuffC(int p) { return M("+" + p + "% cast speed buff", s => s.def.buffCast += p / 100f); }
    static Mod Echo(int p) { return M("repeated sigils get +" + p + "% power", s => s.echoPower += p / 100f); }

    static SigilUpgrade Up(string title, params Mod[] mods) { return new SigilUpgrade(title, mods); }

    static readonly Dictionary<SigilKind, SigilUpgrade[]> table = new Dictionary<SigilKind, SigilUpgrade[]>
    {
        { SigilKind.Bolt, new[] {
            Up("Sharpened", Dmg(40)),
            Up("Twin Bolts", Cnt(1, "extra bolt")),
            Up("Quickdraw", Cd(20)),
            Up("Piercing Volley", Cnt(1, "extra bolt"), Prc(1)) } },
        { SigilKind.Blade, new[] {
            Up("Whetstone", Dmg(35)),
            Up("Long Edge", Reach(30), Rng(30)),
            Up("Swift Slash", Cd(22)),
            Up("Executioner", Dmg(50)) } },
        { SigilKind.Boomerang, new[] {
            Up("Honed Edge", Dmg(30)),
            Up("Twin Throw", Cnt(1, "extra boomerang")),
            Up("Long Arc", Dur(30), Rng(20)),
            Up("Triple Throw", Cnt(1, "extra boomerang"), Dmg(25)) } },
        { SigilKind.Comet, new[] {
            Up("Heavy Stone", Dmg(35)),
            Up("Wide Impact", Rad(25, "blast size")),
            Up("Smoldering Crater", Dur(60, "crater duration")),
            Up("Meteor Shower", Cnt(1, "extra comet"), Cd(15)) } },
        { SigilKind.Familiar, new[] {
            Up("Sharp Fangs", Dmg(35)),
            Up("Pack Mate", Cnt(1, "extra familiar")),
            Up("Nimble Companion", Rate(30)),
            Up("Loyal Pack", Cnt(1, "extra familiar"), Cd(20)) } },
        { SigilKind.Lance, new[] {
            Up("Keen Point", Dmg(35)),
            Up("Longer Thrust", Reach(30), Rng(30)),
            Up("Rapid Thrust", Cd(22)),
            Up("Impaler", Dmg(50)) } },
        { SigilKind.Mine, new[] {
            Up("Heavier Charge", Dmg(35)),
            Up("Wide Blast", Rad(25, "blast size")),
            Up("Quick Layer", Cd(25)),
            Up("Overloaded Mines", Dmg(40), Rad(20, "blast size")) } },
        { SigilKind.Nova, new[] {
            Up("Hotter Ring", Dmg(35)),
            Up("Dense Ring", Cnt(4, "extra bolts")),
            Up("Rapid Ring", Cd(20)),
            Up("Piercing Ring", Cnt(4, "extra bolts"), Prc(1)) } },
        { SigilKind.Pulse, new[] {
            Up("Stronger Pulse", Dmg(35)),
            Up("Wide Wave", Rad(25)),
            Up("Quick Pulse", Cd(22)),
            Up("Shockwave", Dmg(40), Push(50)) } },
        { SigilKind.Reprise, new[] {
            Up("Quick Echo", Cd(20)),
            Up("Amplified Echo", Echo(25)),
            Up("Rapid Echo", Cd(25)),
            Up("Double Echo", Cnt(1, "extra repeat")) } },
        { SigilKind.Rift, new[] {
            Up("Deeper Tear", Dmg(40)),
            Up("Wider Tear", Rad(30)),
            Up("Lingering Wound", Dur(40)),
            Up("Twin Rifts", Cnt(1, "extra rift"), Cd(15)) } },
        { SigilKind.Seed, new[] {
            Up("Fat Seed", Dmg(35)),
            Up("Wide Bloom", Rad(25, "blast size")),
            Up("Fast Grower", Cd(22)),
            Up("Twin Seeds", Cnt(1, "extra seed"), Dmg(20)) } },
        { SigilKind.Snare, new[] {
            Up("Biting Snare", Dmg(100)),
            Up("Wide Net", Rad(30)),
            Up("Lingering Net", Dur(40)),
            Up("Twin Snares", Cnt(1, "extra snare"), Cd(15)) } },
        { SigilKind.Spirit, new[] {
            Up("Fierce Spirits", Dmg(35)),
            Up("Twin Spirits", Cnt(1, "extra spirit per kill")),
            Up("Restless Spirits", Dur(40, "hunting time"), Spd(25)),
            Up("Legion", Cnt(1, "extra spirit per kill"), Prc(1)) } },
        { SigilKind.Storm, new[] {
            Up("Charged Cloud", Dmg(35)),
            Up("Rapid Strikes", Rate(35)),
            Up("Thunderhead", Rad(30, "cloud size"), Reach(30, "strike size")),
            Up("Twin Storms", Cnt(1, "extra storm"), Cd(20)) } },
        { SigilKind.Tether, new[] {
            Up("Biting Link", Dmg(80)),
            Up("Long Chain", Rad(40, "link distance")),
            Up("Quick Link", Cd(25)),
            Up("Twin Links", Cnt(1, "extra link"), Dmg(40)) } },
        { SigilKind.Totem, new[] {
            Up("Sharper Totem", Dmg(35)),
            Up("Rapid Totem", Rate(35)),
            Up("Far Sight", Rng(30)),
            Up("Twin Totems", Cnt(1, "extra totem"), Cd(15)) } },
        { SigilKind.Veil, new[] {
            Up("Lasting Illusion", Dur(40)),
            Up("Twin Decoys", Cnt(1, "extra decoy")),
            Up("Quick Weave", Cd(25)),
            Up("Phantom Crowd", Cnt(1, "extra decoy"), Dur(30)) } },
        { SigilKind.Ward, new[] {
            Up("Hardened Ward", Dmg(35)),
            Up("Wide Ward", Rad(25)),
            Up("Quick Ward", Cd(22)),
            Up("Shatter Ward", Dmg(40), Push(40)) } },
        { SigilKind.MagicCircle, new[] {
            Up("Bright Circle", BuffD(10)),
            Up("Wide Circle", Rad(30)),
            Up("Lasting Circle", Dur(40), Cd(10)),
            Up("Arcane Resonance", BuffD(15), BuffC(15)) } },
        { SigilKind.Bugs, new[] {
            Up("Sharp Mandibles", Dmg(40)),
            Up("Swarm", Cnt(2, "extra bugs")),
            Up("Tough Shells", Hp(60)),
            Up("Brood", Cnt(2, "extra bugs"), Spd(25)) } },
    };

    public static SigilUpgrade Get(SigilKind kind, int level)
    {
        SigilUpgrade[] list;
        if (!table.TryGetValue(kind, out list)) return null;
        int i = level - 2;
        return i >= 0 && i < list.Length ? list[i] : null;
    }
}