// A fixed mix of texture reads and math drawn over the whole target. No includes, so it compiles in any render pipeline.
Shader "Hidden/ThakaGraphics/GpuTest"
{
    Properties
    {
        _Noise ("Noise", 2D) = "white" {}
    }
    SubShader
    {
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            // Blending makes every pass count; tiled GPUs would otherwise skip pixels a later pass covers.
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            sampler2D _Noise;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // One triangle that covers the whole screen, made from the vertex index alone.
            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                float2 uv = float2((id << 1) & 2, id & 2);
                output.position = float4(uv * 2.0 - 1.0, 0.0, 1.0);
                output.uv = uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float4 sum = 0;
                [loop]
                for (int i = 0; i < 24; i++)
                {
                    float4 texel = tex2Dlod(_Noise, float4(uv, 0.0, 0.0));
                    uv = frac(uv * 1.7 + texel.xy * 0.3 + 0.013);
                    sum += sin(texel * 6.2831 + i) * exp2(-texel.w);
                }
                return abs(sum) * 0.0001;
            }
            ENDHLSL
        }
    }
}
