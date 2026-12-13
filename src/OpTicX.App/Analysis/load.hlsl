// Busy work for the short GPU load test: a long loop per pixel; "passes" sets how long.
// Build: D3DCompile (d3dcompiler_47.dll, part of Windows), target ps_3_0, entry main -> load.ps
float seed : register(c0);
float passes : register(c1);
sampler2D input : register(s0);
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float3 v = float3(uv * 3.1, seed);
    [loop] for (int i = 0; i < 250; i++)
    {
        if (i >= passes) break;
        [loop] for (int j = 0; j < 100; j++)
            v = sin(v.yzx * 1.7 + float3(0.1, 0.2, 0.3)) * cos(v.zxy * 1.3) + v * 0.5;
    }
    return float4(saturate(abs(v) * float3(0.10, 0.04, 0.18) + float3(0.05, 0.03, 0.09)), 1) * tex2D(input, uv).a;
}
