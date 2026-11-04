// R3第三步新增：复用第二步已验证的盒求交，供路径诊断与实际局部雾共同使用。
#ifndef DARKSOULS_LOCAL_FOG_GEOMETRY_INCLUDED
#define DARKSOULS_LOCAL_FOG_GEOMETRY_INCLUDED
            TEXTURE2D_X_FLOAT(_HeightFogDepthTexture);
            float4 _HeightFogDepthScaleBias;
            float4 _HeightFogCameraPosition;
            float4x4 _LocalFogRelativeInvViewProjection;
            float4x4 _LocalFogWorldToLocal;
            float _LocalFogWhiteDistance;

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            // R3第二步新增：沿用现有全屏三角与显式深度坐标约定。
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // R3第二步新增：将当前轴的两个平面区间与已有区间取交集。
            bool IntersectSlab(float origin, float direction, inout float enter, inout float exit)
            {
                // 平行时不能除以零；在这一对平面外没有交集，在内部则不缩短区间。
                if (direction == 0) return origin >= -0.5 && origin <= 0.5;
                float a = (-0.5 - origin) / direction;
                float b = (0.5 - origin) / direction;
                enter = max(enter, min(a, b));
                exit = min(exit, max(a, b));
                return exit > enter;
            }

            // R3第三步新增：保留入口和出口，便于从真正入盒处开始计算密度。
            // R3第二步新增：局部方向不重新归一化，区间参数因此始终表示世界空间米数。
            bool VolumeInterval(float3 originWS, float3 directionWS, float surfaceDistance, out float enter, out float exit)
            {
                float3 origin = mul(_LocalFogWorldToLocal, float4(originWS, 1)).xyz;
                float3 direction = mul((float3x3)_LocalFogWorldToLocal, directionWS);
                // 从相机开始，并在不透明表面处结束；相机在盒内时enter自然保持为0。
                enter = 0;
                exit = surfaceDistance;
                if (!IntersectSlab(origin.x, direction.x, enter, exit)) return false;
                if (!IntersectSlab(origin.y, direction.y, enter, exit)) return false;
                if (!IntersectSlab(origin.z, direction.z, enter, exit)) return false;
                return exit > enter;
            }

            // R3第三步新增：第二步路径诊断继续使用原函数签名。
            float VolumePathLength(float3 originWS, float3 directionWS, float surfaceDistance)
            {
                float enter, exit;
                return VolumeInterval(originWS, directionWS, surfaceDistance, enter, exit) ? exit - enter : 0;
            }

            // R3第三步新增：两种显示使用同一真实深度、相机相对反投影和世界单位视线。
            void GetLocalFogRay(float2 inputUV, out float3 origin, out float3 direction, out float distanceLimit)
            {
                float2 uv = inputUV * _HeightFogDepthScaleBias.xy + _HeightFogDepthScaleBias.zw;
                float depth = SAMPLE_TEXTURE2D_X(_HeightFogDepthTexture, sampler_PointClamp, uv).r;
                #if UNITY_REVERSED_Z
                    bool sky = depth <= 1e-7;
                    float deviceDepth = depth;
                #else
                    bool sky = depth >= 1 - 1e-7;
                    float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                // 天空无表面，使用中间深度构建同方向射线，避免无限远端点的齐次除法。
                // 只重建相对相机的位移，避免大世界坐标反投影后再相减丢失精度。
                float3 delta = ComputeWorldSpacePosition(uv, sky ? 0.5 : deviceDepth, _LocalFogRelativeInvViewProjection);
                origin = _HeightFogCameraPosition.xyz;
                float distanceToPoint = max(length(delta), 1e-5);
                direction = delta / distanceToPoint;
                distanceLimit = sky ? 1e20 : distanceToPoint;
            }

#endif
