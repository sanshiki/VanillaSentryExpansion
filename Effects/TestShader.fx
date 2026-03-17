sampler uImage0 : register(s0); // The contents of the screen.
sampler uImage1 : register(s1); // Up to three extra textures you can use for various purposes (for instance as an overlay).
sampler uImage2 : register(s2);
sampler uImage3 : register(s3);
float3 uColor;
float3 uSecondaryColor;
float2 uScreenResolution;
float2 uScreenPosition; // The position of the camera.
float2 uTargetPosition; // The "target" of the shader, what this actually means tends to vary per shader.
float2 uDirection;
float uOpacity;
float uTime;
float uIntensity;
float uProgress;
float2 uImageSize1;
float2 uImageSize2;
float2 uImageSize3;
float2 uImageOffset;
float uSaturation;
float4 uSourceRect; // Doesn't seem to be used, but included for parity.
float2 uZoom;
    
float4 mainImage(float2 uv : TEXCOORD0) : COLOR0
{
    // uv:系数坐标，左上00，右下11
    float4 col = tex2D(uImage0, uv);

    float3 f_3;
    float2 f_2;     // 等同于C#的Vector2
    float1 f_1;

    f_3 = lerp(col.rgb, float3(0.0, 0.0, 0.0), 0.1);

    // 返回：在uv坐标下的纹理rgba
    return float4(1.0, 0.0, 0.0, 1.0);
}

technique Technique1
{
    pass Tentacle
    {
        PixelShader = compile ps_2_0 mainImage();
    }
}