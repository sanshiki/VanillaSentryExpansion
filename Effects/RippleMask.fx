sampler2D MainTex : register(s0);
sampler2D MaskTex : register(s1);

float scale;        // 控制扩散
float alphaMul;     // 全局透明度
float4 baseColor;

float4 PixelShaderFunction(float2 uv : TEXCOORD0) : COLOR
{
    float2 center = float2(0.5, 0.5);

    // 扩散：UV缩放
    float2 scaledUV = (uv - center) / scale + center;

    float4 mainColor = tex2D(MainTex, uv);
    // float4 baseColor = float4(99, 74, 187, 255) / 255;
    mainColor *= baseColor;

    if (scaledUV.x < 0 || scaledUV.x > 1 ||
    scaledUV.y < 0.5 || scaledUV.y > 1)
    {
        return float4(0, 0, 0, 0);
    }

    float dist_factor = 1-distance(uv, center);

    // 读取遮罩（黑白）
    float mask = tex2D(MaskTex, scaledUV).r;

    // 应用遮罩
    mainColor.a *= mask * alphaMul * dist_factor;

    return mainColor;
}

technique RippleMask
{
    pass P0
    {
        PixelShader = compile ps_2_0 PixelShaderFunction();
    }
}