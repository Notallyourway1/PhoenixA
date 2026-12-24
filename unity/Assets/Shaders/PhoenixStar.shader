// One star, drawn on a square facing the camera: its face, the light over its edge and its corona, all worked out
// for every pixel. The square's uv says how far to the side of the star's middle each pixel looks, as a tangent.
// What it is given comes from src/plugin/StarImpostor.cs. It is painted in two turns, its light and then its face, with the gas
// behind it in between (src/plugin/StarOrder.cs); the passes come at the end.
Shader "PhoenixA/Star"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

            CGINCLUDE
            #include "UnityCG.cginc"

            #define SPOTS 16

            float4 _Colour;             // the star's colour; w: half the square's size, as a tangent
            float4 _Tint;               // rgb: what its kind does to the face; w: 1 smooth, 2 granules, 3 huge cells
            float4 _Shape;              // x distance in radii, y seconds, z how far the face has turned, w seed
            float4 _Face;               // x limb darkening, y heat, z uneven edge (radii), w how much of the face shows
            float4 _Corona;             // x reach (radii), y streamers, z raggedness, w how much of the corona shows
            float4 _Motion;             // x flow, z how far its outer edge lags round, as seen from here (turns), w how far out its breath has it (about 1)
            float4 _Skins;              // x rays, y wisps, z glow over the edge, w jagged fringe
            float4 _East, _Pole, _Front;    // the star's own axes, in the square's (across, up, away) directions
            float4 _Spot[SPOTS];        // where each spot is on the star (east, pole, front); w its size
            float _SpotCount;
            // what makes this star's face its own (GlowStyles.For)
            float4 _Grain;              // x how fine its grain (times its kind's), y lane depth, z blotchiness, w streaming (+ east-west)
            float4 _Marks;              // x sine of its belts' latitude (0 none), y their brightness, z polar caps (+ bright), w colour patches
            float _Shear;               // turns a second the equator gains on the poles
            float4 _Veil;               // gas streaming off it: x how far (radii), y + glowing, - soot, z how fine its clumps, w swells a second
            float4 _Spun;               // x how much wider its belt is than its poles (radii), y how much hotter they are, z slow waves of light, w how
                                        // many times as long its face is exposed (from afar it dazzles; 1 or less: as it is)
            float4 _Pull;               // the way to its close partner, in the square's directions; w how far it is drawn out to it (radii)
            float _Part;                // which turn this is: 0 the whole star at once, 1 the light round it, 2 its face
            float _Behind;              // how many times as far off as the square its far side is, where its rim leaves its depth; 0: it leaves none
            float4 _Other;              // if its light is painted in two goes: x how much of it the other one has, y that again if it is yet to come

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 look : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.look = v.texcoord.xy;
                return o;
            }

            // the same square at the star's far side; all in one point where there is no depth to leave
            v2f behind(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(float4(v.vertex.xyz * (_Part > 1.5 ? _Behind : 0), 1));
                o.look = v.texcoord.xy;
                return o;
            }

            // ---- noise ----
            // A number for each of the eight corners of a box, worked out together: it takes half as long as one by one, and
            // the face asks for some forty boxes at every point. low, high: the four corners at i.z and at i.z + 1, in the
            // order (0,0), (1,0), (0,1), (1,1) of x and y.
            void corners(float3 i, out float4 low, out float4 high)
            {
                float2 x = frac(float2(i.x, i.x + 1) * 0.1031), y = frac(float2(i.y, i.y + 1) * 0.1137), z = frac(float2(i.z, i.z + 1) * 0.0973);
                float4 sum = x.xyxy + y.xxyy, both = x.xyxy * y.xxyy;
                float4 d = sum * (z.x + 31.73) + both + 31.73 * z.x;
                low = frac((sum + 2 * d) * (z.x + d));
                d = sum * (z.y + 31.73) + both + 31.73 * z.y;
                high = frac((sum + 2 * d) * (z.y + d));
            }

            float noise(float3 p)
            {
                float3 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                float4 low, high;
                corners(i, low, high);
                float4 four = lerp(low, high, f.z);
                float2 two = lerp(four.xz, four.yw, f.x);
                return lerp(two.x, two.y, f.y);
            }

            float fbm(float3 p)
            {
                return noise(p) * 0.533 + noise(p * 2.03 + 7.1) * 0.267 + noise(p * 4.11 + 3.7) * 0.133 + noise(p * 8.27 + 1.9) * 0.067;
            }

            // Noise that changes where it is: one pattern melts into the next, at an even pace and as strong all the while (as
            // SkyNoise.Ball). Time added to a place on the star instead makes the whole pattern creep over it.
            float melting(float3 p, float change)
            {
                float which = fmod(floor(change), 64), s, c;
                sincos(frac(change) * 1.5708, s, c);
                return saturate(0.5 + (noise(p + float3(0, 17.3 * which, 0)) - 0.5) * c + (noise(p + float3(0, 17.3 * fmod(which + 1, 64), 0)) - 0.5) * s);
            }

            // the same without its two finest layers, where something else brings grain as fine
            float swell2(float3 p) { return noise(p) * 0.533 + noise(p * 2.03 + 7.1) * 0.267 + 0.1; }

            // how far to the nearest and the next nearest of a field of wandering points (lanes lie where the two are equal),
            // and a number of the nearest one's own, 0..1
            float3 cells(float3 p, float time)
            {
                float3 base = floor(p - 0.5);
                // Nothing farther than 0.72 counts: a point of a cell that is not searched can be as near as that, and it
                // would come into play all at once, along a dead straight line.
                float first = 0.5184, second = 0.5184, own = 0.5;
                float4 a[2], b[2], g[2];
                corners(base, a[0], a[1]);
                corners(base + 17.13, b[0], b[1]);
                corners(base + 41.71, g[0], g[1]);
                [unroll] for (int z = 0; z < 2; z++)
                [unroll] for (int y = 0; y < 2; y++)
                [unroll] for (int x = 0; x < 2; x++)
                {
                    float3 c = base + float3(x, y, z);
                    float3 h = float3(a[z][y * 2 + x], b[z][y * 2 + x], g[z][y * 2 + x]);
                    // they stay well inside their own cells: only the eight cells round p are searched
                    float3 at = c + 0.5 + 0.28 * sin(time * (0.6 + h) + 6.2831 * h.zxy);
                    float d = dot(p - at, p - at);
                    second = min(second, max(first, d));
                    own = d < first ? h.y : own;
                    first = min(first, d);
                }
                return float3(sqrt(first), sqrt(second), own);
            }

            // 1 for a yellow star and anything cooler, 0 for a white one and anything hotter (by its heat): only the cool
            // ones have reddened lanes and a red fringe on the limb
            float warmth() { return saturate((0.45 - _Face.y) * 40); }

            // eased off above a level, never cut off flat: from there it can only gain "room" more
            float eased(float x, float level, float room) { return x > level ? level + room * (1 - exp(-(x - level) / room)) : x; }

            // ---- the face ----
            // Brightness at a point of the ball, about 1 on average (x), and what fine granules add to it (y). px: how much of
            // the ball one pixel covers, so that detail too fine to be drawn is left out and cannot sparkle.
            float2 grain(float3 n, float time, float kind, float px)
            {
                float3 warp = float3(noise(n * 3 + time * 0.03), noise(n * 3 + 5.2 - time * 0.025), noise(n * 3 + 9.7 + time * 0.02)) - 0.5;
                if (kind < 1.5)
                {
                    // white-hot and smooth: broad slow swells, drawn out into soft wisps where they stream past one another
                    float3 stream = n * 4.2 + warp * 1.6;
                    float broad = fbm(stream + time * 0.04);
                    float3 curl = float3(broad, noise(stream * 1.3 + 11.3 - time * 0.03), noise(stream * 0.7 + 3.1)) - 0.5;
                    float wisps = swell2(n * 13 + curl * 3 + time * 0.05);
                    float froth = noise(n * 46 + curl * 5 - time * 0.16) * 0.6 + noise(n * 97 + 3.3 + time * 0.21) * 0.4;
                    return float2(1 + (broad - 0.5) * 0.42 * _Grain.z + (wisps - 0.5) * 0.26 * _Grain.y + (froth - 0.5) * 0.26 * _Grain.y * saturate(1.5 - px * 60), 0);
                }
                if (kind < 2.5)
                {
                    // a sea of fine granules too small to pick out one by one, on slow broad flows, with a bright net
                    // where the flows meet; the lanes only just show, or the face reads as cracked stone
                    // (the points are only nudged: torn about harder, the cells came apart into pale worms)
                    float3 jitter = float3(noise(n * 40), noise(n * 40 + 4.4), noise(n * 40 + 8.8)) - 0.5;
                    float3 d = cells(n * 66 + warp * 5 + jitter * 0.7, time * 0.8);
                    float lane = smoothstep(0.0, 0.50, d.y - d.x);              // dim between them, with no line drawn
                    float inside = smoothstep(0.0, 0.22, d.y - d.x);            // each one's own tone ends in the lane: at a border it would be a cut
                    float clear = 0.55 + 0.60 * smoothstep(0.30, 0.68, noise(n * 5.3 + 2.2 + time * 0.02));      // plainer in some places than in others
                    float seeds = ((lane - 0.46) * 0.13 + (0.46 - d.x) * 0.24 + (d.z - 0.5) * 0.19 * inside) * clear;
                    float3 flow = n * 5 + warp * 2.6;
                    float broad = swell2(flow + time * 0.02);
                    float3 curl = float3(broad, swell2(flow + 11.3 - time * 0.015), noise(flow * 0.7 + 3.1)) - 0.5;
                    float wisps = fbm(n * 13 + curl * 5 + time * 0.03);
                    float strong = lerp(0.70, 1, warmth());         // a white star is even brighter, and more even
                    return float2(lerp(0.98, 1.10, warmth()) + ((broad - 0.5) * 0.50 * _Grain.z + (wisps - 0.5) * 0.24) * strong,
                                  seeds * _Grain.y * saturate(1.7 - px * 84));
                }
                // a few huge cells churning: hot hearts, cool sinking lanes, and a finer froth over both
                float3 torn = float3(noise(n * 7), noise(n * 7 + 4.4), noise(n * 7 + 8.8)) - 0.5;
                float3 big = cells(n * 2.9 + warp * 0.8 + torn * 0.42 * warmth(), time * 0.2);
                float heart = smoothstep(0.0, 0.55, big.y - big.x);
                float fine = noise(n * 34 + warp * 6 - time * 0.19);
                float fineShows = saturate(1.6 - px * 50);
                if (warmth() < 0.5)
                {
                    // a blazing star with the same great cells: they barely show through, as soft swells crossed by
                    // fine streaks. With a cool giant's dark lanes it looked like crumpled foil.
                    float swell = fbm(n * 4.5 + warp * 1.6 + time * 0.04);
                    float mottle = fbm(n * 15 + warp * 4 - time * 0.07);
                    return float2(0.94 + (heart - 0.5) * 0.24 * _Grain.y + (swell - 0.5) * 0.90 * _Grain.z + ((mottle - 0.5) * 0.24 + (fine - 0.5) * 0.08) * fineShows, 0);
                }
                float3 mid = cells(n * 11 + warp * 1.6 + torn * 1.1, time * 0.3);
                float sinks = smoothstep(0.0, 0.75, big.y - big.x), small = smoothstep(0.0, 0.62, mid.y - mid.x);
                float open = smoothstep(0.30, 0.66, noise(n * 3.7 + 6.1 + time * 0.03));       // in places the lanes close
                float froth = swell2(n * 16 + warp * 2 + time * 0.08);
                return float2(1.02 + (sinks - 0.50) * 0.62 * _Grain.y * (0.30 + 0.70 * open) + (small - 0.45) * 0.20 * _Grain.y + (0.46 - mid.x) * 0.24
                              + (froth - 0.5) * 0.46 * lerp(1, _Grain.z, 0.6) + (fine - 0.5) * 0.24 * fineShows, 0);
            }

            // Fine bright grains, clustered, where the magnetic field gathers: 0..1, mostly 0.
            float lace(float3 n, float time, float px)
            {
                float coarse = noise(n * 43 + time * 0.05), fine = noise(n * 101 + 5.3 - time * 0.09);
                float shows = saturate(1.9 - px * 43);
                return smoothstep(0.50, 0.92, coarse * 0.62 + lerp(0.5, fine, saturate(1.8 - px * 101)) * 0.45) * shows;
            }

            // The star's own marks, riding round with its gas: bright patches gathered in its belts, a brighter or darker
            // cap at each pole, and patches a little hotter or cooler. x: brightness to add; y: + hotter, - cooler.
            // The equator gains on the poles, so the patches are sheared by latitude. Sheared for ever they would wind up
            // into streaks, so it is done in two layers half a cycle apart: each is laid out afresh while it is faded out,
            // and the two always add up to one.
            float3 marks(float3 q, float time, float threads)
            {
                float lat2 = q.y * q.y;
                float cap = _Marks.z * 1.6 * smoothstep(0.70, 0.93, abs(q.y));
                float belt = _Marks.x > 0 ? saturate(1.05 * exp(-((abs(q.y) - _Marks.x) * (abs(q.y) - _Marks.x)) / 0.017) - 0.05) : 0;
                bool belted = _Marks.y * belt > 0, patched = _Marks.w > 0.002;
                if (!belted && !patched) return float3(cap, 0, cap);
                float cycle = 0.15 / max(_Shear, 1e-5);         // seconds for the poles to fall 0.15 turn behind
                float plage = 0, warm = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float at = time / cycle + 0.5 * k, t = frac(at), w = 1 - abs(2 * t - 1);
                    float a = -6.2831 * 0.15 * t * lat2, c = cos(a), s = sin(a);
                    float3 p = float3(q.x * c - q.z * s, q.y, q.x * s + q.z * c) * 3.4 + (floor(at) * 3.1 + k * 7.3);
                    [branch] if (belted) plage += w * smoothstep(0.46, 0.72, fbm(p));
                    [branch] if (patched) warm += w * (noise(p * 0.7 + 5.5) - 0.5);
                }
                float kind = 0.45 + 0.55 * warmth();            // hot stars are evener
                return float3(cap + belt * _Marks.y * plage * (0.75 + 2.2 * threads) * kind, warm * _Marks.w * kind, cap);
            }

            // the point of a ball of this radius (radii of the star) that a line of sight meets first, from the ball's
            // middle, in the star's own axes. Written so that nothing cancels from far away.
            float3 onBall(float2 look, float far, float impact, float r)
            {
                float away = _Shape.x, mu = sqrt(max(0, 1 - impact * impact / (r * r)));
                float3 n = (float3(look / far, 0) * (away / far - r * mu) - float3(0, 0, impact * impact / away + r * mu / far)) / r;
                return float3(dot(n, _East.xyz), dot(n, _Pole.xyz), dot(n, _Front.xyz));
            }

            // Gas streaming off it in every direction: shells of clumps one behind another, each swelling outwards from its
            // face as it thins. How much of it this line of sight looks through, 0 .. about 1.
            float veil(float2 look, float far, float impact, float time)
            {
                float sum = 0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float at = time * _Veil.w + k / 3.0, t = frac(at), r = 1 + _Veil.x * t;
                    if (impact < r && r < _Shape.x * 0.92)
                    {
                        float3 n = onBall(look, far, impact, r);
                        float mu = sqrt(1 - impact * impact / (r * r)), soot = step(_Veil.y, 0);
                        float clump = smoothstep(lerp(0.38, 0.47, soot), 0.72, fbm(n * _Veil.z + floor(at) * 5.3 + k * 9.1 + _Shape.w));
                        // near a shell's edge one looks through many clumps at once and they even out: a single one, drawn out
                        // there into an arc, passed for a second edge. And each shell fades at its own, or it would be a ring.
                        clump = lerp(lerp(0.34, 0.15, soot), clump, smoothstep(0.12, 0.75, mu));
                        // (and it fades before it reaches the camera: cut off there, the whole face changed at once)
                        sum += sin(3.1416 * t) * (1 - 0.45 * t) * smoothstep(0, 0.55, mu) * clump * smoothstep(0, 0.12, _Shape.x * 0.92 - r);
                    }
                }
                return sum;
            }

            // A blazing star is never grey: what is cooler on it is deeper in its colour and hardly darker.
            // heat: 0 its coolest gas .. 1 white-hot
            float3 blaze(float heat)
            {
                heat = max(eased(heat, 0.7, 0.3), 0);
                // (the paler a blue star, the more of its little colour this takes: a nearly white one had none to show)
                float least = min(_Colour.r, min(_Colour.g, _Colour.b));
                float3 deep = pow(max(_Colour.rgb, 0.05), lerp(clamp(-0.5 / log(clamp(least, 0.05, 0.95)), 2.3, 5), 3.6, warmth())) * _Tint.rgb;
                float3 body = _Colour.rgb * lerp(1, _Colour.rgb, 0.6 * warmth());
                float3 c = heat < 0.5 ? lerp(deep, body, saturate(heat * 2)) : lerp(body, lerp(1, float3(1, 0.97, 0.86), warmth()), saturate(heat * 2 - 1));
                return c * lerp(0.91, 1, saturate(heat * 1.6));
            }

            // Slow waves of light running round a pulsing star: three crests round its waist, and a nod from pole to pole
            float waves(float3 q, float time)
            {
                float a = time * 0.31, three = (q.x * q.x * q.x - 3 * q.x * q.z * q.z) * cos(a) - (3 * q.x * q.x * q.z - q.z * q.z * q.z) * sin(a);
                return three * (0.45 + 1.3 * q.y) + 0.5 * (5 * q.y * q.y * q.y - 3 * q.y) * cos(time * 0.19);
            }

            // a direction in the square's (across, up, away) as one on the star, which turns with its face
            float3 onStar(float3 v)
            {
                float3 q = float3(dot(v, _East.xyz), dot(v, _Pole.xyz), dot(v, _Front.xyz));
                float c = cos(_Shape.z), s = sin(_Shape.z);
                return float3(q.x * c - q.z * s, q.y, q.x * s + q.z * c);
            }

            // How much of the star's face there is where a line of sight passes its middle at "impact" radii: 1 all of it .. 0 none.
            // out2: which way out that is; soft: how much of a radius a pixel covers. edge: where the face ends; skin: where the light
            // round it begins; blown: how much of the gas that streams off it is in the way.
            float covering(float2 look, float impact, float2 out2, float soft, out float edge, out float skin, out float blown)
            {
                float away = _Shape.x, time = _Shape.y, seed = _Shape.w;
                // the edge itself: uneven on swollen stars, and only ever outwards
                float3 limb = float3(out2, 0);
                float3 onLimb = float3(dot(limb, _East.xyz), dot(limb, _Pole.xyz), dot(limb, _Front.xyz));
                // (in the middle of the face no direction is the way to the edge: what depends on it fades out towards there,
                // or the face is drawn together to a point under the camera)
                float inward = min(1, impact * impact);
                edge = 1 + _Spun.x * lerp(0.5, 1 - onLimb.y * onLimb.y, inward);
                // drawn out of round by a star close by (StarBuild.Drawn)
                float toward = dot(limb, _Pull.xyz), near = max(toward, 0);
                edge += _Pull.w * (0.30 * toward * toward + 0.22 * near * near * near + 0.48 * pow(near, 14)) * inward;
                if (_Face.z > 0)
                {
                    // great bulges with smaller ones on them: all of one size they make a polygon with rounded corners
                    float bulge = noise(onLimb * 1.3 + seed + time * 0.025) * 0.55 + noise(onLimb * 3.1 + seed * 1.7 - time * 0.03) * 0.31
                                  + noise(onLimb * 7.9 + seed + 5.3 + time * 0.05) * 0.14;
                    edge += _Face.z * lerp(0.5, saturate(bulge * 1.5 - 0.25), inward);
                }
                // Skimming it, its edge has to stay in sight, inside the square, which ends 80 degrees aside: or the face ended
                // there, dead straight. So nothing of it reaches out farther than this.
                float most = max(1, 0.975 * away);
                edge = min(edge, lerp(1, most, 0.5));
                // a blazing star's edge melts into its own glare, and a giant's thin outer gas has none to speak of: a crisp one
                // reads as an outline drawn round it
                float melt = max(soft, min(most - edge, lerp(0.022, lerp(0.005, 0.020, step(2.5, _Tint.w)), warmth())));
                float cover = saturate((edge - impact) / melt + 1);
                skin = edge;
                blown = _Veil.y != 0 && impact < 1 + _Veil.x ? veil(look, sqrt(1 + dot(look, look)), impact, time) * abs(_Veil.y) : 0;
                if (_Veil.y > 0)
                {
                    // Seen through its own thick wind it has no edge at all: its face thins away over a fifth of a radius.
                    // That starts where the ball ends and not before, or the game's own plain ball behind it shows through.
                    float thick = max(soft, min(0.21 * min(1, _Veil.y), (most - edge) / 1.48));
                    edge += thick;
                    cover = smoothstep(0, 1, saturate((edge + 0.48 * thick * blown - impact) / thick));
                }
                return cover;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 look = i.look;
                float far = sqrt(1 + dot(look, look)), side = length(look);
                float away = _Shape.x, time = _Shape.y, seed = _Shape.w;
                float impact = away * side / far;       // how many radii from the star's middle this line of sight passes
                float2 out2 = side > 1e-7 ? look / side : float2(1, 0);
                float soft = max(fwidth(impact), 1e-6), giant = step(2.5, _Tint.w), edge, skin, blown;
                float cover = covering(look, impact, out2, soft, edge, skin, blown), shows = cover * _Face.w;
                if (cover <= 0 && impact > _Corona.x * 1.15 + 0.2) return 0;        // past the corona: nothing to work out
                // each turn leaves out what only the other one paints
                if (_Part > 1.5 ? shows <= 0 : _Part > 0.5 && shows >= 1) return 0;

                float3 pale = lerp(_Colour.rgb, 1, 0.3);
                float3 face = 0;
                float hot = 1 - warmth(), gold = 0, mid2 = saturate(1 - impact * impact / (edge * edge));
                if (cover > 0 && _Face.w > 0)
                {
                    float b = min(impact / edge, 0.99999);
                    float mu = sqrt(1 - b * b);
                    // from the star's middle to the point seen, written so that nothing cancels from far away
                    float3 perp = float3(look / far, 0);
                    float reach = away / far - edge * mu;
                    float3 n = (perp * reach - float3(0, 0, impact * impact / away + edge * mu / far)) / edge;
                    float3 q = float3(dot(n, _East.xyz), dot(n, _Pole.xyz), dot(n, _Front.xyz));
                    float3 turned = onStar(n);

                    // how much of the ball a pixel covers: near to, the face is far closer than its middle, and shows finer things
                    float px = soft * saturate(reach * far / away) / max(mu, 0.25);
                    // its own grain: finer or coarser than its kind's, and drawn out east and west or north and south
                    float3 own = turned * float3(_Grain.x, _Grain.x * (1 + _Grain.w), _Grain.x);
                    // "slow" is its broad light and shade, "quick" what is fine: granules, and the bright net in its belts.
                    // Granules are lost where a star is much lighter than the rest of it: light patches, polar caps and the
                    // middle of its face were flat as fog. So the slow part is eased off, and they are laid on after that.
                    float2 slowQuick = grain(own + seed * 0.37, time, _Tint.w, px * _Grain.x);
                    float threads = lace(turned, time, px);
                    float3 marked = marks(turned, time, threads);
                    bool grained = _Tint.w > 1.5 && _Tint.w < 2.5;
                    float slow = slowQuick.x + marked.z, quick = slowQuick.y + marked.x - marked.z;
                    if (grained && hot < 0.5) slow = eased(slow, 1.05, 0.13);
                    // close enough to skim it, finer gas shows inside each patch
                    float near1 = saturate(1.6 - px * 260), near2 = saturate(1.6 - px * 1100);
                    if (near1 > 0)
                    {
                        // (it is stirred only a little: stirred hard, it curls into scratches)
                        float3 fine = turned * 120 + seed + float3(0, time * 0.35, 0);
                        float swirl = noise(fine * 0.45);
                        quick += (noise(fine + swirl) * 0.6 + noise(fine * 2.1 - swirl * 1.3 + 4.7) * 0.4 - 0.5) * 0.20 * near1;
                        [branch] if (near2 > 0)
                            quick += (noise(fine * 4.3 + swirl * 2 - time * 0.6) * 0.6 + noise(fine * 9.7 - swirl * 3 + time * 0.9) * 0.4 - 0.5) * 0.22 * near2;
                    }
                    float bright = slow + quick;
                    float dim = 0.8 * (1 - mu) + 0.2 * (1 - mu * mu);
                    // towards its edge a cool star turns redder; a hot one stays blue-white, or it wears a tan rim
                    float3 loses = lerp(float3(1.05, 1, 0.92), float3(0.75, 1, 1.25), warmth());
                    // and a hot one darkens less, so that no dull band is left between its face and its glare
                    float3 dark = 1 - min(1, _Face.x * lerp(0.7, 1, warmth()) * loses) * dim;
                    float full = max(0.12, 1 - min(_Colour.r, min(_Colour.g, _Colour.b)) / max(_Colour.r, max(_Colour.g, _Colour.b)));
                    face = lerp(_Colour.rgb, 1, _Face.y * mu) * dark * _Tint.rgb * pow(max(bright, 0.02), saturate(0.25 + full));
                    // cooler gas reddens on a cool star and turns bluer on a hot one; the hottest tops run towards white
                    float cool = saturate(1.25 - bright);
                    face *= pow(max(_Colour.rgb, 0.05), cool * (_Tint.w > 1.5 && _Tint.w < 2.5 ? clamp(1.4 / full, 2.2, 7) : 0.7));
                    face = lerp(face, pale, saturate((bright - 1.06) * 1.6) * (0.2 + 0.6 * _Face.y) * dark.x);
                    // a yellow star is gold and never tan: like a hot one, its cooler gas is deeper in colour and hardly darker
                    gold = warmth() * saturate((0.5 - full) * 6) * step(_Tint.w, 2.5);
                    if (gold > 0)
                    {
                        float heat = eased(lerp(0.14, 0.52 + 0.40 * _Face.y, mu) + (slow - 1) * 1.05, 0.66, 0.12);
                        face = lerp(face, blaze(heat + quick * 1.05), gold);
                    }
                    // its patches a little hotter (whiter) or cooler (deeper in its own colour, and dimmer)
                    float3 base = max(_Colour.rgb, 0.05);
                    face *= marked.y > 0 ? lerp(1, pale / base, saturate(marked.y * 3)) : pow(base, saturate(-marked.y * 3));
                    if (hot > 0.5)
                    {
                        float plain = step(_Tint.w, 1.5);
                        // (seen through its own wind it has no cool rim either: a ring of deeper colour made a second edge)
                        // The paler its colour, the further its middle stands under white-hot, and the more its gas may do: with
                        // no room left above it, all of that was lost in white. (A deep blue one shows it with less, or it turns
                        // to marble; and one wrapped in its own wind has the wind to show.)
                        float room = _Veil.y > 0 ? 0 : saturate(0.28 / full), cream = saturate((_Colour.r - _Colour.b) * 10);
                        float rim = lerp(0.34 + 0.06 * plain, 0.30 + 0.05 * plain, room), middle = lerp(0.74 + 0.08 * plain + 0.30 * _Face.y, 0.66 + 0.04 * plain + 0.18 * _Face.y, room);
                        // (the palest of all, a white dwarf, is all but white at half that heat)
                        middle -= 0.16 * room * saturate((min(_Colour.r, min(_Colour.g, _Colour.b)) - 0.87) * 20);
                        float stands = lerp(rim + 0.16 * saturate(_Veil.y * 1.5), middle, mu), moves = lerp(0.95 - 0.25 * plain, 1.35, room);
                        // Its poles are hotter, and may have a lighter cap, by as much as there is room for under white-hot:
                        // seen from above one, the whole face was white.
                        float poles = _Spun.y * (q.y * q.y - 0.20) + marked.z * moves;
                        if (poles > 0) poles *= saturate((0.90 - stands) * 2);
                        float heat = stands + (slow - 1 - marked.z) * moves + marked.y * 0.5 + poles + _Spun.z * waves(turned, time);
                        // the farther out it is drawn the cooler it is there
                        heat -= min(0.34, 1.2 * _Pull.w) * pow(saturate(dot(n, _Pull.xyz)), 3);
                        if (_Veil.y > 0) heat += (blown - 0.45) * 0.55;
                        if (grained) heat = eased(heat, lerp(0.66, 0.60, cream), 0.11);
                        face = blaze(heat + quick * moves);
                        // from a cream star's own colour to white is so short a way that its granules did not show: the lanes
                        // between them take on more of its colour (a blue one's are deep enough as they are)
                        if (grained) face *= pow(max(_Colour.rgb, 0.05), max(-quick, 0) * lerp(2, 8, cream));
                    }
                    // the same grains show up towards the edge, in loose patches, as faculae do
                    float grains = threads * (1 - mu) * saturate(mu * 4) * 0.62 * warmth();
                    [branch] if (grains > 0.001)
                        face += (_Tint.w > 2.5 ? _Colour.rgb * 0.45 : pale) * grains * smoothstep(0.46, 0.74, swell2(turned * 4.3 + seed * 0.7 - time * 0.01));

                    [loop] for (int k = 0; k < SPOTS; k++)
                    {
                        if (k >= _SpotCount) break;
                        float size = _Spot[k].w;
                        float3 at = _Spot[k].xyz, d = q - at;
                        float r = length(d) / size;
                        if (r > 1.6) continue;
                        float3 e1 = normalize(cross(float3(0.02, 1, 0.01), at)), e2 = cross(at, e1);
                        float2 ray = float2(dot(d, e1), dot(d, e2)) / max(r * size, 1e-5);
                        float shape = noise(float3(ray * 1.5, k * 3.7)) - 0.5 + 0.5 * (noise(float3(ray * 4.0, k * 5.1 + 9)) - 0.5);
                        float thread = noise(float3(ray * 23, r * 2.0 + k * 7.3 - time * 0.03)) * 0.55 + noise(float3(ray * 57, r * 3.5 + k)) * 0.45;
                        float rough = r * (1 + 0.42 * shape), seen = saturate(1.6 - px * 12 / size);
                        float skirt = 1 - smoothstep(0.86, 1.14, rough + 0.10 * (thread - 0.5) * seen);
                        float heart = 1 - smoothstep(0.34, 0.54, rough + 0.06 * (thread - 0.5) * seen);
                        float3 skirted = lerp(float3(0.46, 0.34, 0.28), float3(0.86, 0.70, 0.60), saturate(0.5 + 1.7 * (thread - 0.5) * seen));
                        face *= lerp(1, skirted, skirt);
                        face *= lerp(1, float3(0.24, 0.18, 0.16), heart);
                    }
                }

                // a cooler star is a ball: brighter in the middle than at its edge; and whatever is brighter than bright
                // eases off instead of being cut off flat, so that its grain still shows there
                if (hot < 0.5 && gold < 0.99)
                {
                    face *= 0.97 + 0.26 * mid2;
                    float peak = max(face.r, max(face.g, face.b));
                    face *= peak > 0.80 ? (0.80 + 0.26 * (1 - exp(-(peak - 0.80) / 0.45))) / peak : 1;
                }

                // ---- the light over the edge, and the corona ----
                float3 light = 0;
                float beyond = impact - skin;
                if (cover > 0)
                {
                    float b = saturate(impact / edge);
                    float b2 = b * b;
                    // the glow leans in over the edge; only faintly on a blazing star or a dark-rimmed giant, or its ball looks
                    // like a glass bubble
                    light = pale * lerp(0.04, 0.16, warmth() * (1 - giant)) * _Skins.z * b2 * b2 * b2 * b2;
                    light *= cover;      // it goes out with the face: cut off at the edge it left a hard ring
                }
                // the corona starts a little way in from the edge, so that there is no seam or dark ring between them
                if (beyond > -0.07)
                {
                    float over = smoothstep(-0.07, 0.0, beyond);
                    beyond = max(beyond, 0);
                    float lagging = saturate(beyond / max(_Corona.x - 1, 0.1));
                    float angle = atan2(out2.y, out2.x) + 6.2831 * _Motion.z * lagging;
                    float2 round2 = float2(cos(angle), sin(angle));
                    // Every tongue stands over a place on the star, and goes round with it. Laid out by the angle on the screen alone,
                    // the whole corona followed the camera about while the face turned under it. The finest rays do keep to the screen,
                    // and change into others as the camera goes round the star: on the ball they would flicker by in a moment.
                    float low = 1 / max(away, 1.0001), wide = sqrt(1 - low * low);
                    float3 stands = onStar(float3(round2 * wide, -low)), view = float3(_East.z, _Pole.z, _Front.z) * 1.5;
                    // A magnetar's reaches so far that what flows out in it has to be drawn out too, or it is all short dashes; and its
                    // rays are finer, or so far out they are as broad as the slats of a fan.
                    float drawn = beyond * min(1, 4 / max(_Corona.x - 1, 0.1)), vast = saturate((_Corona.x - 10) / 40);
                    // long tongues: where one is strong the corona reaches farther
                    float tongue = smoothstep(0.30, 0.70, melting(stands * (_Corona.y * 0.3) + float3(seed, 0, seed * 1.7), time * 0.07));
                    float length2 = max(0.05, (_Corona.x - 1) * _Motion.w * (1 - _Corona.z * 0.8 * (1 - tongue)));
                    float fall = pow(saturate(1 - beyond / length2), lerp(2, 5, vast));
                    // fine rays streaming out, and slower clouds among them
                    float warp = noise(float3(round2 * 3, drawn * 1.7 - time * _Motion.x + seed) + view) - 0.5;
                    float ray = fbm(float3(round2 * lerp(11, 30, vast) + warp * 1.6, drawn * 1.1 - time * _Motion.x * 2.4 + seed) + view);
                    float cloud = fbm(float3(round2 * lerp(4, 11, vast) + warp * 2.5, drawn * 2.1 - time * _Motion.x * 1.5 + 31 + seed) + view);
                    float shine = _Skins.x * (0.35 + 0.65 * tongue) * smoothstep(0.30, 0.74, ray) * 1.5
                                  + _Skins.y * smoothstep(0.42, 0.78, cloud) * 0.9 + 0.08;
                    float fold = melting(stands * 2.4 + float3(4.3, seed, 0), time * 0.05);
                    float lift = drawn / (drawn + 0.9);
                    float bend = lift * (0.75 * (fold - 0.5) + 0.13 * sin(drawn * 2.6 - time * (0.25 + _Motion.x) + seed + fold * 4));
                    float2 folded = float2(round2.x * cos(bend) - round2.y * sin(bend), round2.x * sin(bend) + round2.y * cos(bend));
                    float hang = smoothstep(0.42, 0.74, melting(onStar(float3(folded * wide, -low)) * lerp(5.2, 13, vast) + float3(0, drawn * 0.25, seed * 1.7), time * 0.045));
                    float pleat = 0.45 + 0.55 * (1 - 0.6 * lift) * smoothstep(0.25, 0.80, noise(float3(folded * 34, drawn * 0.6 - time * _Motion.x * 1.2 + seed) + view) * 0.62
                                                                        + noise(float3(folded * 79, drawn * 0.9 - time * _Motion.x * 1.7) + view) * 0.38);
                    float up1 = beyond / max(0.05, (_Corona.x - 1) * (0.55 + 0.75 * fold));
                    float curtain = hang * pleat * (0.5 + 0.5 * smoothstep(0, 0.10, up1)) * exp(-up1 * 2.9) * (1 - smoothstep(0.65, 1.1, up1)) * (1 - 0.4 * vast);
                    float3 gas = lerp(_Colour.rgb * _Colour.rgb, _Colour.rgb, exp(-beyond * 1.4));
                    gas = lerp(gas, 1, 0.35 * exp(-beyond * 6));
                    float crisp = warmth() * lerp(1, 0.35, giant);          // a giant's edge is dim: its glow may start brighter beside it
                    // (dimmer by half at their foot, the rays and the curtains left a dark ring between the star and the brightest of its light)
                    float3 glow = gas * fall * shine * lerp(lerp(0.80, 0.90, crisp), 1, smoothstep(0, 0.06, beyond));

                    float3 crest = _Colour.rgb * _Colour.rgb * float3(1.0, 0.62, 1.05);
                    glow += lerp(lerp(_Colour.rgb, 1, 0.25), crest, smoothstep(0.05, 0.7, up1)) * curtain * 0.95 * (0.35 + _Skins.x + 0.4 * _Skins.y);
                    // no brighter where it begins than the edge it stands on, or a thin hard line is seen round a cool star
                    glow += pale * _Skins.z * (lerp(0.30, 0.04, crisp) * exp(-beyond / 0.045) + lerp(0.30, 0.22, crisp) * exp(-beyond / 0.20) + 0.13 * exp(-beyond / 0.75) + 0.16 * vast * exp(-beyond / 4));
                    // through the thinning face of one that streams away it starts no brighter than that face, or a white ring is seen
                    glow *= 1 - 0.42 * saturate(_Veil.y * 1.5) * exp(-beyond / 0.13);
                    // Where it is brightest it eases off, or there its rays burnt out into flat white blobs.
                    float top = max(glow.r, max(glow.g, glow.b)), tame = eased(top, 0.62, 0.38);
                    glow = lerp(glow * (tame / max(top, 1e-4)), tame, 0.6 * saturate((top - 0.75) / 1.1));
                    // The face's own light goes over into it: with nothing there a dark ring lay round every star but the bluest. It
                    // fills up to the brightness of the edge and no further (a rounded maximum): the corona of a cool star is as bright
                    // as its edge, and the two added up drew a thin pale line round it.
                    float3 rim = lerp(_Colour.rgb * 0.8, _Colour.rgb * _Tint.rgb * (1 - 0.5 * min(1, _Face.x * float3(0.75, 1, 1.25))), warmth());
                    float3 fill = rim * 0.9 * exp(-beyond / 0.05) * min(1, _Tint.w), soften = fill * 0.3, close = max(0, soften - abs(fill - glow));
                    glow = max(glow, fill) + close * close / (4 * soften + 1e-5);
                    // the jagged red fringe of the cooler stars: fine hairs that stand in front of the corona (added to it they drew that line too)
                    float spike = noise(float3(out2 * 170, time * 0.55 + seed)), hair = noise(float3(out2 * 430 + beyond * 60, time * 0.8 + seed));
                    float tall = 0.006 + 0.022 * spike * spike;
                    glow = lerp(glow, lerp(_Colour.rgb, float3(1, 0.38, 0.28), 0.6) * (0.45 + 0.9 * hair), saturate(_Skins.w * warmth() * 0.5) * exp(-beyond / tall));
                    // over the face only what reaches in from outside; and nothing is left by the time the square ends. Round a ball
                    // that something else draws there is no edge that melts away: the light starts at it, and leans in over it.
                    float share = _Face.w > 0 ? lerp(over * over * lerp(0.07, 0.18, warmth() * (1 - giant)), 1, saturate(1 - cover)) : over * over;
                    light += glow * share * (1 - smoothstep(_Corona.x * 0.9, _Corona.x * 1.15 + 0.2, impact));
                }

                // From inside a corona the square cannot be made big enough (it stops about 80 degrees out): the glow
                // fades before it gets there, or its straight edge would show to anyone looking aside.
                light *= 1 - step(5.4, _Colour.w) * smoothstep(2.2, 5.4, side);

                // what streams off it: soot dims all behind it, hot gas glows
                if (_Veil.y < 0)
                {
                    float soot = saturate(blown);
                    face *= lerp(1, float3(0.30, 0.13, 0.08), soot);
                    light *= 1 - 0.75 * soot;
                }
                else if (_Veil.y > 0) light += lerp(_Colour.rgb, 1, 0.25) * blown * 0.40 * (1 - cover) * smoothstep(1 + _Veil.x, 1.0, impact);

                // From afar its own light burns its face out, little by little: by way of orange and gold to white-hot, and all that is on it
                // drowns. (Mixed with white instead, a red one came by way of pink.)
                [branch] if (_Spun.w > 1) face = max(face, 1 - pow(saturate(1 - face), _Spun.w));

                // Its light hides what is behind it as much as it shines. Only added, it burnt out any star seen through it:
                // a face is bright already.
                light *= _Corona.w;
                float dims = saturate(max(light.r, max(light.g, light.b)));
                // (its face brings its own share of the light with it: painted over the light, it covers that too)
                if (_Part > 1.5) return float4((face + light) * shows, shows);
                // (what comes later dims this too: so much more there is of it now that both together are the same light as in one go)
                if (_Part > 0.5) return float4(light, dims) * (1 - _Other.x) / (1 - _Other.y * dims);
                return float4(face * shows + light, shows + (1 - shows) * dims);
            }

            // The rim in the depth: the star's face, wherever next to nothing is seen through it.
            float4 hides(v2f i) : SV_Target
            {
                float2 look = i.look;
                float side = length(look), impact = _Shape.x * side / sqrt(1 + side * side), edge, skin, blown;
                float cover = covering(look, impact, side > 1e-7 ? look / side : float2(1, 0), max(fwidth(impact), 1e-6), edge, skin, blown);
                clip(cover * _Face.w - 0.9);
                return 0;
            }
            ENDCG

        // The colour comes first: what is painted for the lenses is this pass alone.
        Pass
        {
            Blend One OneMinusSrcAlpha     // the face covers what is behind it; the glow round it only adds light
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            ENDCG
        }

        // Others hide what is behind a star by the depth on the screen. The game's ball has its own there; this is the rest of the face.
        Pass
        {
            ColorMask 0
            ZWrite On
            Cull Off

            CGPROGRAM
            #pragma vertex behind
            #pragma fragment hides
            #pragma target 3.0
            ENDCG
        }

        // The same for the picture of all depths, which the game takes with the passes that are there to cast shadows (it casts none).
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            ZWrite On
            Cull Off

            CGPROGRAM
            #pragma vertex behind
            #pragma fragment hides
            #pragma target 3.0
            ENDCG
        }
    }
    Fallback Off
}
