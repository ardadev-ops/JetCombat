#ifndef JETWARS_CITY_DEPTH_INCLUDED
#define JETWARS_CITY_DEPTH_INCLUDED

// Vertex half of the two depth passes of City.shader.
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
TEXTURE2D(_JwDamageGrid);
#define JW_DAMAGE_CELL(c) LOAD_TEXTURE2D_LOD(_JwDamageGrid, (c), 0)
#include "Damage.hlsl"

struct CityDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct CityDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
};

CityDepthVaryings CityDepthVertex(CityDepthAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    CityDepthVaryings output;
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    if (_Cutoff > 0.1) output.positionWS = JwCollapse(output.positionWS);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return output;
}

#endif
