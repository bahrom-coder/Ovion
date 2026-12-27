using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Draws item icons at runtime (sword, axe, potion, gem, berries, meat, ...) from signed-distance shapes,
    /// with a dark ink outline, top-left lighting and a bright rim, in the painted style of the concept board.
    /// Items with an authored <see cref="ItemDefinition.icon"/> never reach this. Icons are cached per item id.
    /// </summary>
    public static class ItemIcons
    {
        private const int N = 96;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(ItemDefinition def)
        {
            if (def == null) return null;
            if (Cache.TryGetValue(def.id, out var s) && s != null) return s;
            var c = new IconCanvas();
            Draw(c, def);
            s = c.ToSprite("Icon_" + def.id);
            Cache[def.id] = s;
            return s;
        }

        /// <summary>Spell icon by school: flame, ice crystal, bolt, sun, swirl, spike, shield, portal, wave, dark moon.</summary>
        public static Sprite GetSpell(SpellDefinition spell)
        {
            if (spell == null) return null;
            string key = "spell:" + spell.id;
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var c = new IconCanvas();
            DrawSpell(c, spell.category, spell.primaryColor);
            s = c.ToSprite("SpellIcon_" + spell.id);
            Cache[key] = s;
            return s;
        }

        /// <summary>HUD portrait of the hero Bahrom: natural indigo-charcoal hair, denim-sapphire eyes, warm blush &amp; lived-in burgundy scarf.</summary>
        public static Sprite Portrait()
        {
            const string key = "portrait_v5";
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var c = new IconCanvas();
            var hair = new Color(0.09f, 0.095f, 0.13f);
            var hairShade = new Color(0.05f, 0.055f, 0.08f);
            var hairAccent = new Color(0.16f, 0.27f, 0.50f);
            var skin = new Color(0.98f, 0.87f, 0.80f);
            var skinShade = new Color(0.89f, 0.74f, 0.70f);
            var gold = new Color(0.84f, 0.69f, 0.38f);
            var scarf = new Color(0.52f, 0.18f, 0.21f);
            c.Glow(new Vector2(0, 0.08f), 1.15f, new Color(0.24f, 0.48f, 0.82f), 0.56f);
            // Indigo-slate cloak collar, soft burgundy scarf cowl & warm cream waistcoat placket.
            c.Poly(new Color(0.13f, 0.20f, 0.36f), new Vector2(-0.92f, -1f), new Vector2(-0.62f, -0.46f), new Vector2(-0.22f, -0.44f), new Vector2(0, -0.58f), new Vector2(0.22f, -0.44f), new Vector2(0.62f, -0.46f), new Vector2(0.92f, -1f));
            c.Poly(new Color(0.17f, 0.26f, 0.46f), new Vector2(-0.56f, -0.48f), new Vector2(-0.26f, -0.52f), new Vector2(0, -0.82f), new Vector2(0.26f, -0.52f), new Vector2(0.56f, -0.48f), new Vector2(0.32f, -1f), new Vector2(-0.32f, -1f));
            c.Poly(new Color(0.90f, 0.87f, 0.81f), new Vector2(-0.22f, -0.54f), new Vector2(0, -0.46f), new Vector2(0.22f, -0.54f), new Vector2(0, -0.82f));
            // Muted burgundy neck scarf cowl + cascading soft drape with subtle antique brass collar edge
            c.Poly(scarf, new Vector2(-0.54f, -0.46f), new Vector2(0.54f, -0.46f), new Vector2(0.46f, -0.60f), new Vector2(-0.46f, -0.60f));
            c.Poly(scarf, new Vector2(0.22f, -0.52f), new Vector2(0.46f, -0.54f), new Vector2(0.54f, -0.98f), new Vector2(0.28f, -0.98f));
            c.Seg(gold, new Vector2(-0.60f, -0.46f), new Vector2(-0.22f, -0.44f), 0.017f, false);
            c.Seg(gold, new Vector2(0.22f, -0.44f), new Vector2(0.60f, -0.46f), 0.017f, false);
            c.Seg(gold, new Vector2(-0.44f, -0.59f), new Vector2(0.44f, -0.59f), 0.013f, false);
            // Neck & soft rose chin shadow
            c.Poly(skinShade, new Vector2(-0.13f, -0.34f), new Vector2(0.13f, -0.34f), new Vector2(0.14f, -0.54f), new Vector2(-0.14f, -0.54f));
            // Gold armor bezel + glowing sapphire chest crystal
            c.Poly(gold, new Vector2(-0.115f, -0.76f), new Vector2(0, -0.66f), new Vector2(0.115f, -0.76f), new Vector2(0, -0.88f));
            c.Circle(new Color(0.35f, 0.85f, 1f), new Vector2(0, -0.76f), 0.056f, false);
            c.Circle(Color.white, new Vector2(-0.015f, -0.745f), 0.019f, false);
            // Back spiky hair silhouette
            c.Shape(hairShade, p => Mathf.Min(IconCanvas.SdCircle(p, new Vector2(0, 0.14f), 0.54f), IconCanvas.SdBox(p, new Vector2(0, -0.10f), new Vector2(0.52f, 0.30f), 0, 0.1f)));
            foreach (var spike in new[] { new Vector2(-0.62f, 0.55f), new Vector2(-0.14f, 0.82f), new Vector2(0.36f, 0.76f), new Vector2(0.64f, 0.42f), new Vector2(-0.68f, 0.18f), new Vector2(0.66f, 0.12f) })
                c.Poly(hair, new Vector2(spike.x * 0.42f - 0.15f, 0.34f), spike, new Vector2(spike.x * 0.42f + 0.15f, 0.34f));
            // Anime jawline face shape + soft anime coral blush + hair shadow gradient
            c.Shape(skin, p =>
            {
                Vector2 q = new Vector2(Mathf.Abs(p.x), p.y + 0.04f);
                return Mathf.Max(IconCanvas.SdEllipse(p - new Vector2(0, -0.02f), new Vector2(0.34f, 0.38f)), q.x * 0.52f - q.y - 0.34f);
            });
            c.Glow(new Vector2(-0.17f, -0.135f), 0.13f, new Color(0.98f, 0.56f, 0.52f), 0.32f);
            c.Glow(new Vector2(0.17f, -0.135f), 0.13f, new Color(0.98f, 0.56f, 0.52f), 0.32f);
            // Parted spiky front bangs with sapphire blue highlight + indigo gloss arc
            for (int i = -3; i <= 3; i++)
            {
                var tip = new Vector2(i * 0.115f + (i < 0 ? -0.03f : 0.04f), 0.02f - Mathf.Abs(i) * 0.025f);
                Color col = (i == 2) ? hairAccent : (i % 2 == 0 ? hair : hairShade);
                c.Poly(col, new Vector2(i * 0.11f - 0.12f, 0.44f), new Vector2(i * 0.11f + 0.12f, 0.44f), tip);
            }
            c.Seg(new Color(0.32f, 0.48f, 0.85f, 0.55f), new Vector2(-0.24f, 0.38f), new Vector2(0.24f, 0.40f), 0.014f, false);
            // Expressive sapphire anime eyes with double-eyelid fold, brows & subtle mouth
            for (int k = -1; k <= 1; k += 2)
            {
                float ex = 0.138f * k;
                c.Shape(Color.white, p => IconCanvas.SdEllipse(p - new Vector2(ex, -0.06f), new Vector2(0.080f, 0.072f)), false);
                c.Shape(new Color(0.16f, 0.40f, 0.96f), p => IconCanvas.SdEllipse(p - new Vector2(ex, -0.062f), new Vector2(0.056f, 0.068f)), false);
                c.Circle(new Color(0.04f, 0.07f, 0.22f), new Vector2(ex, -0.062f), 0.032f, false);
                c.Circle(new Color(0.42f, 0.86f, 1f), new Vector2(ex, -0.095f), 0.024f, false);
                c.Circle(Color.white, new Vector2(ex + 0.026f, -0.032f), 0.019f, false);
                c.Circle(Color.white, new Vector2(ex - 0.020f, -0.078f), 0.009f, false);
                c.Seg(new Color(0.04f, 0.05f, 0.10f), new Vector2(ex - 0.082f, -0.01f), new Vector2(ex + 0.082f, -0.015f), 0.018f, false);
                c.Seg(new Color(0.55f, 0.36f, 0.38f), new Vector2(ex - 0.058f, 0.025f), new Vector2(ex + 0.058f, 0.022f), 0.007f, false);
                c.Seg(new Color(0.08f, 0.10f, 0.18f), new Vector2(ex - 0.08f, 0.068f), new Vector2(ex + 0.08f, 0.052f), 0.016f, false);
            }
            c.Seg(new Color(0.68f, 0.36f, 0.40f), new Vector2(-0.045f, -0.265f), new Vector2(0.055f, -0.255f), 0.012f, false);
            s = c.ToSprite("HeroPortrait");
            Cache[key] = s;
            return s;
        }

        private static void DrawSpell(IconCanvas c, SpellCategory cat, Color k)
        {
            var light = Color.Lerp(k, Color.white, 0.55f);
            c.Glow(Vector2.zero, 1.0f, k, 0.55f);
            switch (cat)
            {
                case SpellCategory.Fire:
                    // Three-tongued flame with a hot yellow core.
                    c.Poly(k, new Vector2(0.02f, 0.88f), new Vector2(0.2f, 0.38f), new Vector2(0.42f, 0.6f), new Vector2(0.52f, 0.05f),
                        new Vector2(0.42f, -0.5f), new Vector2(0f, -0.76f), new Vector2(-0.42f, -0.5f), new Vector2(-0.52f, -0.02f),
                        new Vector2(-0.38f, 0.42f), new Vector2(-0.22f, 0.22f));
                    c.Poly(new Color(1f, 0.85f, 0.35f), new Vector2(0.02f, 0.42f), new Vector2(0.24f, -0.05f), new Vector2(0.22f, -0.42f),
                        new Vector2(0f, -0.6f), new Vector2(-0.22f, -0.42f), new Vector2(-0.24f, -0.08f), new Vector2(-0.1f, 0.12f));
                    c.Circle(new Color(1f, 0.98f, 0.8f), new Vector2(0, -0.32f), 0.12f, false);
                    break;
                case SpellCategory.Ice:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 60f;
                        c.Box(light, Vector2.zero, new Vector2(0.07f, 0.72f), a, 0.03f);
                    }
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        var n = new Vector2(-d.y, d.x);
                        c.Seg(light, d * 0.45f, d * 0.45f + (d + n) * 0.14f, 0.03f, false);
                        c.Seg(light, d * 0.45f, d * 0.45f + (d - n) * 0.14f, 0.03f, false);
                    }
                    c.Circle(k, Vector2.zero, 0.14f);
                    break;
                case SpellCategory.Lightning:
                    c.Poly(new Color(1f, 0.95f, 0.5f), new Vector2(0.15f, 0.8f), new Vector2(-0.38f, 0.0f), new Vector2(-0.02f, 0.02f), new Vector2(-0.2f, -0.8f), new Vector2(0.4f, 0.1f), new Vector2(0.05f, 0.08f));
                    break;
                case SpellCategory.Light:
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        c.Seg(light, d * 0.45f, d * (i % 2 == 0 ? 0.82f : 0.68f), 0.05f);
                    }
                    c.Circle(new Color(1f, 0.95f, 0.65f), Vector2.zero, 0.35f);
                    c.Box(new Color(1f, 1f, 0.92f), Vector2.zero, new Vector2(0.05f, 0.2f), 0, 0.02f, false);
                    c.Box(new Color(1f, 1f, 0.92f), Vector2.zero, new Vector2(0.2f, 0.05f), 0, 0.02f, false);
                    break;
                case SpellCategory.Wind:
                    for (int i = 0; i < 3; i++)
                    {
                        float r = 0.3f + i * 0.2f;
                        float y = 0.35f - i * 0.35f;
                        c.Shape(i == 1 ? light : k, p => Mathf.Max(Mathf.Abs(IconCanvas.SdCircle(p, new Vector2(0.2f - i * 0.1f, y - r), r)) - 0.045f, -(p.y - (y - r))));
                    }
                    break;
                case SpellCategory.Earth:
                    c.Poly(Color.Lerp(k, Color.black, 0.2f), new Vector2(-0.75f, -0.6f), new Vector2(-0.4f, 0.1f), new Vector2(-0.2f, -0.6f));
                    c.Poly(k, new Vector2(-0.3f, -0.6f), new Vector2(0.02f, 0.8f), new Vector2(0.32f, -0.6f));
                    c.Poly(Color.Lerp(k, Color.black, 0.1f), new Vector2(0.2f, -0.6f), new Vector2(0.48f, 0.25f), new Vector2(0.75f, -0.6f));
                    c.Box(Color.Lerp(k, Color.black, 0.45f), new Vector2(0, -0.68f), new Vector2(0.85f, 0.1f), 0, 0.04f);
                    break;
                case SpellCategory.Arcane:
                    c.Poly(k, new Vector2(0, 0.78f), new Vector2(0.6f, 0.52f), new Vector2(0.52f, -0.2f), new Vector2(0, -0.8f), new Vector2(-0.52f, -0.2f), new Vector2(-0.6f, 0.52f));
                    c.Poly(light, new Vector2(0, 0.55f), new Vector2(0.38f, 0.38f), new Vector2(0.33f, -0.12f), new Vector2(0, -0.52f));
                    c.Circle(Color.white, new Vector2(0, 0.05f), 0.1f, false);
                    break;
                case SpellCategory.Space:
                    c.Shape(k, p => Mathf.Abs(IconCanvas.SdEllipse(p, new Vector2(0.62f, 0.78f))) - 0.08f);
                    c.Shape(light, p => Mathf.Abs(IconCanvas.SdEllipse(p, new Vector2(0.38f, 0.5f))) - 0.04f, false);
                    c.Poly(Color.white, new Vector2(0, 0.22f), new Vector2(0.06f, 0.06f), new Vector2(0.22f, 0), new Vector2(0.06f, -0.06f), new Vector2(0, -0.22f), new Vector2(-0.06f, -0.06f), new Vector2(-0.22f, 0), new Vector2(-0.06f, 0.06f));
                    break;
                case SpellCategory.Water:
                    c.Shape(k, p => Mathf.Min(IconCanvas.SdCircle(p, new Vector2(0, -0.2f), 0.45f), IconCanvas.SdPoly(p, new[] { new Vector2(0, 0.8f), new Vector2(0.42f, -0.05f), new Vector2(-0.42f, -0.05f) })));
                    c.Shape(light, p => Mathf.Max(Mathf.Abs(IconCanvas.SdCircle(p, new Vector2(0, -0.2f), 0.28f)) - 0.04f, p.x + p.y * 0.3f), false);
                    break;
                case SpellCategory.Dark:
                    c.Shape(k, p => Mathf.Max(IconCanvas.SdCircle(p, Vector2.zero, 0.6f), -IconCanvas.SdCircle(p, new Vector2(0.3f, 0.22f), 0.5f)));
                    c.Circle(light, new Vector2(0.38f, -0.42f), 0.08f, false);
                    c.Circle(light, new Vector2(0.55f, -0.1f), 0.05f, false);
                    break;
            }
        }

        // ------------------------------------------------------------------ Item → drawing
        private static readonly Color Wood = new Color(0.55f, 0.34f, 0.18f);
        private static readonly Color WoodLight = new Color(0.78f, 0.56f, 0.32f);
        private static readonly Color Steel = new Color(0.8f, 0.85f, 0.93f);
        private static readonly Color GoldC = new Color(1f, 0.78f, 0.3f);
        private static readonly Color Leaf = new Color(0.35f, 0.75f, 0.3f);

        private static void Draw(IconCanvas c, ItemDefinition d)
        {
            Color k = d.iconColor;
            switch (d.toolType)
            {
                case ToolType.Sword: Sword(c, k); return;
                case ToolType.Axe: Axe(c, k); return;
                case ToolType.Pickaxe: Pickaxe(c, k); return;
            }
            switch (d.id)
            {
                case "wood": Log(c); return;
                case "stone": Rock(c, k, false); return;
                case "iron_ore": Rock(c, new Color(0.5f, 0.48f, 0.5f), true); return;
                case "iron_ingot": Ingot(c, k); return;
                case "fiber": Fiber(c, k); return;
                case "crystal": Gem(c, k, true); return;
                case "mana_essence": Orb(c, k); return;
                case "hide": Hide(c, k); return;
                case "bone": Bone(c, k); return;
                case "slime_gel": Slime(c, k); return;
                case "berries": Berries(c, k); return;
                case "cactus_fruit": Fruit(c, k); return;
                case "raw_meat": Meat(c, k, false); return;
                case "cooked_meat": Meat(c, k, true); return;
                case "basic_armor": Chest(c, k); return;
                case "leather_hood": Hood(c, k); return;
                case "leather_boots": Boot(c, k); return;
                case "crystal_amulet": Amulet(c, k); return;
                case "campfire": Campfire(c); return;
                case "wooden_wall": Wall(c, k); return;
                case "wooden_floor": Floor(c, k); return;
                case "wooden_door": Door(c, k); return;
            }
            if (d.id.Contains("potion")) { Potion(c, k); return; }
            switch (d.category)
            {
                case ItemCategory.Consumable: Potion(c, k); return;
                case ItemCategory.Magic: Gem(c, k, true); return;
                case ItemCategory.Weapon: Sword(c, k); return;
                default: Gem(c, k, false); return;
            }
        }

        private static void Sword(IconCanvas c, Color blade)
        {
            // Diagonal: tip at top-right, pommel at bottom-left.
            var a = new Vector2(-0.42f, -0.42f);
            Vector2 dir = new Vector2(1, 1).normalized, n = new Vector2(-dir.y, dir.x);
            Vector2 guard = a + dir * 0.3f, tip = a + dir * 1.25f;
            c.Glow(tip - dir * 0.4f, 0.55f, new Color(0.5f, 0.75f, 1f), 0.35f);
            c.Poly(blade, guard + n * 0.11f, tip - dir * 0.14f + n * 0.09f, tip, tip - dir * 0.14f - n * 0.09f, guard - n * 0.11f);
            // Fuller: a darker groove down the blade.
            c.Seg(Color.Lerp(blade, new Color(0.3f, 0.4f, 0.6f), 0.45f), guard + dir * 0.06f, tip - dir * 0.25f, 0.022f, false);
            c.Seg(Wood, a + dir * 0.06f, guard, 0.06f);
            c.Seg(GoldC, guard + n * 0.26f, guard - n * 0.26f, 0.065f);
            c.Circle(GoldC, a, 0.09f);
        }

        private static void Axe(IconCanvas c, Color head)
        {
            c.Seg(Wood, new Vector2(-0.55f, -0.7f), new Vector2(0.25f, 0.72f), 0.075f);
            var h = new Vector2(0.17f, 0.45f);
            c.Shape(head, p =>
            {
                float d = IconCanvas.SdCircle(p, h + new Vector2(0.34f, -0.18f), 0.42f);
                return Mathf.Max(d, IconCanvas.SdBox(p, h + new Vector2(0.23f, -0.08f), new Vector2(0.3f, 0.36f), -30f, 0.02f));
            });
            c.Seg(Color.Lerp(head, Color.white, 0.5f), h + new Vector2(0.42f, 0.12f), h + new Vector2(0.62f, -0.28f), 0.03f, false);
        }

        private static void Pickaxe(IconCanvas c, Color head)
        {
            Vector2 bottom = new Vector2(-0.55f, -0.72f), top = new Vector2(0.28f, 0.55f);
            c.Seg(Wood, bottom, top, 0.075f);
            // Head: a tapered arc bending down over the top of the handle.
            Vector2 dir = (top - bottom).normalized;
            Vector2 centre = top - dir * 0.62f;
            float baseAngle = Mathf.Atan2(dir.y, dir.x);
            c.Shape(head, p =>
            {
                float d = float.MaxValue;
                const int steps = 12;
                for (int i = 0; i < steps; i++)
                {
                    float t0 = i / (float)steps, t1 = (i + 1) / (float)steps;
                    float a0 = baseAngle + Mathf.Lerp(-1.05f, 1.05f, t0), a1 = baseAngle + Mathf.Lerp(-1.05f, 1.05f, t1);
                    var p0 = centre + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 0.7f;
                    var p1 = centre + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.7f;
                    float tm = (t0 + t1) * 0.5f;
                    float r = Mathf.Lerp(0.03f, 0.11f, 1f - Mathf.Abs(tm - 0.5f) * 2f);
                    d = Mathf.Min(d, IconCanvas.SdSeg(p, p0, p1) - r);
                }
                return d;
            });
        }

        private static void Potion(IconCanvas c, Color liquid)
        {
            var glass = new Color(0.75f, 0.88f, 1f);
            c.Glow(new Vector2(0, -0.2f), 0.75f, liquid, 0.35f);
            c.Shape(glass, p => Mathf.Min(IconCanvas.SdCircle(p, new Vector2(0, -0.22f), 0.52f), IconCanvas.SdBox(p, new Vector2(0, 0.38f), new Vector2(0.15f, 0.22f), 0, 0.04f)));
            c.Shape(liquid, p => Mathf.Max(IconCanvas.SdCircle(p, new Vector2(0, -0.22f), 0.44f), p.y - 0.0f), false);
            c.Box(Wood, new Vector2(0, 0.62f), new Vector2(0.17f, 0.1f), 0, 0.03f);
            c.Circle(new Color(1, 1, 1, 0.85f), new Vector2(-0.22f, -0.05f), 0.09f, false);
            c.Circle(new Color(1, 1, 1, 0.7f), new Vector2(0.18f, -0.4f), 0.04f, false);
        }

        private static void Gem(IconCanvas c, Color k, bool glow)
        {
            if (glow) c.Glow(Vector2.zero, 0.85f, k, 0.5f);
            Vector2 t = new Vector2(0, 0.78f), b = new Vector2(0, -0.78f);
            Vector2 l = new Vector2(-0.42f, 0.18f), r = new Vector2(0.42f, 0.18f), l2 = new Vector2(-0.34f, -0.3f), r2 = new Vector2(0.34f, -0.3f);
            c.Poly(k, t, r, r2, b, l2, l);
            // Facets: lit left face, shaded right face, bright centre ridge.
            c.Poly(Color.Lerp(k, Color.white, 0.45f), t, new Vector2(-0.08f, 0.1f), new Vector2(-0.06f, -0.5f), b, l2, l);
            c.Poly(Color.Lerp(k, new Color(0.1f, 0.1f, 0.35f), 0.35f), t, r, r2, b, new Vector2(0.08f, -0.4f), new Vector2(0.1f, 0.12f));
            c.Seg(new Color(1, 1, 1, 0.8f), new Vector2(-0.22f, 0.45f), new Vector2(-0.3f, 0.12f), 0.03f, false);
        }

        private static void Orb(IconCanvas c, Color k)
        {
            c.Glow(Vector2.zero, 0.95f, k, 0.8f);
            c.Circle(k, Vector2.zero, 0.42f);
            c.Circle(Color.Lerp(k, Color.white, 0.6f), new Vector2(-0.05f, 0.05f), 0.22f, false);
            c.Circle(new Color(1, 1, 1, 0.9f), new Vector2(-0.16f, 0.16f), 0.08f, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                c.Circle(Color.Lerp(k, Color.white, 0.5f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.68f, 0.05f, false);
            }
        }

        private static void Log(IconCanvas c)
        {
            c.Box(Wood, new Vector2(-0.08f, -0.05f), new Vector2(0.6f, 0.3f), 30f, 0.25f);
            var end = new Vector2(0.44f, 0.27f);
            c.Shape(WoodLight, p => IconCanvas.SdEllipse(IconCanvas.Rot(p - end, -30f), new Vector2(0.17f, 0.3f)));
            c.Shape(new Color(0.62f, 0.42f, 0.22f), p => Mathf.Abs(IconCanvas.SdEllipse(IconCanvas.Rot(p - end, -30f), new Vector2(0.09f, 0.17f))) - 0.015f, false);
            c.Seg(new Color(0.4f, 0.24f, 0.12f), new Vector2(-0.55f, -0.18f), new Vector2(0.05f, 0.16f), 0.018f, false);
            c.Seg(new Color(0.4f, 0.24f, 0.12f), new Vector2(-0.4f, -0.4f), new Vector2(0.15f, -0.08f), 0.018f, false);
        }

        private static void Rock(IconCanvas c, Color k, bool ore)
        {
            c.Poly(k, new Vector2(-0.62f, -0.42f), new Vector2(-0.5f, 0.12f), new Vector2(-0.12f, 0.5f), new Vector2(0.35f, 0.42f), new Vector2(0.65f, 0.0f), new Vector2(0.55f, -0.45f));
            c.Poly(Color.Lerp(k, Color.white, 0.3f), new Vector2(-0.5f, 0.12f), new Vector2(-0.12f, 0.5f), new Vector2(0.35f, 0.42f), new Vector2(0.05f, 0.05f), new Vector2(-0.3f, -0.05f));
            if (ore)
            {
                var o = new Color(0.95f, 0.6f, 0.4f);
                c.Poly(o, new Vector2(-0.3f, -0.25f), new Vector2(-0.18f, -0.05f), new Vector2(-0.05f, -0.25f));
                c.Poly(o, new Vector2(0.2f, 0.05f), new Vector2(0.35f, 0.22f), new Vector2(0.45f, 0.0f));
                c.Poly(o, new Vector2(0.15f, -0.35f), new Vector2(0.26f, -0.2f), new Vector2(0.36f, -0.36f));
            }
        }

        private static void Ingot(IconCanvas c, Color k)
        {
            c.Poly(Color.Lerp(k, Color.black, 0.2f), new Vector2(-0.68f, -0.32f), new Vector2(0.68f, -0.32f), new Vector2(0.48f, 0.18f), new Vector2(-0.48f, 0.18f));
            c.Poly(Color.Lerp(k, Color.white, 0.35f), new Vector2(-0.48f, 0.18f), new Vector2(0.48f, 0.18f), new Vector2(0.36f, 0.4f), new Vector2(-0.36f, 0.4f));
            c.Seg(new Color(1, 1, 1, 0.8f), new Vector2(-0.5f, -0.1f), new Vector2(-0.38f, 0.12f), 0.025f, false);
        }

        private static void Fiber(IconCanvas c, Color k)
        {
            for (int i = -2; i <= 2; i++)
                c.Seg(Color.Lerp(k, Color.white, (i + 2) * 0.06f), new Vector2(i * 0.1f, -0.7f), new Vector2(i * 0.22f, 0.7f), 0.04f);
            c.Box(new Color(0.85f, 0.7f, 0.45f), new Vector2(0, -0.12f), new Vector2(0.3f, 0.07f), 0, 0.03f);
        }

        private static void Hide(IconCanvas c, Color k)
        {
            c.Poly(k, new Vector2(-0.55f, 0.55f), new Vector2(-0.2f, 0.4f), new Vector2(0.2f, 0.4f), new Vector2(0.55f, 0.55f), new Vector2(0.4f, 0.1f),
                new Vector2(0.55f, -0.5f), new Vector2(0.15f, -0.38f), new Vector2(0, -0.6f), new Vector2(-0.15f, -0.38f), new Vector2(-0.55f, -0.5f), new Vector2(-0.4f, 0.1f));
            c.Poly(Color.Lerp(k, Color.white, 0.25f), new Vector2(-0.2f, 0.3f), new Vector2(0.2f, 0.3f), new Vector2(0.15f, -0.2f), new Vector2(-0.15f, -0.2f));
        }

        private static void Bone(IconCanvas c, Color k)
        {
            Vector2 a = new Vector2(-0.45f, -0.45f), b = new Vector2(0.45f, 0.45f);
            c.Shape(k, p => Mathf.Min(IconCanvas.SdSeg(p, a, b) - 0.1f,
                Mathf.Min(Mathf.Min(IconCanvas.SdCircle(p, a + new Vector2(-0.12f, 0.08f), 0.14f), IconCanvas.SdCircle(p, a + new Vector2(0.08f, -0.12f), 0.14f)),
                          Mathf.Min(IconCanvas.SdCircle(p, b + new Vector2(0.12f, -0.08f), 0.14f), IconCanvas.SdCircle(p, b + new Vector2(-0.08f, 0.12f), 0.14f)))));
        }

        private static void Slime(IconCanvas c, Color k)
        {
            c.Glow(new Vector2(0, -0.1f), 0.8f, k, 0.3f);
            c.Shape(k, p => Mathf.Max(IconCanvas.SdCircle(p, new Vector2(0, -0.05f), 0.58f), -p.y - 0.42f));
            c.Circle(new Color(1, 1, 1, 0.85f), new Vector2(-0.25f, 0.2f), 0.1f, false);
            c.Circle(new Color(0.05f, 0.1f, 0.15f), new Vector2(-0.16f, -0.08f), 0.07f, false);
            c.Circle(new Color(0.05f, 0.1f, 0.15f), new Vector2(0.18f, -0.08f), 0.07f, false);
        }

        private static void Berries(IconCanvas c, Color k)
        {
            c.Poly(Leaf, new Vector2(0.05f, 0.35f), new Vector2(0.4f, 0.75f), new Vector2(0.62f, 0.45f));
            c.Circle(Color.Lerp(k, Color.black, 0.15f), new Vector2(0.26f, -0.02f), 0.3f);
            c.Circle(k, new Vector2(-0.24f, 0.02f), 0.3f);
            c.Circle(Color.Lerp(k, Color.white, 0.1f), new Vector2(0.0f, -0.38f), 0.32f);
            foreach (var h in new[] { new Vector2(-0.33f, 0.12f), new Vector2(0.17f, 0.08f), new Vector2(-0.1f, -0.27f) })
                c.Circle(new Color(1, 1, 1, 0.8f), h, 0.06f, false);
        }

        private static void Fruit(IconCanvas c, Color k)
        {
            c.Shape(k, p => IconCanvas.SdEllipse(p - new Vector2(0, -0.1f), new Vector2(0.48f, 0.58f)));
            c.Poly(Leaf, new Vector2(-0.25f, 0.42f), new Vector2(0, 0.75f), new Vector2(0.25f, 0.42f), new Vector2(0, 0.52f));
            c.Circle(new Color(1, 1, 1, 0.7f), new Vector2(-0.2f, 0.12f), 0.08f, false);
        }

        private static void Meat(IconCanvas c, Color k, bool cooked)
        {
            c.Seg(new Color(0.95f, 0.92f, 0.85f), new Vector2(0.1f, 0.1f), new Vector2(0.6f, 0.6f), 0.07f);
            c.Circle(new Color(0.95f, 0.92f, 0.85f), new Vector2(0.62f, 0.7f), 0.1f);
            c.Circle(new Color(0.95f, 0.92f, 0.85f), new Vector2(0.72f, 0.58f), 0.1f);
            c.Shape(k, p => IconCanvas.SdEllipse(IconCanvas.Rot(p - new Vector2(-0.18f, -0.18f), 45f), new Vector2(0.4f, 0.55f)));
            if (cooked)
            {
                var g = Color.Lerp(k, Color.black, 0.35f);
                c.Seg(g, new Vector2(-0.45f, -0.05f), new Vector2(-0.05f, -0.45f), 0.03f, false);
                c.Seg(g, new Vector2(-0.3f, 0.12f), new Vector2(0.1f, -0.28f), 0.03f, false);
            }
            c.Circle(new Color(1, 1, 1, 0.55f), new Vector2(-0.35f, 0.02f), 0.07f, false);
        }

        private static void Chest(IconCanvas c, Color k)
        {
            c.Poly(k, new Vector2(-0.6f, 0.5f), new Vector2(-0.22f, 0.62f), new Vector2(0, 0.45f), new Vector2(0.22f, 0.62f), new Vector2(0.6f, 0.5f),
                new Vector2(0.5f, 0.05f), new Vector2(0.4f, -0.65f), new Vector2(-0.4f, -0.65f), new Vector2(-0.5f, 0.05f));
            c.Seg(Color.Lerp(k, Color.black, 0.3f), new Vector2(0, 0.42f), new Vector2(0, -0.6f), 0.025f, false);
            c.Box(new Color(0.5f, 0.32f, 0.18f), new Vector2(0, -0.2f), new Vector2(0.44f, 0.07f), 0, 0.02f);
            c.Box(GoldC, new Vector2(0, -0.2f), new Vector2(0.08f, 0.08f), 0, 0.02f);
        }

        private static void Hood(IconCanvas c, Color k)
        {
            c.Shape(k, p => Mathf.Max(IconCanvas.SdCircle(p, new Vector2(0, -0.05f), 0.6f), -p.y - 0.4f));
            c.Shape(new Color(0.12f, 0.08f, 0.06f), p => Mathf.Max(IconCanvas.SdCircle(p, new Vector2(0, -0.2f), 0.34f), -p.y - 0.4f), false);
            c.Seg(Color.Lerp(k, Color.white, 0.35f), new Vector2(-0.35f, 0.35f), new Vector2(-0.1f, 0.5f), 0.03f, false);
        }

        private static void Boot(IconCanvas c, Color k)
        {
            c.Poly(k, new Vector2(-0.35f, 0.65f), new Vector2(0.15f, 0.65f), new Vector2(0.15f, -0.15f), new Vector2(0.62f, -0.3f), new Vector2(0.62f, -0.62f), new Vector2(-0.35f, -0.62f));
            c.Box(Color.Lerp(k, Color.black, 0.35f), new Vector2(0.13f, -0.56f), new Vector2(0.5f, 0.07f), 0, 0.02f, false);
            c.Box(Color.Lerp(k, Color.white, 0.25f), new Vector2(-0.1f, 0.55f), new Vector2(0.27f, 0.08f), 0, 0.02f);
        }

        private static void Amulet(IconCanvas c, Color k)
        {
            c.Shape(GoldC, p => Mathf.Abs(IconCanvas.SdEllipse(p - new Vector2(0, 0.25f), new Vector2(0.45f, 0.5f))) - 0.025f);
            c.Glow(new Vector2(0, -0.3f), 0.55f, k, 0.6f);
            c.Circle(GoldC, new Vector2(0, -0.3f), 0.3f);
            c.Poly(k, new Vector2(0, 0.0f), new Vector2(0.2f, -0.3f), new Vector2(0, -0.58f), new Vector2(-0.2f, -0.3f));
            c.Poly(Color.Lerp(k, Color.white, 0.55f), new Vector2(0, 0.0f), new Vector2(0, -0.58f), new Vector2(-0.2f, -0.3f));
        }

        private static void Campfire(IconCanvas c)
        {
            c.Glow(new Vector2(0, 0.05f), 0.8f, new Color(1f, 0.55f, 0.15f), 0.6f);
            c.Seg(Wood, new Vector2(-0.6f, -0.62f), new Vector2(0.55f, -0.3f), 0.1f);
            c.Seg(Wood, new Vector2(0.6f, -0.62f), new Vector2(-0.55f, -0.3f), 0.1f);
            c.Shape(new Color(1f, 0.45f, 0.12f), p => Mathf.Max(IconCanvas.SdCircle(p, new Vector2(0, -0.18f), 0.36f), IconCanvas.SdSeg(p, new Vector2(0, -0.2f), new Vector2(0, 0.65f)) - 0.38f + (p.y + 0.2f) * 0.42f));
            c.Shape(new Color(1f, 0.85f, 0.35f), p => Mathf.Max(IconCanvas.SdCircle(p, new Vector2(0, -0.25f), 0.2f), IconCanvas.SdSeg(p, new Vector2(0, -0.25f), new Vector2(0, 0.3f)) - 0.2f + (p.y + 0.25f) * 0.35f), false);
        }

        private static void Wall(IconCanvas c, Color k)
        {
            c.Box(k, Vector2.zero, new Vector2(0.62f, 0.6f), 0, 0.04f);
            var g = Color.Lerp(k, Color.black, 0.35f);
            for (int i = -1; i <= 1; i++) c.Seg(g, new Vector2(i * 0.3f + 0.15f, -0.55f), new Vector2(i * 0.3f + 0.15f, 0.55f), 0.02f, false);
            c.Box(Color.Lerp(k, Color.black, 0.2f), new Vector2(0, 0.3f), new Vector2(0.66f, 0.07f), 0, 0.02f);
            c.Box(Color.Lerp(k, Color.black, 0.2f), new Vector2(0, -0.3f), new Vector2(0.66f, 0.07f), 0, 0.02f);
        }

        private static void Floor(IconCanvas c, Color k)
        {
            c.Poly(k, new Vector2(-0.72f, 0f), new Vector2(0f, 0.42f), new Vector2(0.72f, 0f), new Vector2(0f, -0.42f));
            var g = Color.Lerp(k, Color.black, 0.35f);
            for (int i = 1; i <= 3; i++)
            {
                float t = i / 4f;
                c.Seg(g, Vector2.Lerp(new Vector2(-0.72f, 0f), new Vector2(0f, 0.42f), t), Vector2.Lerp(new Vector2(0f, -0.42f), new Vector2(0.72f, 0f), t), 0.015f, false);
            }
            c.Poly(Color.Lerp(k, Color.black, 0.4f), new Vector2(-0.72f, 0f), new Vector2(0f, -0.42f), new Vector2(0f, -0.56f), new Vector2(-0.72f, -0.14f));
            c.Poly(Color.Lerp(k, Color.black, 0.25f), new Vector2(0.72f, 0f), new Vector2(0f, -0.42f), new Vector2(0f, -0.56f), new Vector2(0.72f, -0.14f));
        }

        private static void Door(IconCanvas c, Color k)
        {
            c.Shape(k, p => Mathf.Min(IconCanvas.SdBox(p, new Vector2(0, -0.2f), new Vector2(0.45f, 0.5f), 0, 0.02f), IconCanvas.SdCircle(p, new Vector2(0, 0.28f), 0.45f)));
            var g = Color.Lerp(k, Color.black, 0.35f);
            c.Seg(g, new Vector2(-0.15f, -0.65f), new Vector2(-0.15f, 0.62f), 0.02f, false);
            c.Seg(g, new Vector2(0.15f, -0.65f), new Vector2(0.15f, 0.62f), 0.02f, false);
            c.Circle(GoldC, new Vector2(0.28f, -0.15f), 0.07f);
        }

        // ------------------------------------------------------------------ Canvas
        private sealed class IconCanvas
        {
            private readonly Color[] _px = new Color[N * N];
            private static readonly Color Ink = new Color(0.05f, 0.05f, 0.13f, 1f);
            private const float Px = 2f / N;
            private const float InkWidth = 0.05f;

            public static Vector2 Rot(Vector2 p, float deg)
            {
                float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
                return new Vector2(c * p.x + s * p.y, -s * p.x + c * p.y);
            }

            public static float SdCircle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

            public static float SdSeg(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 pa = p - a, ba = b - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                return (pa - ba * h).magnitude;
            }

            public static float SdBox(Vector2 p, Vector2 c, Vector2 half, float deg, float round)
            {
                var q = Rot(p - c, deg);
                q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - half + new Vector2(round, round);
                return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - round;
            }

            /// <summary>Approximate ellipse distance (good enough for anti-aliased edges).</summary>
            public static float SdEllipse(Vector2 p, Vector2 r)
            {
                float k0 = new Vector2(p.x / r.x, p.y / r.y).magnitude;
                float k1 = new Vector2(p.x / (r.x * r.x), p.y / (r.y * r.y)).magnitude;
                return k1 < 1e-5f ? -Mathf.Min(r.x, r.y) : k0 * (k0 - 1f) / k1;
            }

            public static float SdPoly(Vector2 p, Vector2[] v)
            {
                float d = Vector2.Dot(p - v[0], p - v[0]);
                float s = 1f;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
                {
                    Vector2 e = v[j] - v[i], w = p - v[i];
                    Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                    d = Mathf.Min(d, Vector2.Dot(b, b));
                    bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                    if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
                }
                return s * Mathf.Sqrt(d);
            }

            public void Circle(Color col, Vector2 c, float r, bool ink = true) => Shape(col, p => SdCircle(p, c, r), ink);
            public void Seg(Color col, Vector2 a, Vector2 b, float r, bool ink = true) => Shape(col, p => SdSeg(p, a, b) - r, ink);
            public void Box(Color col, Vector2 c, Vector2 half, float deg, float round, bool ink = true) => Shape(col, p => SdBox(p, c, half, deg, round), ink);
            public void Poly(Color col, params Vector2[] v) => Shape(col, p => SdPoly(p, v));

            /// <summary>Fills a shape with lighting and a bright rim, over an optional dark ink outline.</summary>
            public void Shape(Color col, Func<Vector2, float> sdf, bool ink = true)
            {
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2((x + 0.5f) * Px - 1f, (y + 0.5f) * Px - 1f);
                    float d = sdf(p);
                    if (d > InkWidth + Px) continue;
                    int i = y * N + x;
                    if (ink)
                    {
                        float ai = Mathf.Clamp01(0.5f - (d - InkWidth) / Px);
                        Blend(i, Ink, ai);
                    }
                    float af = Mathf.Clamp01(0.5f - d / Px) * col.a;
                    if (af <= 0f) continue;
                    // Light from the top-left; a bright rim on the lit edge, a darker rim on the far edge.
                    float side = Mathf.Clamp(p.y - p.x, -1.4f, 1.4f) / 1.4f;
                    float rim = Mathf.Clamp01(1f + d / 0.08f);
                    var c = new Color(col.r, col.g, col.b) * (0.86f + 0.2f * side);
                    if (side > 0f) c = Color.Lerp(c, Color.white, rim * side * 0.45f);
                    else c = Color.Lerp(c, new Color(0.08f, 0.06f, 0.2f), rim * -side * 0.35f);
                    Blend(i, c, af);
                }
            }

            /// <summary>Soft additive halo behind a magical item.</summary>
            public void Glow(Vector2 c, float r, Color col, float strength)
            {
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2((x + 0.5f) * Px - 1f, (y + 0.5f) * Px - 1f);
                    float t = 1f - (p - c).magnitude / r;
                    if (t <= 0f) continue;
                    Blend(y * N + x, col, t * t * strength);
                }
            }

            private void Blend(int i, Color c, float a)
            {
                if (a <= 0f) return;
                var d = _px[i];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                _px[i] = new Color(
                    (c.r * a + d.r * d.a * (1f - a)) / outA,
                    (c.g * a + d.g * d.a * (1f - a)) / outA,
                    (c.b * a + d.b * d.a * (1f - a)) / outA,
                    outA);
            }

            public Sprite ToSprite(string name)
            {
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                tex.SetPixels(_px);
                tex.Apply(true, true);
                return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
