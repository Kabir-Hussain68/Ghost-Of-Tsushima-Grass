Shader "Custom/GrassBlade"
{
    Properties
    {
        _Color    ("Base Color", Color) = (0.05, 0.2, 0.01, 1)
        _TipColor ("Tip Color",  Color) = (0.5, 0.5, 0.1, 1)
        _TipPower ("Tip Gradient Power", Range(0.5, 8)) = 4
        _NormalBlendStart ("Terrain Normal Blend Start", Float) = 4
        _NormalBlendEnd   ("Terrain Normal Blend End",   Float) = 20
        _Density  ("Grass Density (0..1)", Range(0, 1)) = 1
        _Width    ("Blade Width",  Float) = 0.1
        _Height   ("Blade Height", Float) = 1.5

        [Header(Lighting)]
        _NormalAngle      ("Normal Angle", Range(0, 0.5)) = 0.12
        _BladeLighting    ("Blade Lighting", Range(0, 1)) = 0.35
        _AmbientStrength  ("Ambient Strength", Range(0, 3)) = 0.65
        _AOStrength       ("AO Strength", Range(0, 1)) = 0.35
        _SunTransition    ("Sun Transition", Range(0.01, 0.5)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

        CGINCLUDE

        #include "UnityCG.cginc"
        #include "UnityLightingCommon.cginc"

        struct Blade
        {
            float3 position;
            float height;
            float2 facing;
        };

        StructuredBuffer<Blade> _Blades;
        StructuredBuffer<uint> _ChunkIndices;

        uint _BladesPerChunk;
        float _ShowLOD;
        float _LOD;

        float4 _Color;
        float4 _TipColor;
        float _TipPower;
        float _NormalBlendStart;
        float _NormalBlendEnd;
        float _Density;
        float _Width;
        float _Height;

        float _NormalAngle;
        float _BladeLighting;
        float _AmbientStrength;
        float _AOStrength;
        float _SunTransition;

        sampler2D _WindMap;
        float4 _WindDirection;
        float4 _WindOffset;
        float _WindStrength;
        float _WindWorldSize;

        struct appdata
        {
            float4 vertex : POSITION;
        };

        struct v2f
        {
            float4 pos : SV_POSITION;
            float3 n1 : TEXCOORD2;
            float3 n2 : TEXCOORD3;
            float widthPercent : TEXCOORD4;
            float t : TEXCOORD0;
            float3 worldPos : TEXCOORD1;
        };

        float2 hash22(float2 p)
        {
            p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
            return frac(sin(p) * 43758.5453);
        }

        float easeIn(float x, float power)
        {
            return pow(x, power);
        }

        float easeOut(float x, float power)
        {
            return 1.0 - pow(1.0 - x, power);
        }

        float3 cubicBezier(float3 p0, float3 p1, float3 p2, float3 p3, float t)
        {
            float u = 1.0 - t;
            return u * u * u * p0
                 + 3.0 * u * u * t * p1
                 + 3.0 * u * t * t * p2
                 + t * t * t * p3;
        }

        float3 cubicBezierTangent(float3 p0, float3 p1, float3 p2, float3 p3, float t)
        {
            float u = 1.0 - t;
            return 3.0 * u * u * (p1 - p0)
                 + 6.0 * u * t * (p2 - p1)
                 + 3.0 * t * t * (p3 - p2);
        }

        v2f vert(appdata v, uint instanceID : SV_InstanceID)
        {
            uint chunkIndex = instanceID / _BladesPerChunk;
            uint localIndex = instanceID % _BladesPerChunk;
            uint bladeIndex = _ChunkIndices[chunkIndex] * _BladesPerChunk + localIndex;

            Blade b = _Blades[bladeIndex];

            float t = v.vertex.y;
            float h = _Height * b.height;

            float2 rnd = hash22(b.position.xz);
            float tilt = lerp(0.1, 0.35, rnd.x);
            float bend = lerp(0.0, 0.15, rnd.y);

            float3 up = float3(0, 1, 0);
            float3 forward = float3(b.facing.x, 0, b.facing.y);
            float3 right   = float3(-b.facing.y, 0, b.facing.x);

            float3 p0 = float3(0, 0, 0);
            float3 p1 = up * (h * 0.33);
            float3 p3 = up * (h * cos(tilt)) + forward * (h * sin(tilt));
            float3 p2 = p3 * 0.66 + forward * (h * bend);

            // Sample wind using the blade's world position
            float2 windUV = (b.position.xz - _WindOffset.xy) / max(_WindWorldSize, 0.01);
            float windNoise = saturate(tex2Dlod(_WindMap, float4(windUV, 0, 0)).r);

            float swayVariance = lerp(0.8, 1.0, rnd.x);
            float2 wind = _WindDirection.xy * windNoise * saturate(_WindStrength) * h * swayVariance;

            p2.xz += wind / 3.0;
            p3.xz += wind;

            float3 centre = cubicBezier(p0, p1, p2, p3, t);

            float taper = easeOut(1.0 - t, 2.0);

            // Camera-facing blade width
            float3 cameraRight = UNITY_MATRIX_V[0].xyz;
            float3 offset = cameraRight * (v.vertex.x * _Width * taper);

            float3 worldPos = b.position + centre + offset;

            // Calculate the blade normals
            float3 tangent = normalize(cubicBezierTangent(p0, p1, p2, p3, t) + float3(0, 0.00001, 0));
            float3 normal  = normalize(cross(tangent, right));

            float angle = _NormalAngle * 3.14159265;
            float3 n1 = normalize(normal * cos(angle) - right * sin(angle));
            float3 n2 = normalize(normal * cos(angle) + right * sin(angle));

            v2f o;

            o.pos = UnityWorldToClipPos(worldPos);
            o.n1 = n1;
            o.n2 = n2;
            o.widthPercent = v.vertex.x + 0.5;
            o.t = t;
            o.worldPos = worldPos;
            return o;
        }

        ENDCG

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            float4 frag(v2f i) : SV_Target
            {
                if (_ShowLOD > 0.5)
                {
                    return _LOD < 0.5 ? float4(0, 1, 0, 1) : float4(1, 0.4, 0, 1);
                }

                float3 normal = normalize(lerp(i.n1, i.n2, i.widthPercent));

                // Blend blade normals towards the terrain normal
                float viewDistance = distance(_WorldSpaceCameraPos, i.worldPos);
                float3 terrainNormal = float3(0, 1, 0);
                float normalBlendFactor = smoothstep(_NormalBlendStart, max(_NormalBlendEnd, _NormalBlendStart + 0.001), viewDistance);
                normal = normalize(lerp(normal, terrainNormal, normalBlendFactor) + float3(0, 0.00001, 0));

                // Grass colour gradient
                float3 diffuseColour = lerp(_Color.rgb, _TipColor.rgb, easeIn(i.t, _TipPower));

                // Ambient occlusion
                float aoForDensity = lerp(1.0, 1.0 - _AOStrength, _Density);
                float ao = lerp(aoForDensity, 1.0, easeIn(i.t, 2.0));

                // Sun elevation
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz + float3(0, 0.00001, 0));
                float sunElevation = dot(terrainNormal, lightDir);
                float sunVisibility = smoothstep(-_SunTransition, _SunTransition, sunElevation);

                // Two-sided grass lighting
                float bladeLighting = abs(dot(normal, lightDir));
                float terrainLighting = saturate(sunElevation);

                float ndl = lerp(terrainLighting, bladeLighting, _BladeLighting);
                float diffuse = saturate((ndl + 0.5) / 1.5);

                float3 direct = _LightColor0.rgb * diffuse * sunVisibility;

                // Environmental lighting
                float3 skyLight = max(ShadeSH9(float4(terrainNormal, 1.0)), 0.0);
                float luminance = dot(skyLight, float3(0.2126, 0.7152, 0.0722));

                float3 ambientColour = lerp(luminance.xxx, skyLight, 0.25);
                float ambientVisibility = lerp(0.08, 1.0, smoothstep(-0.3, 0.5, sunElevation));

                float3 ambient = ambientColour * ambientVisibility * ao * _AmbientStrength;

                float4 col = float4(diffuseColour * (direct + ambient), 1);
                return col;
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma target 4.5
            #pragma multi_compile_shadowcaster

            float4 fragDepth(v2f i) : SV_Target
            {
                return 0;
            }
            ENDCG
        }
    }

    Fallback Off
}