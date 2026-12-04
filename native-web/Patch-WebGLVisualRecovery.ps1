<#
.SYNOPSIS
    Reproducible WebGL2/GLES3 surgical visual recovery patcher (V01-V04) for Hollow Knight WebGL.
    Replaces AssetRipper dummy shaders OR Pass 5 generic shaders with clean-room WebGL2 CGPROGRAM
    shaders that preserve exact Shader names, Properties blocks, pass-index contracts, and .meta GUIDs.
    Safe to run repeatedly (idempotent) on any isolated Unity project copy.
#>
param(
    [Parameter(Mandatory = $true)][string]$ProjectRoot,
    [switch]$WhatIf
)

$ErrorActionPreference = "Stop"

# --- V01: TextMeshPro SDF (Alpha-channel distance field + _FaceColor * vertex color) ---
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
			};

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.color = v.color * _FaceColor;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				float d = tex2D(_MainTex, i.uv).a;
				float threshold = saturate(0.5 - _FaceDilate * 0.5);
				float w = max(fwidth(d), 0.03);
				float a = smoothstep(threshold - w, threshold + w, d) * i.color.a;
				clip(a - 0.001);
				return fixed4(i.color.rgb, a);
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

# --- V01: TextMeshPro Bitmap (Alpha-channel glyph and material tint) ---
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

			struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.color = v.color * _FaceColor;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				fixed a = tex2D(_MainTex, i.uv).a * i.color.a;
				clip(a - 0.001);
				return fixed4(i.color.rgb, a);
			}
			ENDCG
		}
	}
'@

# --- V02: Sprites/Lit & Hollow Knight/Grass-Diffuse (2D Lit Surface Shader with vertex color + _Color + _TintColor) ---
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
			o.Albedo = c.rgb * c.a;
			o.Alpha = c.a;
		}
		ENDCG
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

# --- V03: UI/Blur/UIBlur (Blur.mat — transparent tinted UI/depth plane without opaque grey block) ---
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

# --- V03: Custom/Heat Effect (AcidHaze.mat — transparent world shimmer, never opaque black quad) ---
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

# --- V03: Realtime Reflections/Planar Reflection (transparent tinted reflective surface) ---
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

# --- V02: Multiply BlendMode Shaders (UI/BlendModes/*Multiply*) ---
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

$shaderFiles = Get-ChildItem (Join-Path $ProjectRoot "Assets") -Recurse -Filter "*.shader"
$counts = [ordered]@{
    TmpSdf = 0; TmpBitmap = 0; SpritesLit = 0; ColorCorrection = 0; Brightness = 0
    LightBlur = 0; FastBlur = 0; FastBloom = 0; UiBlur = 0; HeatEffect = 0; PlanarReflection = 0; Multiply = 0
    Untouched = 0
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
        $tag = if ($isOverlay) { "TmpSdfOverlay" } else { "TmpSdf" }
        $hasStencil = $header -match '(?m)^\s*_Stencil\s*\('
        $sub = Get-TmpSdfSubShader -Overlay $isOverlay -Stencil $hasStencil
        $counts.TmpSdf++
    } elseif ($shaderName -match '^TextMeshPro/.*Bitmap') {
        $tag = "TmpBitmap"
        $sub = $tmpBitmapSubShader.Replace('__TMP_UI_STATE__', $tmpUiState)
        if ($shaderName -eq 'TextMeshPro/Mobile/Bitmap') { $sub = $sub.Replace('_FaceColor', '_Color') }
        $counts.TmpBitmap++
    } elseif ($shaderName -eq 'Sprites/Lit' -or $shaderName -eq 'Hollow Knight/Grass-Diffuse') {
        $tag = "SpritesLit2D"
        $sub = $spritesLitSubShader
        $counts.SpritesLit++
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
        $tag = "UiBlurTransparent"
        $sub = $uiBlurSubShader
        $counts.UiBlur++
    } elseif ($shaderName -eq 'Custom/Heat Effect') {
        $tag = "HeatEffectTransparent"
        $sub = $heatEffectSubShader
        $counts.HeatEffect++
    } elseif ($shaderName -eq 'Realtime Reflections/Planar Reflection') {
        $tag = "PlanarReflectionTransparent"
        $sub = $planarReflectionSubShader
        $counts.PlanarReflection++
    } elseif ($shaderName -match '^UI/BlendModes/.*Multiply$') {
        $tag = "MultiplyBlend"
        $sub = $multiplySubShader.Replace('__TMP_UI_STATE__', $tmpUiState)
        $counts.Multiply++
    } else {
        $counts.Untouched++
        continue
    }

    $newBody = "$header`r`n//HorizonVisualRecovery:$tag`r`n$sub`r`n}`r`n"
    if (-not $WhatIf -and $raw -ne $newBody) {
        Set-Content -Path $sf.FullName -Value $newBody -NoNewline -Encoding UTF8
    }
}

$summary = ($counts.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ' '
Write-Host "VISUAL_RECOVERY_SUMMARY $summary"
