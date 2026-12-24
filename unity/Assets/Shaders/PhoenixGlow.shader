// The light of ground that is hot enough to glow, laid over a world: over its ball as it is seen from far away, and over the ground
// itself near by. What it is given comes from src/plugin/WorldGlow.cs. It only adds light, so it leaves whatever the ground is drawn with
// (the game, Parallax, its deferred kind) as it is.
Shader "PhoenixA/Glow"
{
    Properties
    {
        _MainTex ("How hot the ground is, as the light it gives", 2D) = "black" {}
        _Seams ("The cooled skin close up: where it is torn", 2D) = "gray" {}
    }
    SubShader
    {
        // after the ground, before the air and the clouds over it
        Tags { "Queue" = "Geometry+440" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1
            Fog { Mode Off }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Seams;
            float4 _Glow;               // x how bright, y how much of that is left in full daylight, z 1 on the ground itself and 0 on the ball,
                                        // w how far to lift it off the ground, in metres
            float4 _Sun;                // the way to its star
            float4 _Middle;             // the world's middle
            float4x4 _Turn;             // from the scene's directions to the world's own
            float4 _Here;               // where the camera is on the world, in its own directions, less whole tiles (metres)
            float4 _Tiles;              // x, y, z the sizes of the three tilings in metres, w how bright their picture is on average

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 out_ : TEXCOORD1;        // up, in the scene's directions
                float3 from : TEXCOORD2;        // from the camera, in metres
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 at = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz, up = at - _Middle.xyz;
                at += normalize(up) * _Glow.w;
                o.pos = mul(UNITY_MATRIX_VP, float4(at, 1));
                o.from = at - _WorldSpaceCameraPos;
                // The ground there has the same shape, but worked out another way: far off the two are the same to the last digits, and could
                // pass through each other. So this one counts as a little nearer: 30 cm in a km.
                float4 nearer = mul(UNITY_MATRIX_VP, float4(at - o.from * 3e-4, 1));
                o.pos.z = nearer.z / nearer.w * o.pos.w;
                o.uv = v.texcoord.xy;
                o.out_ = up;
                return o;
            }

            // where on the map a direction is, as the game's PQS.BuildVertexMapCoords has it. The map meets itself at one meridian: of the
            // two ways to count round, the one that does not jump there is taken, or the smallest copy of the map would show as a line.
            float2 place(float3 d)
            {
                float a = atan2(d.x, d.z) * 0.15915494, b = frac(a + 0.5) - 0.5, c = frac(a);
                return float2(fwidth(b) <= fwidth(c) ? b : c, asin(clamp(d.y, -1, 1)) * 0.31830989 + 0.5);
            }

            // how much hotter or cooler than round about the skin is there; from 40 times its size away a tiling is too small to see, and gone
            float seams(float3 p, float3 way, float size, float away)
            {
                float shows = saturate(1 - away / (40 * size));
                p /= size;
                float torn = tex2D(_Seams, p.yz).r * way.x + tex2D(_Seams, p.zx).r * way.y + tex2D(_Seams, p.xy).r * way.z;
                return lerp(1, torn / _Tiles.w, _Glow.z * shows);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 up = normalize(i.out_);
                float3 own = mul((float3x3)_Turn, up);
                float2 uv = _Glow.z > 0.5 ? place(own) : i.uv;
                float3 light = tex2D(_MainTex, uv).rgb;
                float3 p = mul((float3x3)_Turn, i.from) + _Here.xyz, way = pow(abs(own), 6);
                way /= way.x + way.y + way.z;
                // close up the light comes out of the tears in the skin, small ones in great ones: the plates between them are a dull red,
                // and the widest tears yellow, but no more than that
                float away = length(i.from), hot = seams(p, way, _Tiles.x, away) * seams(p, way, _Tiles.y, away) * seams(p, way, _Tiles.z, away);
                hot = pow(max(hot, 1e-3), 1.3);
                hot = 1.5 * hot / (0.5 + hot);
                light *= pow(max(hot, 0.02), float3(0.7, 1.4, 2.2)) * lerp(1, 0.8, _Glow.z * saturate(1 - away / 20000));
                float day = smoothstep(-0.08, 0.30, dot(up, _Sun.xyz));
                return fixed4(light * (_Glow.x * lerp(1, _Glow.y, day)), 0);
            }
            ENDCG
        }
    }
}
