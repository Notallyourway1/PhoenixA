using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// What stands on each world, its models, and Configs\Scatters.cfg for Parallax Continued. Every world with ground has its
// own landmark and its own small things underfoot, no two alike. Stone and ice worlds also get boulders between the two
// and rubble round each landmark's foot; living worlds get woods in three shapes and shades, a thicket in their forests,
// bushes along the forest edges and grass round the craft. And every world has one kind of giant, 40 to 120 m tall, one to
// every dozen square kilometres (Colossi.cs has their shapes, Skins.cs what they are made of where it is not the ground).
namespace PhoenixTex
{
    public sealed class Grove
    {
        public string World, Stone = "rock";     // the ground material the landmark is painted with
        public ShapeSpec Tall, Small;
        public string Tint, SmallTint;           // null: takes the colour of the ground it stands on
        public bool Living;                      // painted from its own atlas of bark and leaf
        public int[] Leaf, Bark;
        public ShapeSpec Rock, Rubble;           // stone and ice worlds
        public ShapeSpec Woods, Thicket, Bush, Grass;    // living worlds
        public ShapeSpec Hanging;                // a world that is pulled at from above: stones that hang over its ground
        public string SmallGlass;                // the glass the small things are splinters of, if any
        public ShapeSpec Colossus, Trim;         // the giant; its other half where it is made of two things
        public string Glass;                     // the glass its crystals are of, if any (Skins.Tints), or the sheen of its metal (Skins.Sheens)
        public string Skin, TrimSkin;            // what the giant's halves are made of; null: the landmark's stone
        public string Metal;                     // its colour, if it is metal
    }

    // One thing Parallax stands on a world, and how it stands there.
    public sealed class Layer
    {
        public string Name, Key;                 // the scatter's name in the config; its part of the model files' names
        public ShapeSpec Shape;
        public string Parent;                    // not null: stands where that scatter's things stand (a SharedScatter)
        public double Spacing, Fill;             // metres between them where they grow; how much of the ground the noise leaves
        public double Range, Near, Mid;          // metres: drawn out to; the closest model out to; the middle one out to
        public string Noise = "simplexPerlin";
        // The noise's size in metres (frequency = radius / NoiseSize). Parallax runs its first octave at twice that
        // frequency, so the patches it makes come out about a third of this across: measured on the kernel, the forest
        // noise at 1400 m gives forests and clearings about 400 m across, the boulders' 160 m fields about 35 m.
        public double NoiseSize;
        public int Octaves = 4, NoiseSeed, Seed;
        public bool Inverted;
        public double Cutoff = 0.3, Randomness = 0.7, Deviance;
        public string MinScale, MaxScale;
        public int Collision = -1;
        public bool FromCraft;                   // range counted from the craft, not the camera
        public string[] Bare = new string[0];    // biomes where none stand
        public double MinAltitude = -100000, MaxAltitude = 1000000, Fade = 6;
        public int Cap0, Cap1, Cap2;
        public double CullStart = 15, CullMargin = -40;
        // the look
        public string Texture, Bump, Colour;
        public bool ByTerrain, Wind, Glow, TwoSided;
        public string GlowColour;
        public double SpecPower = 20, SpecIntensity = 0.02, Fresnel = 4, Environment = 0.2, Hapke = 0.5;
        public string FresnelColour = "0.05,0.05,0.05,1";
        public double WindStart, WindFactor, WindIntensity;
        public double GlowNormal = 0.3, GlowPower = 3, GlowStrength = 0.5;     // light through it from behind
        public string Glass;                     // sees into it: the tint of the picture of its inside
        public double Refraction = 0.7, Eta = 0.75;
        public string Shine;                     // the picture glass takes its shine from; its own when left out
        public bool Upright;                     // stands straight up, not square to the slope
        // where on a slope it stops growing: by default none past 21 degrees, all of them under 14
        public double SteepContrast = 4.5, SteepMidpoint = 0.731;
    }

    public static class Scatters
    {
        public const string Models = "PhoenixA/Models/Structures/";
        const string Ground = "PhoenixA/Textures/PluginData/Terrain/";
        const string Atlases = "PhoenixA/Textures/PluginData/Flora/";
        public const double GiantArea = 12e6;    // square metres to one giant, where the ground is level enough
        public const double GiantRange = 8000;

        public static readonly Grove[] Groves = Build();

        static Grove[] Build()
        {
            List<Grove> g = new List<Grove>();
            // the worlds round Ignavar
            g.Add(G("Calivarn", "columns", S(Shape.Columns, 11, 1.0, 0.0, 1.0), S(Shape.Splinters, 0.9, 1, 0.8, 0.8)));
            g.Add(G("Scorvik", "cracked", S(Shape.Chimneys, 9, 1.3, 0.8, 1.0), S(Shape.Nodules, 1.1, 0.8, 1.2, 0.8), "1.25,1.05,0.45"));
            g.Add(G("Gelumbra", "ice", S(Shape.Needles, 17, 1.0, 0.8, 1.0), S(Shape.Chips, 0.8, 1.0, 1.3, 0.9)));
            g.Add(G("Cinerath", "shale", S(Shape.Yardangs, 14, 1.3, 1.0, 1.0), S(Shape.Pebbles, 0.8, 0.45, 0.7, 1.2)));
            g.Add(G("Vigilorn", "ice", S(Shape.Pedestals, 8, 1.3, 0.8, 1.3), S(Shape.Pebbles, 0.9, 0.8, 0.4, 0.8)));
            g.Add(Live("Nidelle", S(Shape.Parasol, 13, 1.0, 1.0, 1.0), S(Shape.Tuft, 0.7, 0.5, 1.0, 1.0), C3(46, 140, 96), C3(92, 66, 48)));
            // the worlds of the first cluster stars
            g.Add(G("Veshtal", "crust", S(Shape.Cones, 9, 1.2, 1.0, 1.0), S(Shape.Cobbles, 0.9, 0.7, 1.4, 1.0)));
            g.Add(G("Ormune", "shale", S(Shape.Spires, 16, 1.0, 1.0, 1.0), S(Shape.Cobbles, 1.0, 0.55, 0.6, 0.8)));
            g.Add(G("Dreval", "rock", S(Shape.Boulders, 7, 0.75, 1.3, 1.0), S(Shape.Pebbles, 0.9, 0.7, 1.4, 1.4)));
            g.Add(G("Thalquen", "ice", S(Shape.Penitentes, 9, 1.0, 1.0, 1.0), S(Shape.Splinters, 0.7, 1, 1.0, 1.1)));
            g.Add(G("Cindrel", "crust", S(Shape.Coral, 8, 1.0, 1.0, 1.0), S(Shape.Nodules, 0.8, 0.9, 0.8, 1.2)));
            g.Add(G("Marwake", "shale", S(Shape.Arch, 17, 1.0, 0.95, 1.0), S(Shape.Chips, 1.1, 1.6, 0.8, 0.8)));
            g.Add(G("Ixmeru", "cracked", S(Shape.Mounds, 11, 1.2, 0.8, 1.0), S(Shape.Cobbles, 0.7, 1.0, 0.6, 1.2), "1.2,1.1,0.5"));
            g.Add(G("Sorvaine", "crystal", S(Shape.Crystals, 10, 0.8, 0.75, 1.0), S(Shape.Chips, 0.9, 2.2, 0.7, 1.0), "0.75,0.95,1.35"));
            g.Add(G("Tolvane", "rock", S(Shape.Slabs, 8, 1.0, 1.0, 1.0), S(Shape.Splinters, 1.0, 1, 1.5, 0.7)));
            g.Add(G("Skeldrin", "ice", S(Shape.Needles, 9, 0.5, 0.6, 0.7), S(Shape.Cobbles, 1.2, 0.8, 1.7, 0.8)));
            g.Add(G("Nemmuth", "columns", S(Shape.Shards, 8, 1.3, 0.8, 0.8), S(Shape.Chips, 0.7, 0.4, 1.0, 1.4)));
            g.Add(G("Isarqe", "crust", S(Shape.Chimneys, 7, 1.9, 1.3, 1.7), S(Shape.Cobbles, 0.9, 0.4, 0.9, 1.1)));
            g.Add(G("Wyndrel", "crystal", S(Shape.Crystals, 7, 1.6, 1.3, 1.3), S(Shape.Splinters, 0.8, 1, 1.6, 0.8), "1.05,0.65,1.35"));
            // the outer cluster
            g.Add(G("Haskel", "crystal", S(Shape.Shards, 12, 0.6, 0.6, 1.0), S(Shape.Chips, 0.8, 3.0, 0.6, 0.9), "0.45,0.45,0.55"));
            g.Add(G("Ysmere", "ice", S(Shape.Rosette, 7, 1.0, 1.0, 1.0), S(Shape.Nodules, 0.6, 1.0, 0.3, 1.5), "1.0,1.1,1.3"));
            g.Add(G("Corvenne", "shale", S(Shape.Pedestals, 13, 1.0, 1.0, 1.0), S(Shape.Cobbles, 1.3, 0.5, 0.5, 0.7)));
            g.Add(Live("Maubrel", S(Shape.Palm, 15, 1.0, 1.0, 1.0), S(Shape.Flowers, 0.8, 1.0, 1.0, 1.0), C3(30, 150, 120), C3(120, 92, 60)));
            g.Add(G("Quenby", "regolith", S(Shape.Stacks, 8, 1.3, 1.0, 1.0), S(Shape.Pebbles, 0.7, 0.9, 0.5, 1.0)));
            g.Add(G("Delvaro", "shale", S(Shape.Yardangs, 10, 2.0, 0.6, 1.7), S(Shape.Chips, 1.0, 0.3, 1.8, 0.7)));
            g.Add(G("Hollin", "ice", S(Shape.Arch, 12, 0.6, 1.4, 1.0), S(Shape.Splinters, 0.9, 1, 0.6, 0.9)));
            g.Add(G("Kethra", "rock", S(Shape.Spires, 12, 0.35, 0.0, 1.7), S(Shape.Pebbles, 1.1, 0.6, 1.7, 0.7)));
            g.Add(Live("Brisael", S(Shape.Conifer, 17, 1.0, 1.0, 1.0), S(Shape.Shrub, 1.1, 1.0, 1.0, 1.0), C3(40, 104, 52), C3(96, 66, 42)));
            g.Add(G("Oriq", "regolith", S(Shape.Mounds, 8, 0.55, 1.6, 1.8), S(Shape.Cobbles, 0.8, 1.0, 1.0, 1.0)));
            g.Add(Live("Lumeth", S(Shape.Tree, 12, 1.0, 1.0, 1.0), S(Shape.Sprouts, 0.8, 1.0, 1.0, 1.0), C3(136, 176, 88), C3(104, 86, 70)));
            g.Add(G("Gresk", "columns", S(Shape.Columns, 14, 0.5, 0.45, 0.65), S(Shape.Splinters, 1.2, 1, 1.0, 0.6)));
            g.Add(Live("Faruna", S(Shape.Bulbs, 9, 1.0, 1.0, 1.0), S(Shape.Buttons, 0.8, 1.0, 1.0, 1.0), C3(170, 172, 52), C3(98, 104, 58)));
            g.Add(G("Nimbari", "ice", S(Shape.Slabs, 11, 0.45, 0.6, 0.7), S(Shape.Pebbles, 0.6, 0.35, 0.2, 1.0)));
            g.Add(G("Solvash", "shale", S(Shape.Arch, 23, 1.7, 0.6, 1.0), S(Shape.Nodules, 0.9, 0.55, 0.9, 1.0)));
            g.Add(Live("Irrel", S(Shape.Mushrooms, 10, 1.0, 1.0, 1.0), S(Shape.Tuft, 0.9, 1.4, 0.6, 1.3), C3(214, 118, 26), C3(212, 184, 144)));
            g.Add(G("Caddoc", "crust", S(Shape.Stacks, 10, 0.6, 2.2, 1.4), S(Shape.Chips, 0.9, 1.2, 1.1, 1.0)));
            g.Add(G("Arvund", "shale", S(Shape.Crystals, 9, 0.35, 1.9, 0.75),S(Shape.Chips, 0.8, 0.8, 1.5, 0.8)));
            g.Add(Live("Zephrine", S(Shape.Ribbons, 14, 1.0, 1.0, 1.0), S(Shape.Sprouts, 0.7, 0.4, 1.7, 1.4), C3(64, 150, 110), C3(40, 96, 90)));
            g.Add(G("Duskel", "ice", S(Shape.Stacks, 7, 0.4, 0.5, 0.6), S(Shape.Cobbles, 0.9, 1.0, 0.2, 0.9)));
            g.Add(G("Hethrin", "cracked", S(Shape.Chimneys, 13, 0.8, 1.6, 0.7), S(Shape.Nodules, 0.9, 1.0, 1.4, 0.7), "1.2,1.0,0.55"));
            g.Add(G("Skerrow", "ice", S(Shape.Pedestals, 10, 0.7, 1.6, 0.7), S(Shape.Nodules, 0.7, 1.2, 0.5, 1.0)));
            g.Add(G("Rukmar", "columns", S(Shape.Needles, 13, 1.2, 1.9, 1.3), S(Shape.Splinters, 0.7, 1, 0.7, 1.5), "0.6,0.4,0.4"));
            g.Add(Live("Yselde", S(Shape.Fern, 9, 1.0, 1.0, 1.0), S(Shape.Sprouts, 0.9, 1.5, 0.8, 0.8), C3(150, 14, 44), C3(70, 24, 30)));
            g.Add(G("Torvik", "ice", S(Shape.Boulders, 6, 0.55, 0.4, 1.6), S(Shape.Pebbles, 1.0, 0.6, 0.3, 1.5)));
            g.Add(G("Embrel", "crust", S(Shape.Coral, 6, 1.7, 1.8, 0.67), S(Shape.Cobbles, 0.8, 0.8, 1.8, 1.3)));
            g.Add(G("Azrik", "crystal", S(Shape.Crystals, 16, 0.25, 0.9, 0.65), S(Shape.Splinters, 0.9, 1, 0.8, 0.7), "1.4,1.15,0.5"));
            g.Add(G("Belune", "rock", S(Shape.Needles, 11, 0.9, 1.2, 0.5), S(Shape.Nodules, 1.0, 0.45, 0.4, 1.3), "1.3,1.05,1.15"));
            g.Add(Live("Corrim", S(Shape.Spiral, 11, 1.0, 1.0, 1.0), S(Shape.Buttons, 0.7, 0.7, 2.2, 1.5), C3(34, 46, 34), C3(150, 112, 52)));
            g.Add(G("Dathe", "ice", S(Shape.Spires, 14, 1.6, 0.6, 0.7), S(Shape.Chips, 1.0, 1.8, 0.9, 0.9)));
            g.Add(G("Enniv", "regolith", S(Shape.Mounds, 7, 0.75, 0.25, 0.7), S(Shape.Pebbles, 0.7, 1.0, 0.15, 0.8), "1.25,1.2,1.1"));
            g.Add(G("Voshti", "crystal", S(Shape.Shards, 9, 1.8, 1.7, 1.2), S(Shape.Chips, 0.9, 1.0, 1.9, 0.8), "0.4,0.75,0.75"));
            g.Add(G("Wenlo", "ice", S(Shape.Chimneys, 11, 1.0, 0.5, 1.4), S(Shape.Splinters, 1.0, 1, 0.5, 1.2), "0.8,1.2,1.15"));
            g.Add(G("Ghorran", "crust", S(Shape.Yardangs, 8, 0.7, 1.9, 0.7), S(Shape.Cobbles, 1.1, 0.9, 1.2, 0.7)));
            g.Add(G("Nokta", "crust", S(Shape.Rosette, 10, 2.2, 0.55, 1.6), S(Shape.Nodules, 0.7, 1.0, 1.7, 1.4), "0.9,0.7,1.2"));
            // by the black hole: metal crystals on the stripped core, spikes left by ice boiling off, and the rest
            g.Add(G("Vardusk", "columns", S(Shape.Crystals, 13, 1.1, 1.6, 0.9), S(Shape.Shards, 1.0, 1.2, 0.6, 1.2), "1.25,1.05,0.85"));
            g.Add(G("Thessryn", "ice", S(Shape.Penitentes, 12, 1.3, 0.6, 1.4), S(Shape.Chips, 0.8, 1.4, 1.2, 0.8)));
            g.Add(G("Kovarre", "rock", S(Shape.Cones, 10, 0.7, 1.5, 0.8), S(Shape.Nodules, 0.9, 1.3, 0.9, 0.8), "1.15,1.2,0.75"));
            g.Add(G("Penumel", "shale", S(Shape.Arch, 14, 1.2, 1.2, 0.7), S(Shape.Pebbles, 0.9, 0.8, 0.9, 1.1), "1.2,0.95,1.2"));
            g.Add(Live("Aubrin", S(Shape.Bulbs, 13, 1.3, 0.8, 1.2), S(Shape.Sprouts, 0.8, 1.0, 1.3, 1.0), C3(150, 42, 146), C3(66, 34, 44)));
            // torn apart: tilted slabs, glass where the melt splashed, and stones that no longer weigh enough to lie down
            g.Add(Torn(G("Crevane", "slabs", S(Shape.Upturned, 16, 1.0, 1.0, 1.0), S(Shape.Shards, 1.2, 1.3, 0.7, 0.9)), "Ember", S(Shape.Hanging, 26, 0.75, 1.2, 1.0)));
            g.Add(Torn(G("Rhasken", "rock", S(Shape.Upturned, 10, 1.3, 1.6, 0.75), S(Shape.Shards, 0.8, 0.7, 1.2, 1.2)), "Smoke", S(Shape.Hanging, 17, 0.95, 1.5, 0.8)));
            // the giants: how tall, and three settings of their own that Colossi.cs explains by each shape
            // crystals grown through the ground; Tolvane's are slabs of rock thrown up in a fan by a blow from below
            Stand(g, "Sorvaine", Shape.Cluster, 115, 0.9, 1, 1, "Blue");
            Stand(g, "Dathe", Shape.Cluster, 95, 0.45, 0.75, 1.5, "Ice");
            Stand(g, "Arvund", Shape.Cluster, 72, 1.5, 1.35, 0.7, "Clear");
            Stand(g, "Wyndrel", Shape.Geode, 62, 1, 1, 1, "Violet");
            Stand(g, "Nokta", Shape.Geode, 50, 1.35, 1.3, 0.8, "Pink");
            Stand(g, "Oriq", Shape.Geode, 44, 0.7, 0.8, 1.2, "Green");
            Stand(g, "Azrik", Shape.Fan, 78, 1, 1, 1, "Gold");
            Stand(g, "Nimbari", Shape.Fan, 64, 0.75, 1.5, 0.75, "Ice");
            Stand(g, "Tolvane", Shape.Fan, 52, 1.2, 1.7, 0.6);
            // ice: waves that froze as they broke, hollow blades, tusks
            Stand(g, "Gelumbra", Shape.Wave, 62, 1, 1, 1);
            Stand(g, "Skerrow", Shape.Wave, 46, 0.75, 1.45, 1.15);
            Stand(g, "Solvash", Shape.Wave, 54, 0.35, 1.25, 1.3);
            Stand(g, "Thalquen", Shape.Sails, 96, 1, 1, 1);
            Stand(g, "Thessryn", Shape.Sails, 80, 0.7, 0.75, 2);
            Stand(g, "Vigilorn", Shape.Tusks, 70, 1, 1, 1);
            Stand(g, "Skeldrin", Shape.Tusks, 42, 1.5, 0.8, 1.5);
            Stand(g, "Ghorran", Shape.Tusks, 84, 0.6, 1.35, 0.67);
            Stand(g, "Kethra", Shape.Tusks, 58, 1.25, 1.6, 0.5);
            // melt: twisted black glass, and splashes that set as they rose
            Stand(g, "Haskel", Shape.Twist, 92, 1.3, 1, 1, "Smoke");
            Stand(g, "Rukmar", Shape.Twist, 84, 0.8, 1.2, 0.67, "Ember");
            Stand(g, "Veshtal", Shape.Twist, 72, 2, 0.75, 1.33, "Flame");
            Stand(g, "Wenlo", Shape.Crown, 52, 1, 1, 1);
            Stand(g, "Ixmeru", Shape.Crown, 44, 1.7, 1.25, 0.7);
            Stand(g, "Enniv", Shape.Crown, 42, 0.5, 0.85, 1.5);
            // stone cut by the wind
            Stand(g, "Cinerath", Shape.Fin, 86, 1, 1, 1);
            Stand(g, "Marwake", Shape.Fin, 100, 1.25, 1.15, 3);
            Stand(g, "Delvaro", Shape.Fin, 56, 1.7, 0.8, 4);
            Stand(g, "Torvik", Shape.Fin, 62, 0.8, 1.15, 1);
            Stand(g, "Ormune", Shape.Balanced, 76, 1.1, 0.8, 1);
            Stand(g, "Corvenne", Shape.Balanced, 66, 0.8, 1.1, 3);
            Stand(g, "Duskel", Shape.Balanced, 50, 1.45, 1, 1);
            Stand(g, "Quenby", Shape.Balanced, 45, 1, 1.3, 2);
            Stand(g, "Hollin", Shape.Ring, 72, 0.75, 1, 1);
            Stand(g, "Penumel", Shape.Ring, 78, 1.1, 0.8, 1);
            Stand(g, "Dreval", Shape.Ring, 60, 1.45, 1.2, 1.7);
            // metal grown in steps, and black diamonds
            Stand(g, "Vardusk", Shape.Hopper, 74, 1, 1, 1, "Iron", "Etched", "1.25,1.08,0.9");
            Stand(g, "Isarqe", Shape.Hopper, 54, 0.8, 2, 1.4, "Bismuth", "Oxide", "1.15,1.1,1.1");
            Stand(g, "Caddoc", Shape.Hopper, 88, 0.9, 0.5, 0.7, "Steel", "Polished", "0.62,0.66,0.74");
            Stand(g, "Kovarre", Shape.Hopper, 50, 0.2, 1.6, 1.7, "Brass", "Polished", "1.9,1.55,0.72");
            Stand(g, "Voshti", Shape.Diamond, 58, 1.35, 1, 1, "Teal");
            Stand(g, "Cindrel", Shape.Diamond, 64, 1, 1.3, 0.6, "Night");
            // lava that cooled in columns, terraces left by hot springs, roses of plates
            Stand(g, "Calivarn", Shape.Organ, 104, 1, 1, 1);
            Stand(g, "Nemmuth", Shape.Organ, 58, 0.7, 1.35, 3);
            Stand(g, "Gresk", Shape.Organ, 76, 0.5, 0.9, 2);
            Stand(g, "Scorvik", Shape.Terraces, 46, 1, 1, 1);
            Stand(g, "Hethrin", Shape.Terraces, 60, 1.6, 0.75, 1.35);
            Stand(g, "Ysmere", Shape.Rose, 54, 1, 0.8, 1);
            Stand(g, "Embrel", Shape.Rose, 42, 0.6, 1.5, 0.75);
            Stand(g, "Belune", Shape.Rose, 60, 1.3, 1.1, 1.25);
            // spires pulled in two, with glass that ran out between the halves
            Stand(g, "Crevane", Shape.Split, 112, 1, 1, 1, "Amber");
            Stand(g, "Rhasken", Shape.Split, 66, 1.5, 0.6, 1.45, "Garnet");
            // one great plant or shell for each living world
            Stand(g, "Nidelle", Shape.Canopy, 82, 1, 1, 1, null, "Bark", null, "Leaf");
            Stand(g, "Maubrel", Shape.Ammonite, 58, 1, 1, 1, null, "Shell", null, "Leaf");
            Stand(g, "Brisael", Shape.Sequoia, 120, 1, 1, 1, null, "Bark", null, "Leaf");
            Stand(g, "Lumeth", Shape.Banyan, 66, 1, 1, 1, null, "Bark", null, "Leaf");
            Stand(g, "Faruna", Shape.Lantern, 56, 1, 1, 1, null, "Bark", null, "Flesh");
            Stand(g, "Irrel", Shape.Toadstool, 74, 1, 1, 1, null, "Flesh", null, "Flesh");
            Stand(g, "Zephrine", Shape.Kelp, 86, 1, 1, 1, null, "Flesh", null, "Flesh");
            Stand(g, "Yselde", Shape.Fiddlehead, 60, 1, 1, 1, null, "Flesh", null, "Leaf");
            Stand(g, "Corrim", Shape.Turret, 66, 1, 1, 1, null, "Shell", null, "Leaf");
            Stand(g, "Aubrin", Shape.Blossom, 48, 1, 1, 1, null, "Flesh", null, "Flesh");
            return g.ToArray();
        }

        // gives a world its giant
        static void Stand(List<Grove> all, string world, Shape kind, double size, double a, double b, double c, string glass = null, string skin = null, string metal = null, string trimSkin = null)
        {
            foreach (Grove g in all)
            {
                if (g.World != world) continue;
                if (g.Colossus != null) throw new ArgumentException(world + " has two giants");
                g.Colossus = S(kind, size, a, b, c);
                g.Colossus.Seed = 109000 + GlowSeed(world);
                g.Glass = glass;
                g.Skin = skin;
                g.Metal = metal;
                g.TrimSkin = trimSkin;
                if (Colossi.TwoParts(kind))
                {
                    g.Trim = S(kind, size, a, b, c);
                    g.Trim.Seed = g.Colossus.Seed;       // the same giant's other half
                    g.Trim.Part = 1;
                }
                return;
            }
            throw new ArgumentException("no world " + world);
        }

        static ShapeSpec S(Shape kind, double size, double a, double b, double c)
        {
            return new ShapeSpec { Kind = kind, Size = size, A = a, B = b, C = c };
        }

        static int[] C3(int r, int g, int b) { return new[] { r, g, b }; }

        // a number from lo to hi, the same every time for this world and k
        static double J(string world, int k, double lo, double hi) { return lo + (hi - lo) * Noise.Unit(k, 31, 7, GlowSeed(world)); }

        static Grove G(string world, string stone, ShapeSpec tall, ShapeSpec small, string tint = null)
        {
            tall.Seed = 9000 + GlowSeed(world);
            small.Seed = 19000 + GlowSeed(world);
            Grove g = new Grove { World = world, Stone = stone, Tall = tall, Small = small, Tint = tint, SmallTint = tint };
            // a boulder of the world's own stone: shale breaks flat, ice and crystal break ragged
            bool flat = stone == "shale" || stone == "regolith", sharp = stone == "ice" || stone == "crystal" || stone == "cracked";
            g.Rock = S(Shape.Rock, 1.6 * J(world, 1, 0.8, 1.3), flat ? J(world, 2, 0.4, 0.6) : J(world, 2, 0.6, 1.0),
                       sharp ? J(world, 3, 1.2, 1.7) : J(world, 3, 0.6, 1.3), J(world, 4, 0.5, 1.3));
            g.Rock.Seed = 29000 + GlowSeed(world);
            g.Rubble = S(Shape.Rubble, tall.Size, J(world, 5, 0.5, 0.8), J(world, 6, 0.8, 1.3), J(world, 7, 0.8, 1.2));
            g.Rubble.Seed = 39000 + GlowSeed(world);
            return g;
        }

        static Grove Torn(Grove g, string glass, ShapeSpec hanging)
        {
            g.SmallGlass = glass;
            g.Hanging = hanging;
            hanging.Seed = 89000 + GlowSeed(g.World);
            return g;
        }

        static Grove Live(string world, ShapeSpec tall, ShapeSpec small, int[] leaf, int[] bark)
        {
            Grove g = G(world, "bark", tall, small);
            g.Rock = g.Rubble = null;
            g.Living = true;
            g.Leaf = leaf;
            g.Bark = bark;
            // two cousins of the landmark plant, smaller and shaped a little otherwise
            g.Woods = S(tall.Kind, tall.Size * 0.82, tall.A * 1.15, tall.B * 0.9, tall.C * 1.2);
            g.Woods.Seed = 49000 + GlowSeed(world);
            g.Thicket = S(tall.Kind, tall.Size * 0.68, tall.A * 0.9, tall.B * 1.12, tall.C * 0.85);
            g.Thicket.Seed = 59000 + GlowSeed(world);
            g.Bush = S(Shape.Shrub, 2.2 * J(world, 8, 0.8, 1.25), J(world, 9, 0.8, 1.3), J(world, 10, 0.7, 1.4), J(world, 11, 0.8, 1.3));
            g.Bush.Seed = 69000 + GlowSeed(world);
            g.Grass = S(Shape.Grass, 0.5 * J(world, 12, 0.8, 1.3), J(world, 13, 0.3, 0.9), J(world, 14, 0.8, 1.3), J(world, 15, 0.8, 1.3));
            g.Grass.Seed = 79000 + GlowSeed(world);
            return g;
        }

        // a number from a name, the same everywhere
        static int GlowSeed(string name)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in name) h = (h ^ c) * 16777619u;
                return (int)(h & 0xFFFF);
            }
        }

        public static string ModelName(string world, string key, int lod)
        {
            return world + "_" + key + lod;       // lod 0 is the close one, as Parallax counts
        }

        public static string ModelName(string world, bool tall, int lod) { return ModelName(world, tall ? "tall" : "small", lod); }

        // ---- the ground under them ----
        public static double Radius(string world)
        {
            switch (world)
            {
                case "Calivarn": return 350000;
                case "Scorvik": return 280000;
                case "Gelumbra": return 220000;
                case "Cinerath": return 450000;
                case "Vigilorn": return 240000;
                case "Nidelle": return 500000;
            }
            // of a broken world, how far from its middle most of its ground is: Parallax counts the triangles that are there
            foreach (PlanetSpec p in Systems.Planets) if (p.Name == world) return p.Ground > 0 ? p.Ground : p.Radius;
            throw new ArgumentException("no world " + world);
        }

        // The stock world each one is copied from, which sets how finely the game cuts its ground: Parallax places so many
        // things per triangle of that mesh, and the triangles of a level 8 world have 16 times the area of a level 10 one.
        public static string Template(string world)
        {
            switch (world)
            {
                case "Calivarn": case "Scorvik": return "Moho";
                case "Gelumbra": return "Vall";
                case "Cinerath": return "Duna";
                case "Vigilorn": return "Eeloo";
                case "Nidelle": return "Laythe";
            }
            foreach (PlanetSpec p in Systems.Planets)
                if (p.Name == world) return p.Air == null ? "Moho" : p.Air == "Breathable" ? "Laythe" : p.Air == "Thin" ? "Duna" : "Eve";
            throw new ArgumentException("no world " + world);
        }

        // The deepest the game cuts the ground of the pack's copies of each stock world, as KSP.log reports them
        // ("Minimum Subdivision Level for PHA_... (MaxLevel is n)"). These are the copies' levels, not the stock worlds'
        // own: stock Moho, Duna and Eeloo log 9.
        public static int MaxLevel(string template)
        {
            switch (template)
            {
                case "Moho": return 8;
                case "Vall": return 9;
                case "Eeloo": case "Duna": case "Laythe": case "Eve": return 10;
            }
            throw new ArgumentException("no level known for " + template);
        }

        // The area, in square metres, of one of the triangles Parallax counts its things in. Parallax lays its grid on
        // each cube face (which runs from -1 to 1) in cells 1/(7*2^level) wide, and thins its tries away from the middle
        // of the face so the ground everywhere gets what the middle gets, where one unit of the face is one radius.
        public static double CellArea(string world)
        {
            double edge = Radius(world) / (7 * Math.Pow(2, MaxLevel(Template(world))));
            return edge * edge / 2;
        }

        // Seeds for the noise that groups things into patches. Parallax adds three times the seed to a unit direction in
        // single precision before it scales the noise up to the world, so a big seed rounds the ground off into blocks
        // tens of metres wide; up to 10 the rounding stays near a metre. Each kind of patch on a world has its own.
        static int NoiseSeedOf(string world, int kind) { return (GlowSeed(world) + 3 * kind) % 11; }

        // biomes where nothing stands: seas, lava, tar
        static string[] Bare(string world)
        {
            switch (world)
            {
                case "Calivarn": return new[] { "LavaSea", "Fissures" };
                case "Scorvik": return new[] { "Calderas" };
                case "Nidelle": return new[] { "Ocean", "Shore", "IceCap", "Peaks" };
            }
            foreach (PlanetSpec p in Systems.Planets)
            {
                if (p.Name != world) continue;
                if (p.Kind == "Temperate") return new[] { "Ocean", "Shore", "IceCap", "Peaks" };
                if (p.Kind == "Molten") return new[] { "LavaLakes" };
                if (p.Kind == "Carbon") return new[] { "TarPools" };
                if (p.Kind == "Shattered") return new[] { "BurningChasms", "MoltenHeart" };
            }
            return new string[0];
        }

        // a living world's dry land, where no trees grow: open grass, with the bushes in belts where the forest noise
        // would have its edges, as everywhere else
        static string Dry(string world) { return world == "Nidelle" ? "Redlands" : "Drylands"; }

        // every biome of a living world but its forest
        static string[] NotForest(string world)
        {
            return new[] { "Ocean", "Shore", "Lowlands", Dry(world), "Highlands", "Peaks", "IceCap" };
        }

        static string[] With(string[] a, params string[] b)
        {
            List<string> all = new List<string>(a);
            foreach (string s in b) if (!all.Contains(s)) all.Add(s);
            return all.ToArray();
        }

        static string Times(string tint, double k)
        {
            string[] p = tint.Split(',');
            return N(double.Parse(p[0], CultureInfo.InvariantCulture) * k) + "," + N(double.Parse(p[1], CultureInfo.InvariantCulture) * k) + ","
                   + N(double.Parse(p[2], CultureInfo.InvariantCulture) * k);
        }

        // ---- what stands on each world ----
        public static List<Layer> Layers(Grove g)
        {
            return g.Living ? LivingLayers(g) : StoneLayers(g);
        }

        // How high a plant's close model reaches, in its own metres, as Parallax's wind measures it. The wind moves each
        // corner by its height there (before the plant is scaled), so this sets how far a plant's top moves.
        static readonly Dictionary<string, double> tops = new Dictionary<string, double>();
        public static double TopOf(ShapeSpec s)
        {
            string key = s.Kind + "," + s.Size.ToString("R") + "," + s.A.ToString("R") + "," + s.B.ToString("R") + "," + s.C.ToString("R") + "," + s.Seed;
            lock (tops)
            {
                double top;
                if (tops.TryGetValue(key, out top)) return top;
                top = 0;
                foreach (Vec p in Structures.Build(s, 2).Points) top = Math.Max(top, p.Y);
                return tops[key] = top;
            }
        }

        // Glass: a little of its own colour outside, and inside it a picture of lit facets that shifts as you walk
        // round (Parallax adds that where the sun falls on it, and lets the sun through from behind).
        static Layer Vitreous(Layer l, string glass)
        {
            Tint t = Skins.Named(glass);
            l.Texture = Skins.Folder + "Glass.dds";
            l.Bump = Skins.Folder + "Glass_Normal.dds";
            l.ByTerrain = false;
            l.Colour = N(t.R * t.Body * 0.7) + "," + N(t.G * t.Body * 0.7) + "," + N(t.B * t.Body * 0.7);
            l.Shine = Skins.Folder + "Gloss.dds";
            l.SpecPower = 220; l.SpecIntensity = 0.5; l.Fresnel = 3; l.Environment = 0.9; l.FresnelColour = "0.45,0.5,0.6,1"; l.Hapke = 0.7;
            bool dark = t.Body < 0.2;         // black glass keeps most of it to itself
            Lit(l, glass, dark ? 1.3 : 3.0, dark ? 3.5 : 3.2);
            return l;
        }

        static void Lit(Layer l, string glass, double inside, double through)
        {
            Tint t = Skins.Named(glass);
            l.Glass = glass;
            l.Refraction = inside;
            // how much is let through: the light is spread as if the skin leant half against it
            l.Glow = true; l.GlowNormal = -0.5; l.GlowPower = 2; l.GlowStrength = through;
            l.GlowColour = N(0.5 + 0.5 * t.R) + "," + N(0.5 + 0.5 * t.G) + "," + N(0.5 + 0.5 * t.B) + ",1";
        }

        static Layer Metallic(Layer l, string skin, string colour, string sheen)
        {
            l.Texture = Skins.Folder + skin + ".dds";
            l.Bump = Skins.Folder + skin + "_Normal.dds";
            l.ByTerrain = false;
            // most of what a metal shows is what it mirrors: its own colour is dark
            l.Colour = Times(colour, 0.22);
            l.Glass = sheen;
            // bent this hard, the way it looks into its picture hangs mostly on how the face stands, as a mirror does
            l.Eta = 0.4;
            l.Refraction = 3.4;
            string[] c = Times(colour, 0.55).Split(',');
            l.SpecPower = 40; l.SpecIntensity = 3; l.Fresnel = 1.2; l.Environment = 1; l.Hapke = 0.8;
            l.FresnelColour = c[0] + "," + c[1] + "," + c[2] + ",1";
            return l;
        }

        // how a giant stands; what it is made of comes after
        static Layer Giant(Grove g)
        {
            double range = Math.Min(GiantRange, Math.Round(Radius(g.World) / 4));
            return new Layer
            {
                Name = "Colossus", Key = "colossus", Shape = g.Colossus, Spacing = Math.Sqrt(GiantArea), Fill = 1, Range = range,
                Near = Math.Min(600, range * 0.2), Mid = Math.Min(2500, range * 0.5), NoiseSize = 4000, Octaves = 1, NoiseSeed = NoiseSeedOf(g.World, 0),
                // the noise is always over nothing, so it never thins them: they stand anywhere level enough
                Seed = g.Colossus.Seed % 131, Cutoff = 0, Randomness = 1, Deviance = 0.05, MinScale = "0.75,0.75,0.75", MaxScale = "1.15,1.2,1.15",
                Collision = 3, Bare = Bare(g.World), Cap0 = 20, Cap1 = 30, Cap2 = 80, CullStart = 300, CullMargin = -200, Upright = Colossi.Upright(g.Colossus.Kind),
                // none past 12 degrees of slope, all of them under 7: their feet are up to 100 m across
                SteepContrast = 9.6, SteepMidpoint = 0.935
            };
        }

        static Layer Trim(Grove g)
        {
            return new Layer { Name = "ColossusTrim", Key = "trim", Shape = g.Trim, Parent = "Colossus", Collision = -1, Cap0 = 20, Cap1 = 30, Cap2 = 80, CullStart = 300, CullMargin = -200 };
        }

        static List<Layer> StoneLayers(Grove g)
        {
            List<Layer> all = new List<Layer>();
            string world = g.World;
            string[] bare = Bare(world);
            string stone = Ground + g.Stone + "_Color.dds", small = Ground + (g.Stone == "ice" || g.Stone == "crystal" ? g.Stone : "rock") + "_Color.dds";
            bool glassy = g.Stone == "crystal", icy = g.Stone == "ice";

            // The ground materials average about half grey, so twice brings them back to the colour meant. Rocks a little
            // darker than the ground and pebbles a little lighter stand out from it; at its own colour they vanish.
            Func<Layer, string, double, Layer> paint = delegate(Layer l, string texture, double shade)
            {
                l.Texture = texture;
                l.Bump = texture.Replace("_Color.dds", "_Normal.dds");
                l.ByTerrain = g.Tint == null;
                l.Colour = g.Tint == null ? N(1.75 * shade) + "," + N(1.75 * shade) + "," + N(1.75 * shade) : Times(g.Tint, shade);
                bool clear = texture.Contains("crystal_"), frozen = texture.Contains("ice_");
                l.SpecPower = clear ? 90 : frozen ? 50 : 20;
                l.SpecIntensity = clear ? 0.45 : frozen ? 0.2 : 0.02;
                l.Fresnel = clear ? 3 : 4;
                l.Environment = clear ? 0.5 : 0.2;
                l.FresnelColour = clear ? "0.35,0.4,0.5,1" : "0.05,0.05,0.05,1";
                return l;
            };

            // Landmarks stand in groups of about ten, some 400 m across, with a kilometre or so of open ground between.
            Layer landmark = paint(new Layer
            {
                Name = "Landmark", Key = "tall", Shape = g.Tall, Spacing = 110, Fill = 1, Range = 1800, Near = 220, Mid = 650,
                NoiseSize = 1400, Octaves = 3, NoiseSeed = NoiseSeedOf(world, 0), Seed = g.Tall.Seed % 131, Cutoff = 0.65, Randomness = 0.6,
                Deviance = 0.12, MinScale = "0.45,0.4,0.45", MaxScale = "1.3,1.45,1.3", Collision = 3, Bare = bare,
                Cap0 = 40, Cap1 = 200, Cap2 = 1100, CullStart = 60
            }, stone, 1);
            bool grown = g.Tall.Kind == Shape.Crystals || g.Tall.Kind == Shape.Shards;
            if (grown && g.Metal != null) Metallic(landmark, g.Skin, g.Metal, g.Glass);
            else if (grown && g.Glass != null) Vitreous(landmark, g.Glass);
            else if (icy) Lit(landmark, "Ice", 0.9, 2);
            all.Add(landmark);
            all.Add(paint(new Layer
            {
                Name = "Rubble", Key = "rubble", Shape = g.Rubble, Parent = "Landmark", Collision = -1, Cap0 = 40, Cap1 = 200, Cap2 = 1100, CullStart = 60
            }, stone, 0.8));
            // Boulders lie in fields round scattered points, with bare ground between. Parallax's cellular noise is never
            // below a half, so it only thins anything turned over (1 - n): kept above 0.7, it leaves about 38% of the
            // ground (by the kernel's own sums, three octaves), in fields some 35 m across with 55 m between, the
            // biggest boulders nearest the middle of each field.
            all.Add(paint(new Layer
            {
                Name = "Boulders", Key = "rock", Shape = g.Rock, Spacing = 16, Fill = 2.0, Range = 600, Near = 45, Mid = 160,
                Noise = "simplexCellular", NoiseSize = 160, Octaves = 3, NoiseSeed = NoiseSeedOf(world, 1), Inverted = true, Seed = g.Rock.Seed % 131,
                Cutoff = 0.7, Randomness = 0.6, Deviance = 0.2, MinScale = "0.35,0.3,0.35", MaxScale = "1.8,1.6,1.8", Collision = 2,
                Bare = bare, Cap0 = 400, Cap1 = 1500, Cap2 = 11000, CullStart = 30
            }, stone, 0.75));
            // Parallax weighs every try in each whole quad of ground the range touches (1.5 km across on a level 8 world),
            // every frame: the pebbles come a few times closer, and the boulders carry the rest
            all.Add(paint(new Layer
            {
                Name = "Underfoot", Key = "small", Shape = g.Small, Spacing = 9, Fill = 1.8, Range = 150, Near = 35, Mid = 75,
                NoiseSize = 60, NoiseSeed = NoiseSeedOf(world, 2), Seed = g.Small.Seed % 131, Deviance = 0.2,
                MinScale = "0.4,0.4,0.4", MaxScale = "1.2,1.2,1.2", FromCraft = true, Bare = bare,
                Cap0 = 1000, Cap1 = 2500, Cap2 = 6000, CullStart = 15
            }, small, 1.25));
            if (g.SmallGlass != null) Vitreous(all[all.Count - 1], g.SmallGlass);
            // hanging stones: in loose swarms, a hundred metres and more from one to the next, on level ground and on slopes alike
            if (g.Hanging != null)
                all.Add(paint(new Layer
                {
                    Name = "Hanging", Key = "hanging", Shape = g.Hanging, Spacing = 130, Fill = 1, Range = 2200, Near = 260, Mid = 800,
                    NoiseSize = 1100, Octaves = 3, NoiseSeed = NoiseSeedOf(world, 3), Seed = g.Hanging.Seed % 131, Cutoff = 0.55, Randomness = 0.8,
                    Deviance = 0.25, MinScale = "0.5,0.5,0.5", MaxScale = "1.7,1.8,1.7", Collision = 3, Bare = bare, Upright = true,
                    Cap0 = 60, Cap1 = 250, Cap2 = 1300, CullStart = 80, SteepContrast = 3, SteepMidpoint = 0.62
                }, stone, 0.9));

            Layer giant = paint(Giant(g), stone, 1);
            if (g.Colossus.Kind == Shape.Geode)
            {
                // a rind of plain dark rock, so that what is in it shines the more
                paint(giant, Ground + "rock_Color.dds", 1);
                giant.ByTerrain = false;
                giant.Colour = "0.8,0.72,0.68";
            }
            if (g.Metal != null) Metallic(giant, g.Skin, g.Metal, g.Glass);
            else if (g.Glass != null && g.Trim == null) Vitreous(giant, g.Glass);
            else if (icy) Lit(giant, "Ice", 0.9, 2);
            all.Add(giant);
            if (g.Trim != null) all.Add(Vitreous(Trim(g), g.Glass));       // a geode: crystals in its rind; a split spire: glass between its halves
            return all;
        }

        static List<Layer> LivingLayers(Grove g)
        {
            List<Layer> all = new List<Layer>();
            string world = g.World;
            string[] bare = Bare(world), woods = With(bare, Dry(world));
            string glow = N(Math.Min(1, g.Leaf[0] / 255.0 * 1.4)) + "," + N(Math.Min(1, g.Leaf[1] / 255.0 * 1.4)) + "," + N(Math.Min(1, g.Leaf[2] / 255.0 * 1.4)) + ",1";
            // The woods share one noise n, so their trees stand together in forests with clearings between, each about
            // 400 m across: kept where 0.5 + 0.5n is over a half, the forest's edge is where n is 0. Parallax
            // turns a noise over as 1 - |n|, a ridge along n = 0, so the bushes on that noise, kept above 0.85, grow in
            // hedges along both sides of every forest edge, and the open middle of each clearing is left to the grass.
            int forest = NoiseSeedOf(world, 0);
            Func<Layer, string, Layer> plant = delegate(Layer l, string atlas)
            {
                l.Texture = Atlases + atlas + ".dds";
                l.Bump = Atlases + world + "_Normal.dds";
                l.Colour = "1,1,1";
                l.Hapke = 0.8;
                l.Wind = true;
                l.Glow = true;
                l.GlowColour = glow;
                // Parallax fades things in over the fade range centred on each limit: none at the water's edge, more
                // and more up to 60 m above it, all of them from there to 2.57 km, and none above 2.63 km
                l.MinAltitude = 30;
                l.MaxAltitude = 2600;
                l.Fade = 60;
                return l;
            };
            Func<ShapeSpec, double, Layer> tree = delegate(ShapeSpec s, double spacing)
            {
                bool solid = !(s.Kind == Shape.Ribbons || s.Kind == Shape.Fern);
                // one tree to 400 square metres in each of the two layers, where the forest noise lets them stand: about
                // one every 14 metres in a forest, drawn out to a kilometre (stock Kerbin's oaks are one to 2000)
                return new Layer
                {
                    Shape = s, Spacing = spacing, Fill = 1.0, Range = 1000, Near = 120, Mid = 380, NoiseSize = 1400, Octaves = 5,
                    NoiseSeed = forest, Cutoff = 0.5, Randomness = 0.35, Deviance = 0.4, MinScale = "0.55,0.5,0.55", MaxScale = "1.25,1.35,1.25",
                    Collision = solid ? 3 : -1, Bare = woods, Cap0 = 300, Cap1 = 1500, Cap2 = 9000, CullStart = 60,
                    // a tree bends from its root, more the higher up (as height to the 1.5), its top 0.1 x the square
                    // root of its height across for each unit of wind: about 17 cm on a 3 m tree and 40 on a 16 m one
                    WindStart = 0, WindFactor = 1.5, WindIntensity = 0.1 / TopOf(s)
                };
            };

            Layer a = tree(g.Tall, 20); a.Name = "Landmark"; a.Key = "tall"; a.Seed = g.Tall.Seed % 131;
            Layer b = tree(g.Woods, 20); b.Name = "Woods"; b.Key = "woods"; b.Seed = g.Woods.Seed % 131;
            // in the forest biome the trees stand thick
            Layer c = tree(g.Thicket, 14); c.Name = "Thicket"; c.Key = "thicket"; c.Seed = g.Thicket.Seed % 131; c.Range = 600; c.Near = 80; c.Mid = 250;
            c.NoiseSize = 200; c.NoiseSeed = NoiseSeedOf(world, 1); c.Cutoff = 0.2; c.Randomness = 0.6; c.Cap2 = 7000; c.Bare = NotForest(world);
            if (c.Collision == 3) c.Collision = 2;
            all.Add(plant(a, world));
            all.Add(plant(b, world + "_b"));
            all.Add(plant(c, world + "_c"));

            Layer bush = plant(new Layer
            {
                Name = "Shrubs", Key = "bush", Shape = g.Bush, Spacing = 9, Fill = 1.5, Range = 450, Near = 50, Mid = 150, NoiseSize = 1400,
                Octaves = 5, NoiseSeed = forest, Inverted = true, Seed = g.Bush.Seed % 131, Cutoff = 0.85, Randomness = 0.6, Deviance = 0.4,
                MinScale = "0.5,0.45,0.5", MaxScale = "1.5,1.3,1.5", Bare = bare, Cap0 = 600, Cap1 = 2500, Cap2 = 13500, CullStart = 25,
                // a bush bends from the ground as its height, its top 0.12 x its height to the 0.6 across for each unit
                WindStart = 0, WindFactor = 1.0, WindIntensity = 0.12 * Math.Pow(TopOf(g.Bush), -0.4)
            }, world);
            all.Add(bush);

            // grass round the craft, coloured by the ground it grows from
            all.Add(new Layer
            {
                Name = "Grass", Key = "grass", Shape = g.Grass, Spacing = 1.8, Fill = 1.3, Range = 70, Near = 12, Mid = 30, NoiseSize = 40,
                NoiseSeed = NoiseSeedOf(world, 2), Seed = g.Grass.Seed % 131, Cutoff = 0.25, Randomness = 0.6, Deviance = 0.3,
                MinScale = "0.6,0.6,0.6", MaxScale = "1.4,1.4,1.4", FromCraft = true, Bare = bare, MinAltitude = 15, MaxAltitude = 2600, Fade = 20,
                Cap0 = 1500, Cap1 = 4000, Cap2 = 9000, CullStart = 8, CullMargin = -5,
                Texture = Atlases + "Grass.dds", Bump = Atlases + "Flat.dds", ByTerrain = true, Colour = "1.5,1.5,1.5", Hapke = 1,
                Wind = true, Glow = true, GlowColour = glow, TwoSided = true, WindStart = 0.05, WindFactor = 1.0, WindIntensity = 0.2
            });

            all.Add(plant(new Layer
            {
                Name = "Underfoot", Key = "small", Shape = g.Small, Spacing = 4.5, Fill = 1.8, Range = 130, Near = 35, Mid = 75,
                NoiseSize = 60, NoiseSeed = NoiseSeedOf(world, 3), Seed = g.Small.Seed % 131, Deviance = 0.3,
                MinScale = "0.4,0.4,0.4", MaxScale = "1.2,1.2,1.2", FromCraft = true, Cap0 = 1000, Cap1 = 2500, Cap2 = 6000, CullStart = 15,
                WindStart = 0.05, WindFactor = 0.8, WindIntensity = 0.1
            }, world));
            all[all.Count - 1].Bare = bare;

            // The giant is painted in the colours of the world's plants, from pictures that repeat every few metres: the
            // plants' own, one to a plant, would be a blur on something this big. It is too stout for the wind.
            Func<Layer, string, int[], bool, Layer> flesh = delegate(Layer l, string skin, int[] colour, bool leaf)
            {
                l.Texture = Skins.Folder + skin + ".dds";
                l.Bump = Skins.Folder + skin + "_Normal.dds";
                l.Colour = N(colour[0] / 255.0 * 2) + "," + N(colour[1] / 255.0 * 2) + "," + N(colour[2] / 255.0 * 2);
                l.Hapke = 0.8;
                l.SpecPower = skin == "Shell" ? 60 : 25;
                l.SpecIntensity = skin == "Shell" ? 0.4 : skin == "Flesh" ? 0.15 : 0.03;
                l.Glow = leaf;
                l.GlowColour = glow;
                l.GlowStrength = 0.6;
                l.MinAltitude = 30; l.MaxAltitude = 2600; l.Fade = 60;
                return l;
            };
            all.Add(flesh(Giant(g), g.Skin, g.Bark, false));
            all.Add(flesh(Trim(g), g.TrimSkin, g.Leaf, true));
            return all;
        }

        // ---- the files ----
        public static void WriteModels(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (Grove g in Groves)
                foreach (Layer l in Layers(g))
                    for (int lod = 0; lod < 3; lod++)
                    {
                        string name = ModelName(g.World, l.Key, lod);
                        Model m = Structures.Build(l.Shape, 2 - lod);
                        File.WriteAllBytes(Path.Combine(folder, name + ".mu"), m.Mu(name));
                    }
        }

        // one picture per living world and shade: bark on its left half, leaf on its right
        public static byte[] Atlas(Grove g, int width, int height, int shade = 0)
        {
            byte[] rgba = new byte[width * height * 4];
            // the cousins: one lighter and yellower, one darker and cooler
            double[] leafShade = shade == 1 ? new[] { 1.16, 1.1, 0.8 } : shade == 2 ? new[] { 0.78, 0.88, 1.02 } : new[] { 1.0, 1.0, 1.0 };
            double barkShade = shade == 1 ? 1.08 : shade == 2 ? 0.9 : 1.0;
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    bool leaf = i >= width / 2;
                    double k = Grain(g, i, j, width, height);
                    int o = (j * width + i) * 4;
                    for (int c = 0; c < 3; c++)
                        rgba[o + c] = Clip((leaf ? g.Leaf[c] * leafShade[c] : g.Bark[c] * barkShade) * k);
                    rgba[o + 3] = 40;                        // barely glossy
                }
            return rgba;
        }

        // How light the atlas is at a point: the plants' grain, patches and leaf veins. The models repeat this picture
        // upwards, so the noise is taken round a circle: no seam.
        static double Grain(Grove g, int i, int j, int width, int height)
        {
            int seed = g.Tall.Seed;
            bool leaf = i >= width / 2;
            double u = i / (double)width, v = j / (double)height;
            double cv = Math.Cos(2 * Math.PI * v), sv = Math.Sin(2 * Math.PI * v);
            double grain = leaf ? Noise.Fbm(u * 46, cv * 3.7, sv * 3.7, 4, seed) : Noise.Fbm(u * 120, cv * 1.4, sv * 1.4, 4, seed + 1);
            double patch = Noise.Fbm(u * 9, cv * 0.8, sv * 0.8 + 2.5, 3, seed + 2);
            double vein = leaf ? Math.Max(0, 1 - Math.Abs(Noise.Gradient(u * 30, cv * 2.4, sv * 2.4 + 4.5, seed + 3)) * 7) : 0;
            return 1 + grain * (leaf ? 0.55 : 0.9) + patch * 0.35 + vein * 0.30;
        }

        // the bumps of that grain, the way Parallax reads normal maps: x in alpha, y in green
        public static byte[] AtlasNormals(Grove g, int width, int height)
        {
            double[] h = new double[width * height];
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++) h[j * width + i] = Grain(g, i, j, width, height);
            byte[] rgba = new byte[width * height * 4];
            const double strength = 2.5;
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    int left = Math.Max(0, i - 1), right = Math.Min(width - 1, i + 1);
                    if ((left < width / 2) != (i < width / 2)) left = i;        // bark and leaf do not bump into each other
                    if ((right < width / 2) != (i < width / 2)) right = i;
                    double nx = -(h[j * width + right] - h[j * width + left]) * strength;
                    double ny = -(h[((j + 1) % height) * width + i] - h[((j + height - 1) % height) * width + i]) * strength;
                    double length = Math.Sqrt(nx * nx + ny * ny + 1);
                    int o = (j * width + i) * 4;
                    rgba[o] = 255;
                    rgba[o + 1] = Clip((ny / length * 0.5 + 0.5) * 255);
                    rgba[o + 2] = 255;
                    rgba[o + 3] = Clip((nx / length * 0.5 + 0.5) * 255);
                }
            return rgba;
        }

        // grass blades, light at the tip and darker at the root; the ground's own colour is laid over it
        public static byte[] GrassPicture(int width, int height)
        {
            byte[] rgba = new byte[width * height * 4];
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    double up = (j + 0.5) / height;                 // the first row is the root
                    double streak = Noise.Fbm(i * 0.35, 0.5, 2.5, 3, 7717) * 0.12;
                    double k = 0.42 + 0.5 * Math.Pow(up, 0.7) + streak;
                    int o = (j * width + i) * 4;
                    rgba[o] = Clip(255 * k * 0.92);
                    rgba[o + 1] = Clip(255 * k);
                    rgba[o + 2] = Clip(255 * k * 0.82);
                    rgba[o + 3] = 30;
                }
            return rgba;
        }

        // Gusts for the plants to sway in: soft noise that repeats both ways without a seam. Parallax pushes each plant,
        // more the higher up it, by the picture's red, green and blue as they are (0 to 1, nothing taken off), each
        // along one way across the level ground, and slides the picture past as time goes on. So the picture's average
        // is a lean that never changes and only its ups and downs move the plants: it averages about 0.27, like the
        // stock wind, and each colour is its own noise spread over most of the range, from calm (0) to a strong gust,
        // so the plants bend now more one way, now another. The four shifted copies are blended so the picture repeats
        // exactly, and the blend is scaled back up where it would average the gusts away.
        public static byte[] WindPicture(int size)
        {
            byte[] rgba = new byte[size * size * 4];
            for (int c = 0; c < 3; c++)
            {
                double[] w = new double[size * size];
                double sum = 0, squares = 0;
                int seed = 5101 + 17 * c;
                Func<double, double, double> n = delegate(double x, double y) { return Noise.Fbm(x * 6, y * 6, 3.3 + 1.7 * c, 4, seed); };
                for (int j = 0; j < size; j++)
                    for (int i = 0; i < size; i++)
                    {
                        double u = i / (double)size, v = j / (double)size;
                        double[] weight = { (1 - u) * (1 - v), u * (1 - v), (1 - u) * v, u * v };
                        double spread = Math.Sqrt(weight[0] * weight[0] + weight[1] * weight[1] + weight[2] * weight[2] + weight[3] * weight[3]);
                        double x = (n(u, v) * weight[0] + n(u - 1, v) * weight[1] + n(u, v - 1) * weight[2] + n(u - 1, v - 1) * weight[3]) / spread;
                        w[j * size + i] = x;
                        sum += x; squares += x * x;
                    }
                double mean = sum / w.Length, sd = Math.Sqrt(Math.Max(1e-12, squares / w.Length - mean * mean));
                for (int k = 0; k < w.Length; k++) rgba[k * 4 + c] = Clip(70 + 75 * (w[k] - mean) / sd);
            }
            for (int k = 0; k < size * size; k++) rgba[k * 4 + 3] = 255;
            return rgba;
        }

        static byte Clip(double v) { return (byte)Math.Max(0, Math.Min(255, v + 0.5)); }

        // a flat normal map the way Parallax reads them: x in alpha, y in green
        public static byte[] Flat(int size)
        {
            byte[] rgba = new byte[size * size * 4];
            for (int i = 0; i < rgba.Length; i += 4) { rgba[i] = 255; rgba[i + 1] = 128; rgba[i + 2] = 255; rgba[i + 3] = 128; }
            return rgba;
        }

        public static void WriteAtlases(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (Grove g in Groves)
            {
                if (!g.Living) continue;
                File.WriteAllBytes(Path.Combine(folder, g.World + ".dds"), Dds.Dxt5(Atlas(g, 512, 256), 512, 256));
                File.WriteAllBytes(Path.Combine(folder, g.World + "_b.dds"), Dds.Dxt5(Atlas(g, 512, 256, 1), 512, 256));
                File.WriteAllBytes(Path.Combine(folder, g.World + "_c.dds"), Dds.Dxt5(Atlas(g, 512, 256, 2), 512, 256));
                File.WriteAllBytes(Path.Combine(folder, g.World + "_Normal.dds"), Dds.Dxt5(AtlasNormals(g, 512, 256), 512, 256));
            }
            File.WriteAllBytes(Path.Combine(folder, "Flat.dds"), Dds.Dxt5(Flat(8), 8, 8));
            File.WriteAllBytes(Path.Combine(folder, "Grass.dds"), Dds.Dxt5(GrassPicture(64, 128), 64, 128));
            File.WriteAllBytes(Path.Combine(folder, "Wind.dds"), Dds.Dxt5(WindPicture(256), 256, 256));
        }

        // ---- Configs\Scatters.cfg ----
        static string N(double v) { return v.ToString("0.#####", CultureInfo.InvariantCulture); }

        // how many Parallax tries per triangle, and the chance each one stands, for that spacing
        public static void Density(string world, Layer l, out int population, out double chance)
        {
            double wanted = CellArea(world) / (l.Spacing * l.Spacing) * l.Fill;
            population = Math.Max(1, (int)Math.Ceiling(wanted));
            chance = Math.Min(1, wanted / population);
            // four figures behind the point, or for the rare ones as many as keep four figures that count
            chance = Math.Round(chance, Math.Max(4, Math.Min(12, 3 - (int)Math.Floor(Math.Log10(chance)))));
        }

        static void Material(StringBuilder t, Layer l, string indent)
        {
            t.Append(indent + "Material\n" + indent + "{\n");
            string i = indent + "\t";
            t.Append(i + "shader = Custom/ParallaxInstancedSolid\n");
            t.Append(i + "_MainTex = " + l.Texture + "\n" + i + "_BumpMap = " + l.Bump + "\n");
            if (l.Glass != null) t.Append(i + "_RefractionTexture = " + Skins.Folder + "Inside_" + l.Glass + ".dds\n" + i + "_SpecularTexture = " + (l.Shine ?? l.Texture) + "\n");
            if (l.Wind) t.Append(i + "_WindMap = " + Atlases + "Wind.dds\n");
            t.Append(i + "_SpecularPower = " + N(l.SpecPower) + "\n" + i + "_SpecularIntensity = " + N(l.SpecIntensity) + "\n");
            t.Append(i + "_FresnelPower = " + N(l.Fresnel) + "\n" + i + "_EnvironmentMapFactor = " + N(l.Environment) + "\n");
            t.Append(i + "_BumpScale = 1\n" + i + "_Hapke = " + N(l.Hapke) + "\n");
            if (l.Wind)
                t.Append(i + "_WindScale = 0.008\n" + i + "_WindHeightStart = " + N(l.WindStart) + "\n" + i + "_WindHeightFactor = " + N(l.WindFactor) + "\n"
                         + i + "_WindSpeed = 1.2\n" + i + "_WindIntensity = " + N(l.WindIntensity) + "\n");
            if (l.Glow)
                t.Append(i + "_SubsurfaceNormalInfluence = " + N(l.GlowNormal) + "\n" + i + "_SubsurfacePower = " + N(l.GlowPower) + "\n" + i + "_SubsurfaceIntensity = " + N(l.GlowStrength) + "\n");
            if (l.Glass != null) t.Append(i + "_RefractionIntensity = " + N(l.Refraction) + "\n" + i + "_RefractionEta = " + N(l.Eta) + "\n");
            t.Append(i + "_FresnelColor = " + l.FresnelColour + "\n" + i + "_Color = " + l.Colour + ",1\n");
            if (l.Glow) t.Append(i + "_SubsurfaceColor = " + l.GlowColour + "\n");
            t.Append(i + "_CullMode = " + (l.TwoSided ? "0" : "2") + "\n");
            t.Append(i + "Keywords\n" + i + "{\n");
            if (l.TwoSided) t.Append(i + "\tname = TWO_SIDED\n");
            if (l.Glow) t.Append(i + "\tname = SUBSURFACE_SCATTERING\n");
            if (l.Glass != null) t.Append(i + "\tname = REFRACTION\n");
            if (l.Wind) t.Append(i + "\tname = WIND\n");
            t.Append(i + "}\n" + indent + "}\n");
        }

        static void Optimizations(StringBuilder t, Layer l)
        {
            t.Append("\t\t\tOptimizations\n\t\t\t{\n\t\t\t\tfrustumCullingStartRange = " + N(l.CullStart) + "\n\t\t\t\tfrustumCullingScreenMargin = " + N(l.CullMargin) + "\n");
            t.Append("\t\t\t\tmaxRenderableObjectsLOD0 = " + l.Cap0 + "\n\t\t\t\tmaxRenderableObjectsLOD1 = " + l.Cap1 + "\n\t\t\t\tmaxRenderableObjectsLOD2 = " + l.Cap2 + "\n\t\t\t}\n");
        }

        static void Scatter(StringBuilder t, Grove g, Layer l)
        {
            string world = g.World;
            if (l.Parent != null)
            {
                // stands where each of the parent's things stands, at its size and turn
                t.Append("\t\tSharedScatter\n\t\t{\n\t\t\tname = " + l.Name + "\n\t\t\tmodel = " + Models + ModelName(world, l.Key, 0) + "\n");
                t.Append("\t\t\tcollisionLevel = " + l.Collision + "\n\t\t\tparentName = " + l.Parent + "\n");
                Optimizations(t, l);
                Material(t, l, "\t\t\t");
                t.Append("\t\t\tDistribution\n\t\t\t{\n\t\t\t\tLODs\n\t\t\t\t{\n");
                for (int lod = 1; lod < 3; lod++)
                    t.Append("\t\t\t\t\tLOD\n\t\t\t\t\t{\n\t\t\t\t\t\tmodel = " + Models + ModelName(world, l.Key, lod) + "\n\t\t\t\t\t\trange = 0\n"
                             + "\t\t\t\t\t\tMaterialOverride\n\t\t\t\t\t\t{\n\t\t\t\t\t\t}\n\t\t\t\t\t}\n");
                t.Append("\t\t\t\t}\n\t\t\t}\n\t\t}\n");
                return;
            }

            int population;
            double chance;
            Density(world, l, out population, out chance);
            t.Append("\t\tScatter\n\t\t{\n\t\t\tname = " + l.Name + "\n");
            t.Append("\t\t\tmodel = " + Models + ModelName(world, l.Key, 0) + "\n");
            t.Append("\t\t\tcollisionLevel = " + l.Collision + "\n");
            if (l.FromCraft) t.Append("\t\t\tuseCraftPositionForDistanceCulling = True\n");
            Optimizations(t, l);
            t.Append("\t\t\tSubdivisionSettings\n\t\t\t{\n\t\t\t\tsubdivisionRangeMode = noSubdivision\n\t\t\t}\n");
            t.Append("\t\t\tDistributionNoise\n\t\t\t{\n\t\t\t\tnoiseType = " + l.Noise + "\n\t\t\t\tinverted = " + (l.Inverted ? "True" : "False") + "\n\t\t\t\tfrequency = "
                     + N(Math.Max(1, Math.Round(Radius(world) / l.NoiseSize))) + "\n\t\t\t\toctaves = " + l.Octaves + "\n\t\t\t\tlacunarity = 2\n\t\t\t\tseed = " + l.NoiseSeed + "\n\t\t\t}\n");
            Material(t, l, "\t\t\t");
            t.Append("\t\t\tDistribution\n\t\t\t{\n\t\t\t\tseed = " + l.Seed + "\n\t\t\t\tspawnChance = " + chance.ToString("0.############", CultureInfo.InvariantCulture) + "\n");
            t.Append("\t\t\t\trange = " + N(l.Range) + "\n\t\t\t\tpopulationMultiplier = " + population + "\n");
            t.Append("\t\t\t\tminScale = " + l.MinScale + "\n\t\t\t\tmaxScale = " + l.MaxScale + "\n");
            t.Append("\t\t\t\tscaleRandomness = " + N(l.Randomness) + "\n\t\t\t\tcutoffScale = " + N(l.Cutoff) + "\n\t\t\t\tsteepPower = 8\n\t\t\t\tsteepContrast = " + N(l.SteepContrast) + "\n\t\t\t\tsteepMidpoint = " + N(l.SteepMidpoint) + "\n");
            t.Append("\t\t\t\tmaxNormalDeviance = " + N(l.Deviance) + "\n");
            t.Append("\t\t\t\tminAltitude = " + N(l.MinAltitude) + "\n\t\t\t\tmaxAltitude = " + N(l.MaxAltitude) + "\n");
            t.Append("\t\t\t\taltitudeFadeRange = " + N(l.Fade) + "\n\t\t\t\talignToTerrainNormal = " + (l.Upright || g.Living && l.Name != "Grass" && l.Name != "Underfoot" ? "False" : "True")
                     + "\n\t\t\t\tcoloredByTerrain = " + (l.ByTerrain ? "True" : "False") + "\n");
            t.Append("\t\t\t\tLODs\n\t\t\t\t{\n");
            for (int lod = 1; lod < 3; lod++)
                t.Append("\t\t\t\t\tLOD\n\t\t\t\t\t{\n\t\t\t\t\t\tmodel = " + Models + ModelName(world, l.Key, lod) + "\n\t\t\t\t\t\trange = " + N(lod == 1 ? l.Near : l.Mid)
                         + "\n\t\t\t\t\t\tMaterialOverride\n\t\t\t\t\t\t{\n\t\t\t\t\t\t}\n\t\t\t\t\t}\n");
            t.Append("\t\t\t\t}\n");
            if (l.Bare.Length > 0)
            {
                t.Append("\t\t\t\tBiomeBlacklist\n\t\t\t\t{\n");
                foreach (string b in l.Bare) t.Append("\t\t\t\t\tname = " + b + "\n");
                t.Append("\t\t\t\t}\n");
            }
            t.Append("\t\t\t}\n\t\t}\n");
        }

        public static string Config()
        {
            StringBuilder t = new StringBuilder();
            t.Append("// Generated by texgen from src/texgen/Scatters.cs - edit that file, not this one.\n");
            t.Append("// What Parallax Continued stands on each world with ground. Nothing here loads without Parallax.\n");
            t.Append("ParallaxScatters:NEEDS[ParallaxContinued,Singularity,KopernicusExpansion]\n{\n");
            foreach (Grove g in Groves)
            {
                t.Append("\tBody\n\t{\n\t\tname = PHA_" + g.World + "\n\t\tconfigVersion = 2\n");
                foreach (Layer l in Layers(g)) Scatter(t, g, l);
                t.Append("\t}\n");
            }
            t.Append("}\n");
            return t.ToString();
        }
    }
}
