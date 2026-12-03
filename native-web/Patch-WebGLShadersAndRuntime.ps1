<#
.SYNOPSIS
    Substitui os shaders placeholder (//DummyShaderTextExporter) gerados pelo AssetRipper Free
    por shaders CGPROGRAM reais compativeis com Unity 2020.2 WebGL2/GLES3, preservando
    exatamente os nomes de shader, blocos Properties e GUIDs (.meta) originais.
#>
param(
    [string]$ProjectRoot = "D:\HorizonNative\extracted-hk\ExportedProject"
)

$ErrorActionPreference = "Stop"

$blitPassBody = @'
		Pass
		{
			Cull Off ZWrite Off ZTest Always
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_ST;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
			v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); return o; }
			fixed4 frag(v2f i) : SV_Target { return tex2D(_MainTex, i.uv); }
			ENDCG
		}
'@

$blitSubShader = @"
	SubShader
	{
		Tags { "RenderType"="Opaque" }
		LOD 100
$blitPassBody
$blitPassBody
$blitPassBody
$blitPassBody
$blitPassBody
	}
"@

$additiveSubShader = @'
	SubShader
	{
		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
		Cull Off
		Lighting Off
		ZWrite Off
		Blend SrcAlpha One

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex;
			float4 _MainTex_ST;
			fixed4 _Color;
			struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.color = v.color * (_Color.a == 0 && _Color.r == 0 && _Color.g == 0 && _Color.b == 0 ? fixed4(1,1,1,1) : _Color);
				return o;
			}
			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 c = tex2D(_MainTex, i.uv) * i.color;
				return c;
			}
			ENDCG
		}
	}
'@

$alphaSpriteSubShader = @'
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
			struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				fixed4 tint = (_Color.a == 0 && _Color.r == 0 && _Color.g == 0 && _Color.b == 0) ? fixed4(1,1,1,1) : _Color;
				o.color = v.color * tint;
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

$shaderFiles = Get-ChildItem (Join-Path $ProjectRoot "Assets") -Recurse -Filter "*.shader"
$patchedBlit = 0
$patchedAdd = 0
$patchedAlpha = 0

foreach ($sf in $shaderFiles) {
    $raw = Get-Content -Path $sf.FullName -Raw
    if ($raw -notmatch '//DummyShaderTextExporter') { continue }

    $idx = $raw.IndexOf('//DummyShaderTextExporter')
    $header = $raw.Substring(0, $idx).TrimEnd()
    $shaderName = ""
    if ($header -match 'Shader\s+"([^"]+)"') { $shaderName = $Matches[1] }

    if ($shaderName -match '^Hidden/|^Hollow Knight/Light Blur$|^Custom/(Brightness|Screen-Space|Heat)|^Realtime Reflections/') {
        $newBody = "$header`r`n//HorizonWebGLPatch:BlitPassthrough`r`n$blitSubShader`r`n}`r`n"
        $patchedBlit++
    } elseif ($shaderName -match 'Screen|Dodge|Additive|Glow|Particles/Additive') {
        $newBody = "$header`r`n//HorizonWebGLPatch:AdditiveSprite`r`n$additiveSubShader`r`n}`r`n"
        $patchedAdd++
    } else {
        $newBody = "$header`r`n//HorizonWebGLPatch:AlphaSprite`r`n$alphaSpriteSubShader`r`n}`r`n"
        $patchedAlpha++
    }
    Set-Content -Path $sf.FullName -Value $newBody -NoNewline -Encoding UTF8
}

Write-Host "SHADERS_PATCHED blit=$patchedBlit additive=$patchedAdd alphaSprite=$patchedAlpha total=$($patchedBlit + $patchedAdd + $patchedAlpha)"
