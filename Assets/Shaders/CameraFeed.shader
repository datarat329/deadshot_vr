Shader "DeadShot/CameraFeed"
{
    Properties
    {
        _MainTex ("Camera texture", 2D) = "white" {}
        _Scale ("Crop scale", Vector) = (1,1,0,0)
        _Offset ("Crop offset", Vector) = (0,0,0,0)
        _Rotation ("Video rotation", Float) = 0
        _MirrorY ("Vertical mirror", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _Scale;
            float4 _Offset;
            float _Rotation;
            float _MirrorY;
            fixed4 _Tint;

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // Algunos teléfonos entregan la imagen del sensor invertida.
                if (_MirrorY > 0.5)
                    uv.y = 1.0 - uv.y;

                // videoRotationAngle indica cuánto hay que girar la imagen.
                // Se aplica al revés en las UV para que el cuadro quede derecho.
                float radians = _Rotation * 0.01745329252;
                float c = cos(radians);
                float s = sin(radians);
                float2 centered = uv - 0.5;
                uv = float2(c * centered.x - s * centered.y,
                            s * centered.x + c * centered.y) + 0.5;

                // Recorte para cubrir la pantalla sin deformar.
                uv = uv * _Scale.xy + _Offset.xy;

                return tex2D(_MainTex, saturate(uv)) * _Tint;
            }
            ENDCG
        }
    }
}
