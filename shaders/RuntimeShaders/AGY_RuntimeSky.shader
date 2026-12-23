Shader "AGY/RuntimeSky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off ZTest LEqual

        Pass
        {
            Name "AGYRuntimeSky"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ AGY_WX
            #pragma only_renderers d3d11
            #pragma target 4.5
            #include "AGY_RuntimeCommon.hlsl"

            struct v2f
            {
                float4 pos : SV_Position;
                float3 dir : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 v = vertex.xyz;
                float c = _AGY_SkyRot1.w, s = _AGY_SkyRot2.w;
                float3 rv = float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
                float3 wp = mul(unity_ObjectToWorld, float4(rv, 1.0)).xyz;
                o.dir = wp - _WorldSpaceCameraPos;
                o.pos = mul(unity_MatrixVP, float4(wp, 1.0));
                o.pos.z = 0.0; // reversed-Z far plane
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                g_AGY_SkyPx = clamp(0.5 * (length(ddx(dir)) + length(ddy(dir))), 0.0003, 0.004);
                float3 col = AGY_EvaluateSky(dir, i.pos.xy, true);
                col += (AGY_IGN(i.pos.xy + 13.0) - 0.5) * 0.005 * (AGY_Luma(col) + 0.04);
                return float4(max(col, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
