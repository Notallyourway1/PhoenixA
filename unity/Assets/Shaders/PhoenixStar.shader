// One star, drawn on a square facing the camera: its face, the light over its edge and its corona, all worked out
// for every pixel. The square's uv says how far to the side of the star's middle each pixel looks, as a tangent.
// What it is given comes from src/plugin/StarImpostor.cs.
Shader "PhoenixA/Star"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha     // the face covers what is behind it; the glow round it only adds light
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define SPOTS 16

            float4 _Colour;             // the star's colour; w: half the square's size, as a tangent
            float4 _Tint;               // rgb: what its kind does to the face; w: 1 smooth, 2 granules, 3 huge cells
            float4 _Shape;              // x distance in radii, y seconds, z how far the face has turned, w seed
            float4 _Face;               // x limb darkening, y heat, z uneven edge (radii), w how much of the face shows
            float4 _Corona;             // x reach (radii), y streamers, z raggedness, w how much of the corona shows
            float4 _Motion;             // x flow, y turns a second, z twist of the outer edge, w breathing
            float4 _Skins;              // x rays, y wisps, z glow over the edge, w jagged fringe
            float4 _East, _Pole, _Front;    // the star's own axes, in the square's (across, up, away) directions
            float4 _Spot[SPOTS];        // where each spot is on the star (east, pole, front); w its size
            float _SpotCount;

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

            // ---- noise ----
            float hash(float3 c)
            {
                c = frac(c * float3(0.1031, 0.1137, 0.0973));
                c += dot(c, c.yzx + 31.73);
                return frac((c.x + c.y) * c.z);
            }

            float noise(float3 p)
            {
                float3 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x),
                                 lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x),
                                 lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float fbm(float3 p)
            {
                return noise(p) * 0.533 + noise(p * 2.03 + 7.1) * 0.267 + noise(p * 4.11 + 3.7) * 0.133 + noise(p * 8.27 + 1.9) * 0.067;
            }

            // how far to the nearest and the next nearest of a field of wandering points: lanes lie where the two are equal
            float2 cells(float3 p, float time)
            {
                float3 base = floor(p - 0.5);
                float first = 4, second = 4;
                [unroll] for (int z = 0; z < 2; z++)
                [unroll] for (int y = 0; y < 2; y++)
                [unroll] for (int x = 0; x < 2; x++)
                {
                    float3 c = base + float3(x, y, z);
                    float3 h = float3(hash(c), hash(c + 17.13), hash(c + 41.71));
                    // they stay well inside their own cells: only the eight cells round p are searched
                    float3 at = c + 0.5 + 0.28 * sin(time * (0.6 + h) + 6.2831 * h.zxy);
                    float d = dot(p - at, p - at);
                    second = min(second, max(first, d));
                    first = min(first, d);
                }
                return float2(sqrt(first), sqrt(second));
            }

            // 1 for a yellow star and anything cooler, 0 for a white one and anything hotter (by its heat): only the cool
            // ones have reddened lanes and a red fringe on the limb
            float warmth() { return saturate((0.45 - _Face.y) * 40); }

            // ---- the face ----
            // Brightness at a point of the ball, about 1 on average. px: how much of the ball one pixel covers, so that
            // detail too fine to be drawn is left out and cannot sparkle.
            float grain(float3 n, float time, float kind, float px)
            {
                float3 warp = float3(noise(n * 3 + time * 0.03), noise(n * 3 + 5.2 - time * 0.025), noise(n * 3 + 9.7 + time * 0.02)) - 0.5;
                if (kind < 1.5)
                {
                    // blazing and almost even: slow mottling, a fine restless stipple, and a few bright filaments
                    float broad = fbm(n * 4.5 + warp * 1.6 + time * 0.04);
                    float stipple = noise(n * 38 + warp * 9 + time * 0.3);
                    float thread = 1 - abs(2 * noise(n * 11 + warp * 5 - time * 0.1) - 1);
                    float fine = saturate(1.5 - px * 44);
                    return 1.01 + (broad - 0.5) * 0.6 + ((stipple - 0.5) * 0.17 + (thread * thread * thread * thread - 0.25) * 0.09) * fine;
                }
                if (kind < 2.5)
                {
                    // granules: the bright tops of rising gas, parted by narrow dark lanes, gathered in larger patches
                    float3 jitter = float3(noise(n * 60), noise(n * 60 + 4.4), noise(n * 60 + 8.8)) - 0.5;
                    float2 d = cells(n * 30 + warp * 4 + jitter * 0.7, time * 0.8);
                    float lane = smoothstep(0.0, 0.42, d.y - d.x);
                    float top = lerp(0.84, 1.08, lane) + (0.55 - d.x) * 0.16;
                    float clump = fbm(n * 6 + warp * 1.5 + time * 0.015);
                    float patches = noise(n * 2.3 - time * 0.01);
                    return lerp(1, top, saturate(1.7 - px * 56)) + (clump - 0.5) * 0.46 + (patches - 0.5) * 0.14;
                }
                // a few huge cells churning: hot hearts, cool sinking lanes, and a finer froth over both
                float2 big = cells(n * 2.9 + warp * 1.1, time * 0.2);
                float heart = smoothstep(0.0, 0.55, big.y - big.x);
                float fine = noise(n * 34 + warp * 6 - time * 0.19);
                float fineShows = saturate(1.6 - px * 50);
                if (warmth() < 0.5)
                {
                    // a blazing star with the same great cells: they barely show through, as soft swells crossed by
                    // fine streaks. With a cool giant's dark lanes it looked like crumpled foil.
                    float swell = fbm(n * 4.5 + warp * 1.6 + time * 0.04);
                    float mottle = fbm(n * 15 + warp * 4 - time * 0.07);
                    return 0.90 + (heart - 0.5) * 0.12 + (swell - 0.5) * 0.50
                           + ((mottle - 0.5) * 0.36 + (fine - 0.5) * 0.18) * fineShows;
                }
                float froth = fbm(n * 11 + warp * 3 + time * 0.08);
                return lerp(0.68, 1.14, heart) + (froth - 0.5) * 0.82 + (fine - 0.5) * 0.3 * fineShows;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 look = i.look;
                float far = sqrt(1 + dot(look, look)), side = length(look);
                float away = _Shape.x, time = _Shape.y, seed = _Shape.w;
                float impact = away * side / far;       // how many radii from the star's middle this line of sight passes
                float2 out2 = side > 1e-7 ? look / side : float2(1, 0);

                // the edge itself: uneven on swollen stars, and only ever outwards
                float3 limb = float3(out2, 0);
                float3 onLimb = float3(dot(limb, _East.xyz), dot(limb, _Pole.xyz), dot(limb, _Front.xyz));
                float edge = 1 + _Face.z * saturate((noise(onLimb * 3.1 + seed + time * 0.04) - 0.3) * 2.2);
                float soft = max(fwidth(impact), 1e-6);
                if (impact > max(_Corona.x * 1.15 + 0.2, edge + soft)) return 0;      // past the corona: nothing to work out
                // a blazing star's edge melts into its own glare: a crisp one reads as an outline drawn round it
                float cover = saturate((edge - impact) / max(soft, 0.022 * (1 - warmth())) + 0.5);

                float3 pale = lerp(_Colour.rgb, 1, 0.3);
                float3 face = 0;
                if (cover > 0)
                {
                    float b = min(impact / edge, 0.99999);
                    float mu = sqrt(1 - b * b);
                    // from the star's middle to the point seen, written so that nothing cancels from far away
                    float3 perp = float3(look / far, 0);
                    float reach = away / far - edge * mu;
                    float3 n = (perp * reach - float3(0, 0, impact * impact / away + edge * mu / far)) / edge;
                    float3 q = float3(dot(n, _East.xyz), dot(n, _Pole.xyz), dot(n, _Front.xyz));
                    float c = cos(_Shape.z), s = sin(_Shape.z);
                    float3 turned = float3(q.x * c - q.z * s, q.y, q.x * s + q.z * c);

                    float px = soft / max(mu, 0.25);
                    float bright = grain(turned + seed * 0.37, time, _Tint.w, px);
                    // close enough to skim it, finer gas shows inside each patch
                    float near1 = saturate(1.6 - px * 260), near2 = saturate(1.6 - px * 1100);
                    if (near1 > 0)
                    {
                        float3 fine = turned * 120 + seed + float3(0, time * 0.35, 0);
                        float swirl = noise(fine * 0.45);
                        bright += (noise(fine + swirl * 3) - 0.5) * 0.2 * near1;
                        if (near2 > 0) bright += (noise(fine * 4.3 + swirl * 6 - time * 0.6) - 0.5) * 0.12 * near2;
                    }
                    float dim = 0.8 * (1 - mu) + 0.2 * (1 - mu * mu);
                    // towards its edge a cool star turns redder; a hot one stays blue-white, or it wears a tan rim
                    float3 loses = lerp(float3(1.05, 1, 0.92), float3(0.75, 1, 1.25), warmth());
                    // and a hot one darkens less, so that no dull band is left between its face and its glare
                    float3 dark = 1 - min(1, _Face.x * lerp(0.7, 1, warmth()) * loses) * dim;
                    face = lerp(_Colour.rgb, 1, _Face.y * mu) * dark * _Tint.rgb * bright;
                    // cooler gas reddens on a cool star and turns bluer on a hot one; the hottest tops run towards white
                    float3 shadow = lerp(float3(0.82, 0.89, 1), float3(1, 0.84, 0.72), warmth());
                    face *= lerp(shadow, 1, saturate(bright * 1.15 - 0.1));
                    face = lerp(face, pale, saturate((bright - 1.06) * 1.6) * (0.2 + 0.6 * _Face.y) * dark.x);
                    // bright flecks show up towards the edge
                    float fleck = smoothstep(0.62, 0.86, noise(turned * 23 + time * 0.09)) * smoothstep(0.45, 0.75, noise(turned * 6 - time * 0.02));
                    face += pale * fleck * (1 - mu) * 0.34 * saturate(1.6 - px * 40);

                    [loop] for (int k = 0; k < SPOTS; k++)
                    {
                        if (k >= _SpotCount) break;
                        float size = _Spot[k].w;
                        float r = length(q - _Spot[k].xyz) / size;
                        if (r > 1.5) continue;
                        r *= 1 + 0.55 * (noise(q * (2.2 / size) + k * 3.7) - 0.5);
                        float shade = 1 - smoothstep(0.7, 1.12, r), heart = 1 - smoothstep(0.34, 0.56, r);
                        float stroke = 0.75 + 0.5 * noise(q * (9 / size) + k);
                        face *= lerp(1, float3(0.56, 0.40, 0.33), saturate(shade * stroke));
                        face *= lerp(1, float3(0.30, 0.24, 0.22), heart);
                    }
                }

                // ---- the light over the edge, and the corona: added, never covering ----
                float3 light = 0;
                float beyond = impact - edge;
                if (cover > 0)
                {
                    float b = saturate(impact / edge);
                    float b2 = b * b;
                    // the glow leans in over the edge; only faintly on a blazing star, or its ball looks like a glass bubble
                    light = pale * lerp(0.04, 0.16, warmth()) * _Skins.z * b2 * b2 * b2 * b2;
                    light += pale * _Face.y * _Face.y * 0.6 * (1 - b2) * (1 - b2);     // a hot star burns out in the middle
                    light *= cover;      // it goes out with the face: cut off at the edge it left a hard ring
                }
                // the corona starts a little way in from the edge, so that there is no seam or dark ring between them
                if (beyond > -0.07)
                {
                    float over = smoothstep(-0.07, 0.0, beyond);
                    beyond = max(beyond, 0);
                    float lagging = saturate(beyond / max(_Corona.x - 1, 0.1));
                    float angle = atan2(out2.y, out2.x) + 6.2831 * (_Motion.y * time + _Motion.z * lagging);
                    float2 round2 = float2(cos(angle), sin(angle));
                    // long tongues: where one is strong the corona reaches farther
                    float tongue = smoothstep(0.30, 0.70, noise(float3(round2 * (_Corona.y * 0.3), time * 0.07 + seed)));
                    float breathe = 1 + _Motion.w * sin(time * 0.7 + seed);
                    float length2 = max(0.05, (_Corona.x - 1) * breathe * (1 - _Corona.z * 0.8 * (1 - tongue)));
                    float fall = pow(saturate(1 - beyond / length2), 2.0);
                    // fine rays streaming out, and slower clouds among them
                    float warp = noise(float3(round2 * 3, beyond * 1.7 - time * _Motion.x + seed)) - 0.5;
                    float ray = fbm(float3(round2 * 11 + warp * 1.6, beyond * 1.1 - time * _Motion.x * 2.4 + seed));
                    float cloud = fbm(float3(round2 * 4 + warp * 2.5, beyond * 2.1 - time * _Motion.x * 1.5 + 31 + seed));
                    float shine = _Skins.x * (0.35 + 0.65 * tongue) * smoothstep(0.30, 0.74, ray) * 1.5
                                  + _Skins.y * smoothstep(0.42, 0.78, cloud) * 0.9 + 0.08;
                    float3 gas = lerp(_Colour.rgb * _Colour.rgb, _Colour.rgb, exp(-beyond * 1.4));
                    gas = lerp(gas, 1, 0.35 * exp(-beyond * 6));
                    float3 glow = gas * fall * shine * (0.55 + 0.45 * smoothstep(0, 0.06, beyond));

                    glow += pale * _Skins.z * (0.26 * exp(-beyond / 0.045) + 0.135 * exp(-beyond / 0.22) + 0.045 * exp(-beyond / 0.9));
                    // the jagged red fringe of the cooler stars
                    float spike = noise(float3(out2 * 130, time * 0.55 + seed));
                    float tall = 0.008 + 0.05 * spike * spike * spike;
                    glow += float3(1, 0.38, 0.28) * _Skins.w * warmth() * 0.34 * (1 - smoothstep(0.4 * tall, tall, beyond));
                    // over the face only what reaches in from outside; and nothing is left by the time the square ends
                    float share = lerp(over * over * lerp(0.07, 0.18, warmth()), 1, saturate(1 - cover));
                    light += glow * share * (1 - smoothstep(_Corona.x * 0.9, _Corona.x * 1.15 + 0.2, impact));
                }

                // From inside a corona the square cannot be made big enough (it stops about 80 degrees out): the glow
                // fades before it gets there, or its straight edge would show to anyone looking aside.
                light *= 1 - step(5.4, _Colour.w) * smoothstep(2.2, 5.4, side);

                float shows = cover * _Face.w;
                return float4(face * shows + light * _Corona.w, shows);
            }
            ENDCG
        }
    }
    Fallback Off
}
