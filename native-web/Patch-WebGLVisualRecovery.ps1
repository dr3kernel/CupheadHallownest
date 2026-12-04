<#
.SYNOPSIS
    Reproducible WebGL2/GLES3 surgical visual recovery patcher (V01-V07) for Hollow Knight WebGL.
    Replaces AssetRipper dummy shaders OR Pass 5 generic shaders with clean-room WebGL2 CGPROGRAM
    shaders that preserve exact Shader names, Properties blocks, pass-index contracts, and .meta GUIDs.
    Safe to run repeatedly (idempotent) on any isolated Unity project copy.

    Honest approximations (explicitly non-equivalent to desktop GrabPass/RT shaders):
    - UI/Blur/UIBlur: transparent tinted UI plane (no WebGL2 GrabPass backdrop blur).
    - Custom/Heat Effect: transparent normal-driven shimmer (no WebGL2 GrabPass screen distortion; zero opaque quads).
    - Realtime Reflections/Planar Reflection: samples _ReflectionTex if populated, otherwise transparent tinted surface.
#>
param(
    [Parameter(Mandatory = $true)][string]$ProjectRoot,
    [switch]$WhatIf
)

$ErrorActionPreference = "Stop"

# --- V01/V06: TextMeshPro SDF (Alpha-channel SDF + _FaceColor + _OutlineColor/_OutlineWidth + _ClipRect + Stencil) ---
function Get-TmpSdfSubShader {
    param([bool]$Overlay, [bool]$Stencil)
    $ztest = if ($Overlay) { "Always" } else { "LEqual" }
    $uiState = if ($Stencil) { $script:tmpUiState } else { "" }
    return @"
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		ZTest $ztest
		Blend SrcAlpha OneMinusSrcAlpha
$uiState

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _FaceColor;
			float _FaceDilate;
			fixed4 _OutlineColor;
			float _OutlineWidth;
			float _OutlineSoftness;
			float4 _ClipRect;
			float _MaskSoftnessX;
			float _MaskSoftnessY;

			struct appdata
			{
				float4 vertex : POSITION;
				fixed4 color : COLOR;
				float2 uv : TEXCOORD0;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				fixed4 color : COLOR;
				float2 uv : TEXCOORD0;
				float2 localPos : TEXCOORD1;
			};

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.localPos = v.vertex.xy;
				o.color = fixed4(v.color.rgb * _FaceColor.rgb, v.color.a);
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				float d = tex2D(_MainTex, i.uv).a;
				float faceThresh = saturate(0.5 - _FaceDilate * 0.5);
				float aa = max(fwidth(d), 0.03);
				float faceAlpha = smoothstep(faceThresh - aa, faceThresh + aa, d);

				float faceOpacity = faceAlpha * i.color.a * _FaceColor.a;
				fixed4 outCol = fixed4(i.color.rgb, faceOpacity);
				if (_OutlineWidth > 0.0001)
				{
					float outW = saturate(_OutlineWidth * 0.5);
					float outSoft = max(aa, _OutlineSoftness * 0.5);
					float outThresh = saturate(faceThresh - outW);
					float outlineOpacity = smoothstep(outThresh - outSoft, outThresh + outSoft, d)
						* _OutlineColor.a * i.color.a * (1.0 - faceOpacity);
					outCol.a = faceOpacity + outlineOpacity;
					outCol.rgb = (i.color.rgb * faceOpacity + _OutlineColor.rgb * outlineOpacity) / max(outCol.a, 0.0001);
				}

				if (_ClipRect.z > _ClipRect.x && _ClipRect.w > _ClipRect.y)
				{
					float2 soft = max(float2(_MaskSoftnessX, _MaskSoftnessY), float2(0.0001, 0.0001));
					float2 minMask = saturate((i.localPos - _ClipRect.xy) / soft);
					float2 maxMask = saturate((_ClipRect.zw - i.localPos) / soft);
					float clipFactor = (_MaskSoftnessX > 0.001 || _MaskSoftnessY > 0.001)
						? (minMask.x * minMask.y * maxMask.x * maxMask.y)
						: (step(_ClipRect.x, i.localPos.x) * step(_ClipRect.y, i.localPos.y) * step(i.localPos.x, _ClipRect.z) * step(i.localPos.y, _ClipRect.w));
					outCol.a *= clipFactor;
				}

				clip(outCol.a - 0.001);
				return outCol;
			}
			ENDCG
		}
	}
"@
}

$tmpUiState = @'
		ColorMask [_ColorMask]
		Stencil
		{
			Ref [_Stencil]
			Comp [_StencilComp]
			Pass [_StencilOp]
			ReadMask [_StencilReadMask]
			WriteMask [_StencilWriteMask]
		}
'@

# --- V01: TextMeshPro Bitmap (Alpha-channel glyph + _FaceColor * vertex color + _ClipRect) ---
$tmpBitmapSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha
__TMP_UI_STATE__

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _FaceColor;
			float4 _ClipRect;

			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 localPos : TEXCOORD1; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.localPos = v.vertex.xy;
				o.color = v.color * _FaceColor;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				fixed a = tex2D(_MainTex, i.uv).a * i.color.a;
				if (_ClipRect.z > _ClipRect.x && _ClipRect.w > _ClipRect.y)
				{
					a *= step(_ClipRect.x, i.localPos.x) * step(_ClipRect.y, i.localPos.y) * step(i.localPos.x, _ClipRect.z) * step(i.localPos.y, _ClipRect.w);
				}
				clip(a - 0.001);
				return fixed4(i.color.rgb, a);
			}
			ENDCG
		}
	}
'@

# --- V02/V06: Sprites/Lit (2D Lit Lambert Surface Shader + vertex color + _Color + _TintColor + optional _FlashAmount) ---
$spritesLitSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting On
		ZWrite Off
		Blend One OneMinusSrcAlpha

		CGPROGRAM
		#pragma surface surf Lambert vertex:vert nofog nolightmap nodynlightmap keepalpha noinstancing
		#include "UnityCG.cginc"

		sampler2D _MainTex;
		fixed4 _Color;
		fixed4 _TintColor;
		fixed4 _FlashColor;
		float _FlashAmount;

		struct Input
		{
			float2 uv_MainTex;
			fixed4 color;
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			v.normal = float3(0, 0, -1);
			fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
			fixed4 tint = (_TintColor.r == 0 && _TintColor.g == 0 && _TintColor.b == 0 && _TintColor.a == 0) ? fixed4(1,1,1,1) : (_TintColor * 2.0);
			o.color = v.color * col * tint;
		}

		void surf(Input IN, inout SurfaceOutput o)
		{
			fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * IN.color;
			if (_FlashAmount > 0.0001)
			{
				c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_FlashAmount));
			}
			o.Albedo = c.rgb * c.a;
			o.Alpha = c.a;
		}
		ENDCG
	}
'@

# --- V07: Sprites/Default-ColorFlash (179 mats — combat hit flashes + sprite tint + vertex color) ---
$colorFlashSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _Color;
			fixed4 _FlashColor;
			float _FlashAmount;

			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
				o.color = v.color * col;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv) * i.color;
				c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_FlashAmount));
				return c;
			}
			ENDCG
		}
	}
'@

# --- V07: Hollow Knight/Grass-Diffuse (Lit 2D vegetation with wind sway + player push) ---
$grassDiffuseSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting On
		ZWrite Off
		Blend One OneMinusSrcAlpha

		CGPROGRAM
		#pragma surface surf Lambert vertex:vert nofog nolightmap nodynlightmap keepalpha noinstancing
		#include "UnityCG.cginc"

		sampler2D _MainTex;
		fixed4 _Color;
		fixed4 _RendererColor;
		float _SwaySpeed;
		float _SwayAmount;
		float _WorldOffset;
		float _HeightOffset;
		float _PushAmount;

		struct Input
		{
			float2 uv_MainTex;
			fixed4 color;
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			v.normal = float3(0, 0, -1);
			float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
			float weight = saturate(v.texcoord.y + _HeightOffset);
			float sway = sin(_Time.y * _SwaySpeed + worldPos.x * _WorldOffset) * _SwayAmount * 0.1;
			v.vertex.x += (sway + _PushAmount) * weight;
			fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
			fixed4 rcol = (_RendererColor.r == 0 && _RendererColor.g == 0 && _RendererColor.b == 0 && _RendererColor.a == 0) ? fixed4(1,1,1,1) : _RendererColor;
			o.color = v.color * col * rcol;
		}

		void surf(Input IN, inout SurfaceOutput o)
		{
			fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * IN.color;
			o.Albedo = c.rgb * c.a;
			o.Alpha = c.a;
		}
		ENDCG
	}
'@

# --- V07: Hollow Knight/Grass-Default (Unlit 2D vegetation with wind sway + player push) ---
$grassDefaultSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _Color;
			fixed4 _RendererColor;
			float _SwaySpeed;
			float _SwayAmount;
			float _WorldOffset;
			float _HeightOffset;
			float _PushAmount;

			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

			v2f vert(appdata v)
			{
				v2f o;
				float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
				float weight = saturate(v.uv.y + _HeightOffset);
				float sway = sin(_Time.y * _SwaySpeed + worldPos.x * _WorldOffset) * _SwayAmount * 0.1;
				float4 posObj = v.vertex;
				posObj.x += (sway + _PushAmount) * weight;
				o.pos = UnityObjectToClipPos(posObj);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
				fixed4 rcol = (_RendererColor.r == 0 && _RendererColor.g == 0 && _RendererColor.b == 0 && _RendererColor.a == 0) ? fixed4(1,1,1,1) : _RendererColor;
				o.color = v.color * col * rcol;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				return tex2D(_MainTex, i.uv) * i.color;
			}
			ENDCG
		}
	}
'@

# --- V07: Sprites/Diffuse-Beating (BeatingHeartSprite / BeatingVeinSprite — Lit 2D pulse) ---
$diffuseBeatingSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting On
		ZWrite Off
		Blend One OneMinusSrcAlpha

		CGPROGRAM
		#pragma surface surf Lambert vertex:vert nofog nolightmap nodynlightmap keepalpha noinstancing
		#include "UnityCG.cginc"

		sampler2D _MainTex;
		fixed4 _Color;
		fixed4 _RendererColor;
		float _Speed;
		float _Offset;
		float _TimeOffset;
		float _Magnitude;

		struct Input
		{
			float2 uv_MainTex;
			fixed4 color;
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			v.normal = float3(0, 0, -1);
			float pulse = 1.0 + sin((_Time.y + _TimeOffset) * _Speed + _Offset) * _Magnitude * 0.05;
			v.vertex.xy *= pulse;
			fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
			fixed4 rcol = (_RendererColor.r == 0 && _RendererColor.g == 0 && _RendererColor.b == 0 && _RendererColor.a == 0) ? fixed4(1,1,1,1) : _RendererColor;
			o.color = v.color * col * rcol;
		}

		void surf(Input IN, inout SurfaceOutput o)
		{
			fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * IN.color;
			o.Albedo = c.rgb * c.a;
			o.Alpha = c.a;
		}
		ENDCG
	}
'@

# --- V07: UI Extensions/SoftMaskShader (ContentPackDetailsUI soft alpha mask + Stencil) ---
$softMaskSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha
		ColorMask [_ColorMask]
		Stencil
		{
			Ref [_Stencil]
			Comp [_StencilComp]
			Pass [_StencilOp]
			ReadMask [_StencilReadMask]
			WriteMask [_StencilWriteMask]
		}

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_ST;
			sampler2D _AlphaMask;
			float4 _AlphaMask_ST;
			fixed4 _Color;
			float _CutOff;
			float _HardBlend;
			float _FlipAlphaMask;

			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 maskUv : TEXCOORD1; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.maskUv = TRANSFORM_TEX(v.uv, _AlphaMask);
				fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
				o.color = v.color * col;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv) * i.color;
				fixed maskA = tex2D(_AlphaMask, i.maskUv).a;
				if (_FlipAlphaMask > 0.5) maskA = 1.0 - maskA;
				if (_HardBlend > 0.5) maskA = step(_CutOff, maskA);
				else maskA = saturate((maskA - _CutOff) / max(1.0 - _CutOff, 0.0001));
				c.a *= maskA;
				return c;
			}
			ENDCG
		}
	}
'@

# --- V07: Alpha Masked/* - World Coords (atlas0 material_318 world-space alpha mask) ---
$alphaMaskedWorldSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_ST;
			sampler2D _AlphaTex;
			float4 _AlphaTex_ST;
			fixed4 _Color;
			float _UseAlphaChannel;
			float _ClampHoriz;
			float _ClampVert;

			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 worldUv : TEXCOORD1; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
				o.worldUv = wp.xy * _AlphaTex_ST.xy + _AlphaTex_ST.zw;
				fixed4 col = (_Color.r == 0 && _Color.g == 0 && _Color.b == 0 && _Color.a == 0) ? fixed4(1,1,1,1) : _Color;
				o.color = v.color * col;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv) * i.color;
				float2 muv = i.worldUv;
				fixed inBounds = 1.0;
				if (_ClampHoriz > 0.5 && (muv.x < 0.0 || muv.x > 1.0)) inBounds = 0.0;
				if (_ClampVert > 0.5 && (muv.y < 0.0 || muv.y > 1.0)) inBounds = 0.0;
				fixed4 m = tex2D(_AlphaTex, saturate(muv));
				fixed maskVal = (_UseAlphaChannel > 0.5) ? m.a : m.r;
				c.a *= maskVal * inBounds;
				return c;
			}
			ENDCG
		}
	}
'@

# --- V03: Hidden/ColorCorrectionCurvesSimple (ColorCorrectionCurves.cs: _RgbTex, _Saturation, Pass 0) ---
$colorCorrectionSubShader = @'
	SubShader
	{
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			sampler2D _RgbTex;
			float _Saturation;

			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }

			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 color = tex2D(_MainTex, i.uv);
				fixed r = tex2D(_RgbTex, half2(color.r, 0.125)).r;
				fixed g = tex2D(_RgbTex, half2(color.g, 0.375)).g;
				fixed b = tex2D(_RgbTex, half2(color.b, 0.625)).b;
				fixed3 graded = fixed3(r, g, b);
				fixed lum = dot(graded, fixed3(0.22, 0.707, 0.071));
				graded = lerp(fixed3(lum, lum, lum), graded, _Saturation);
				return fixed4(graded, color.a);
			}
			ENDCG
		}
	}
'@

# --- V03: Custom/Brightness Effect (BrightnessEffect.cs: _Brightness, _Contrast, Pass 0) ---
$brightnessSubShader = @'
	SubShader
	{
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float _Brightness;
			float _Contrast;

			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }

			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv);
				float br = (_Brightness == 0) ? 1.0 : _Brightness;
				float ct = (_Contrast == 0) ? 1.0 : _Contrast;
				c.rgb = saturate(((c.rgb - 0.5) * ct + 0.5) * br);
				return c;
			}
			ENDCG
		}
	}
'@

# --- V03: Hollow Knight/Light Blur (LightBlur.cs: Pass 0 = Horizontal, Pass 1 = Vertical, _BlurInfo) ---
$lightBlurSubShader = @'
	SubShader
	{
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragH
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _BlurInfo;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
			fixed4 fragH(v2f i) : SV_Target
			{
				float2 step = float2(_BlurInfo.x, 0.0);
				fixed4 c = tex2D(_MainTex, i.uv) * 0.227027;
				c += tex2D(_MainTex, i.uv + step * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv - step * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv + step * 3.230769) * 0.070270;
				c += tex2D(_MainTex, i.uv - step * 3.230769) * 0.070270;
				return c;
			}
			ENDCG
		}
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragV
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _BlurInfo;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
			fixed4 fragV(v2f i) : SV_Target
			{
				float2 step = float2(0.0, _BlurInfo.y);
				fixed4 c = tex2D(_MainTex, i.uv) * 0.227027;
				c += tex2D(_MainTex, i.uv + step * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv - step * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv + step * 3.230769) * 0.070270;
				c += tex2D(_MainTex, i.uv - step * 3.230769) * 0.070270;
				return c;
			}
			ENDCG
		}
	}
'@

# --- V03: Hidden/FastBloom (BloomOptimized.cs: Pass 0 Combine, Pass 1 Threshold, Pass 2/4 Vert Blur, Pass 3/5 Horiz Blur) ---
$fastBloomBlurV = @'
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragBV
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_TexelSize;
			float4 _Parameter;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
			fixed4 fragBV(v2f i) : SV_Target
			{
				float2 off = float2(0.0, _MainTex_TexelSize.y * max(_Parameter.x, 1.0));
				fixed4 c = tex2D(_MainTex, i.uv) * 0.227027;
				c += tex2D(_MainTex, i.uv + off * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv - off * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv + off * 3.230769) * 0.070270;
				c += tex2D(_MainTex, i.uv - off * 3.230769) * 0.070270;
				return c;
			}
			ENDCG
		}
'@
$fastBloomBlurH = @'
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragBH
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_TexelSize;
			float4 _Parameter;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
			fixed4 fragBH(v2f i) : SV_Target
			{
				float2 off = float2(_MainTex_TexelSize.x * max(_Parameter.x, 1.0), 0.0);
				fixed4 c = tex2D(_MainTex, i.uv) * 0.227027;
				c += tex2D(_MainTex, i.uv + off * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv - off * 1.384615) * 0.316216;
				c += tex2D(_MainTex, i.uv + off * 3.230769) * 0.070270;
				c += tex2D(_MainTex, i.uv - off * 3.230769) * 0.070270;
				return c;
			}
			ENDCG
		}
'@
$fastBloomSubShader = @"
	SubShader
	{
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragCombine
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			sampler2D _Bloom;
			float4 _Parameter;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
			fixed4 fragCombine(v2f i) : SV_Target
			{
				fixed4 baseCol = tex2D(_MainTex, i.uv);
				fixed4 bloomCol = tex2D(_Bloom, i.uv);
				return baseCol + bloomCol * _Parameter.w;
			}
			ENDCG
		}
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragThresh
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_TexelSize;
			float4 _Parameter;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
			fixed4 fragThresh(v2f i) : SV_Target
			{
				float2 d = _MainTex_TexelSize.xy;
				fixed4 c = (tex2D(_MainTex, i.uv + float2(-d.x, -d.y)) + tex2D(_MainTex, i.uv + float2(d.x, -d.y)) +
				            tex2D(_MainTex, i.uv + float2(-d.x,  d.y)) + tex2D(_MainTex, i.uv + float2(d.x,  d.y))) * 0.25;
				return max(c - _Parameter.z, 0.0);
			}
			ENDCG
		}
$fastBloomBlurV
$fastBloomBlurH
$fastBloomBlurV
$fastBloomBlurH
	}
"@

# BlurOptimized uses pass 0 to downsample and 1/2 or 3/4 to blur.
$fastBlurDownsample = @'
		Pass
		{
			ZTest Always Cull Off ZWrite Off
			CGPROGRAM
			#pragma vertex vert_img
			#pragma fragment fragDownsample
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_TexelSize;
			fixed4 fragDownsample(v2f_img i) : SV_Target
			{
				float2 d = _MainTex_TexelSize.xy * 0.5;
				return (tex2D(_MainTex, i.uv - d) + tex2D(_MainTex, i.uv + d) +
					tex2D(_MainTex, i.uv + float2(-d.x, d.y)) +
					tex2D(_MainTex, i.uv + float2(d.x, -d.y))) * 0.25;
			}
			ENDCG
		}
'@
$fastBlurSubShader = @"
	SubShader
	{
$fastBlurDownsample
$fastBloomBlurV
$fastBloomBlurH
$fastBloomBlurV
$fastBloomBlurH
	}
"@

# --- V03/V06: UI/Blur/UIBlur (APPROXIMATION: transparent tinted UI plane; no WebGL2 GrabPass blur) ---
$uiBlurSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha
		Stencil
		{
			Ref [_Stencil]
			Comp [_StencilComp]
			Pass [_StencilOp]
			ReadMask [_StencilReadMask]
			WriteMask [_StencilWriteMask]
		}

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			fixed4 _TintColor;
			float _Vibrancy;
			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.color = v.color * _TintColor;
				return o;
			}
			fixed4 frag(v2f i) : SV_Target
			{
				return fixed4(i.color.rgb * (1.0 + _Vibrancy * 0.25), i.color.a);
			}
			ENDCG
		}
	}
'@

# --- V03/V06: Custom/Heat Effect (APPROXIMATION: transparent normal-driven shimmer; no WebGL2 GrabPass distortion) ---
$heatEffectSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _BumpMap;
			float4 _BumpMap_ST;
			float _BumpAmt;
			float _SpeedX;
			float _SpeedY;
			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _BumpMap) + _Time.y * float2(_SpeedX, _SpeedY);
				o.color = v.color;
				return o;
			}
			fixed4 frag(v2f i) : SV_Target
			{
				float2 n = UnpackNormal(tex2D(_BumpMap, i.uv)).xy;
				float shimmer = saturate(length(n) * saturate(_BumpAmt / 128.0));
				return fixed4(i.color.rgb, shimmer * i.color.a * 0.25);
			}
			ENDCG
		}
	}
'@

# --- V03: Realtime Reflections/Planar Reflection (samples _ReflectionTex when populated, transparent tint otherwise) ---
$planarReflectionSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha OneMinusSrcAlpha

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_ST;
			sampler2D _ReflectionTex;
			fixed4 _TintColor;
			float _MainAlpha;
			float _ReflectionAlpha;
			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 screenPos : TEXCOORD1; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.screenPos = ComputeScreenPos(o.pos);
				o.color = v.color;
				return o;
			}
			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 mainCol = tex2D(_MainTex, i.uv) * _TintColor * i.color;
				float2 suv = i.screenPos.xy / max(i.screenPos.w, 0.0001);
				fixed4 reflCol = tex2D(_ReflectionTex, suv);
				fixed3 rgb = lerp(mainCol.rgb, reflCol.rgb, saturate(_ReflectionAlpha * reflCol.a));
				fixed a = saturate(mainCol.a * _MainAlpha + reflCol.a * _ReflectionAlpha * 0.5);
				return fixed4(rgb, a);
			}
			ENDCG
		}
	}
'@

# --- V06: Multiply (alpha-weighted destination modulation, with stencil and separate alpha blending) ---
$multiplySubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend DstColor OneMinusSrcAlpha, One OneMinusSrcAlpha
__TMP_UI_STATE__

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _Color;
			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.color = v.color * _Color;
				return o;
			}
			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv) * i.color;
				c.rgb *= c.a;
				return c;
			}
			ENDCG
		}
	}
'@

# --- V07: Screen BlendMode Shaders (14 sprite atlases — true Screen blend: Blend OneMinusDstColor One with premult alpha) ---
$screenSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend OneMinusDstColor One, One OneMinusSrcAlpha
__TMP_UI_STATE__

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _Color;
			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.color = v.color * _Color;
				return o;
			}
			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv) * i.color;
				return fixed4(c.rgb * c.a, c.a);
			}
			ENDCG
		}
	}
'@

$shaderFiles = Get-ChildItem (Join-Path $ProjectRoot "Assets") -Recurse -Filter "*.shader"
$counts = [ordered]@{
    TmpSdf = 0; TmpBitmap = 0; SpritesLit = 0; ColorFlash = 0; GrassDiffuse = 0; GrassDefault = 0
    DiffuseBeating = 0; SoftMask = 0; AlphaMasked = 0; ColorCorrection = 0; Brightness = 0
    LightBlur = 0; FastBlur = 0; FastBloom = 0; UiBlur = 0; HeatEffect = 0; PlanarReflection = 0
    Multiply = 0; Screen = 0; Untouched = 0
}

foreach ($sf in $shaderFiles) {
    $raw = Get-Content -Path $sf.FullName -Raw
    $markerMatch = [regex]::Match($raw, '//(?:DummyShaderTextExporter|HorizonWebGLPatch:[^\r\n]+|HorizonVisualRecovery:[^\r\n]+)')
    if (-not $markerMatch.Success) {
        $counts.Untouched++
        continue
    }

    $header = $raw.Substring(0, $markerMatch.Index).TrimEnd()
    $shaderName = ""
    if ($header -match 'Shader\s+"([^"]+)"') { $shaderName = $Matches[1] }

    $tag = $null
    $sub = $null

    if ($shaderName -match '^(TextMeshPro|TMPro)/.*Distance Field') {
        $isOverlay = $shaderName -match 'Overlay'
        $tag = if ($isOverlay) { "TmpSdfOverlayV2" } else { "TmpSdfV2" }
        $hasStencil = $header -match '(?m)^\s*_Stencil\s*\('
        $sub = Get-TmpSdfSubShader -Overlay $isOverlay -Stencil $hasStencil
        $counts.TmpSdf++
    } elseif ($shaderName -match '^TextMeshPro/.*Bitmap') {
        $tag = "TmpBitmapV2"
        $sub = $tmpBitmapSubShader.Replace('__TMP_UI_STATE__', $tmpUiState)
        if ($shaderName -eq 'TextMeshPro/Mobile/Bitmap') { $sub = $sub.Replace('_FaceColor', '_Color') }
        $counts.TmpBitmap++
    } elseif ($shaderName -eq 'Sprites/Lit') {
        $tag = "SpritesLit2DV2"
        $sub = $spritesLitSubShader
        $counts.SpritesLit++
    } elseif ($shaderName -eq 'Sprites/Default-ColorFlash') {
        $tag = "ColorFlashSprite"
        $sub = $colorFlashSubShader
        $counts.ColorFlash++
    } elseif ($shaderName -eq 'Hollow Knight/Grass-Diffuse') {
        $tag = "GrassDiffuseSway"
        $sub = $grassDiffuseSubShader
        $counts.GrassDiffuse++
    } elseif ($shaderName -eq 'Hollow Knight/Grass-Default') {
        $tag = "GrassDefaultSway"
        $sub = $grassDefaultSubShader
        $counts.GrassDefault++
    } elseif ($shaderName -eq 'Sprites/Diffuse-Beating') {
        $tag = "DiffuseBeating2D"
        $sub = $diffuseBeatingSubShader
        $counts.DiffuseBeating++
    } elseif ($shaderName -eq 'UI Extensions/SoftMaskShader') {
        $tag = "SoftMaskUI"
        $sub = $softMaskSubShader
        $counts.SoftMask++
    } elseif ($shaderName -match '^Alpha Masked/.*World Coords$') {
        $tag = "AlphaMaskedWorld"
        $sub = $alphaMaskedWorldSubShader
        if ($header -notmatch '(?m)^\s*_Color\s*\(') {
            $sub = $sub -replace '(?m)^\s*fixed4 _Color;\r?$', ''
            $sub = $sub -replace '(?m)^\s*fixed4 col = .*;\r?$', ''
            $sub = $sub.Replace('o.color = v.color * col;', 'o.color = v.color;')
        }
        $counts.AlphaMasked++
    } elseif ($shaderName -eq 'Hidden/ColorCorrectionCurvesSimple') {
        $tag = "ColorCorrectionCurvesSimple"
        $sub = $colorCorrectionSubShader
        $counts.ColorCorrection++
    } elseif ($shaderName -eq 'Custom/Brightness Effect') {
        $tag = "BrightnessEffect"
        $sub = $brightnessSubShader
        $counts.Brightness++
    } elseif ($shaderName -eq 'Hollow Knight/Light Blur') {
        $tag = "LightBlur2Pass"
        $sub = $lightBlurSubShader
        $counts.LightBlur++
    } elseif ($shaderName -eq 'Hidden/FastBlur') {
        $tag = "FastBlur5Pass"
        $sub = $fastBlurSubShader
        $counts.FastBlur++
    } elseif ($shaderName -eq 'Hidden/FastBloom') {
        $tag = "FastBloom6Pass"
        $sub = $fastBloomSubShader
        $counts.FastBloom++
    } elseif ($shaderName -eq 'UI/Blur/UIBlur') {
        $tag = "UiBlurApprox"
        $sub = $uiBlurSubShader
        $counts.UiBlur++
    } elseif ($shaderName -eq 'Custom/Heat Effect') {
        $tag = "HeatEffectApprox"
        $sub = $heatEffectSubShader
        $counts.HeatEffect++
    } elseif ($shaderName -eq 'Realtime Reflections/Planar Reflection') {
        $tag = "PlanarReflectionApprox"
        $sub = $planarReflectionSubShader
        $counts.PlanarReflection++
    } elseif ($shaderName -match '^UI/BlendModes/.*Multiply$') {
        $tag = "MultiplyBlend"
        $sub = $multiplySubShader.Replace('__TMP_UI_STATE__', $tmpUiState)
        $counts.Multiply++
    } elseif ($shaderName -match '^UI/BlendModes/.*Screen$') {
        $tag = "ScreenBlendPremult"
        $sub = $screenSubShader.Replace('__TMP_UI_STATE__', $tmpUiState)
        $counts.Screen++
    } else {
        $counts.Untouched++
        continue
    }

    $newBody = "$header`r`n//HorizonVisualRecovery:$tag`r`n$sub`r`n}`r`n"
    if (-not $WhatIf -and $raw -cne $newBody) {
        Set-Content -Path $sf.FullName -Value $newBody -NoNewline -Encoding UTF8
    }
}

$summary = ($counts.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ' '
Write-Host "VISUAL_RECOVERY_SUMMARY $summary"
