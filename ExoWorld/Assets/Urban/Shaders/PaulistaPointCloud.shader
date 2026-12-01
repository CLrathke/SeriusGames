Shader "ExoWorld/Paulista Point Cloud"
{
    Properties
    {
        _PointSize ("Tamanho do ponto (m)", Float) = 0.16
        _MinPixel ("Tamanho minimo (px)", Float) = 1.0
        _MaxPixel ("Tamanho maximo (px)", Float) = 18.0
        _Brightness ("Brilho", Float) = 1.0
        _Saturation ("Saturacao", Float) = 1.05
        _FadeDistance ("Distancia de fade (m)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "PointCloudForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PointSize;
                float _MinPixel;
                float _MaxPixel;
                float _Brightness;
                float _Saturation;
                float _FadeDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float3 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 color      : COLOR;
                float  fade       : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;

                float3 centroWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 cameraWS = GetCameraPositionWS();
                float dist = max(0.01f, length(centroWS - cameraWS));

                // Tamanho em metros adaptado para manter o point sprite entre
                // _MinPixel e _MaxPixel, como uma textura fotografica real.
                float projY = max(0.0001f, unity_CameraProjection[1][1]);
                float pixelActual = _PointSize * projY * _ScreenParams.y / (2.0f * dist);
                float pixelDesejado = clamp(pixelActual, _MinPixel, _MaxPixel);
                float tamanhoMundo = pixelDesejado * 2.0f * dist / (projY * _ScreenParams.y);

                // Eixos da camera em world space (linhas da matriz de view).
                float3 right = float3(unity_MatrixV[0][0], unity_MatrixV[1][0], unity_MatrixV[2][0]);
                float3 up    = float3(unity_MatrixV[0][1], unity_MatrixV[1][1], unity_MatrixV[2][1]);

                float2 canto = (v.uv - 0.5f) * tamanhoMundo;
                float3 posWS = centroWS + right * canto.x + up * canto.y;

                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = v.uv;
                o.color = v.color;
                o.fade = _FadeDistance > 0.0f ? saturate(1.0f - dist / _FadeDistance) : 1.0f;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Point sprite circular com borda suave: evita o aspecto quadrado.
                float2 d = (i.uv - 0.5f) * 2.0f;
                float r2 = dot(d, d);
                clip(1.0f - r2);
                float borda = smoothstep(1.0f, 0.72f, r2);

                half3 cor = i.color * _Brightness;
                half lum = dot(cor, half3(0.2126h, 0.7152h, 0.0722h));
                cor = lerp(half3(lum, lum, lum), cor, _Saturation);
                return half4(cor, borda * i.fade);
            }
            ENDHLSL
        }
    }
}
