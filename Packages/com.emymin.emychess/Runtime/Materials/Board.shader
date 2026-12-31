Shader "EmyChess/Board"
{
    Properties
    {
        _Color1 ("Dark Squares", Color) = (0.42,0.35,0.28,1)
        _Color2("Light Squares",Color)=(0.89,0.78,0.62,1)
        _Indicator1("Legal Moves Indicator Color",Color)=(0.61176,0.68627,0.53333,1)
        _LegalFillColor("Legal Moves Square Fill",Color)=(0.08,0.27,0.14,0.72)
        _Indicator2("Check Indicator Color",Color)=(0.77647,0.23922,0.29020,1)
        _CheckFillColor("Check Square Fill",Color)=(0.47843,0.12549,0.17255,0.35)
        _CheckInnerBorderColor("Check Inner Border",Color)=(0.66275,0.18431,0.24314,0.85)
        _CheckOuterBorderColor("Check Outer Border",Color)=(0.83137,0.27843,0.32549,1)
        _CheckCornerColor("Check Corner Highlights",Color)=(0.94118,0.39216,0.42745,1)
        _CheckGlowColor("Check Soft Glow",Color)=(0.78431,0.19608,0.25882,0.30)
        _Indicator3("White Pathway Color",Color)=(0.84706,0.73725,0.44706,1)
        _BlackPathwayColor("Black Pathway Color",Color)=(0.30980,0.35686,0.34902,1)
        _BlackPathwayAccentColor("Black Pathway Arrow Accent",Color)=(0.50980,0.56471,0.54902,1)
        _BlackPathwayOutlineColor("Black Pathway Outline Color",Color)=(0.41961,0.46667,0.45490,1)
        _LastMoveLineWidth("Last Move Route Width",Range(0.015,0.1))=0.035
        _IndicatorGlow("Indicator Glow",Range(0,2))=0.8
        _MainTex ("Light Squares Wood Grain", 2D) = "white" {}
        _LightGrain("Light Squares Grain Strength",Range(0,1))=0.35
        _DarkTex ("Dark Squares Wood Planks", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _Metallic ("Metallic", Range(0,1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows 

        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _DarkTex;

        struct Input
        {
            float2 uv_MainTex;
        };

        half _Glossiness;
        half _Metallic;
        fixed4 _Color1;
        fixed4 _Color2;
        fixed4 _Indicator1;
        fixed4 _LegalFillColor;
        fixed4 _Indicator2;
        fixed4 _CheckFillColor;
        fixed4 _CheckInnerBorderColor;
        fixed4 _CheckOuterBorderColor;
        fixed4 _CheckCornerColor;
        fixed4 _CheckGlowColor;
        fixed4 _Indicator3;
        fixed4 _BlackPathwayColor;
        fixed4 _BlackPathwayAccentColor;
        fixed4 _BlackPathwayOutlineColor;
        float _Indicators[64];
        float _LightGrain;
        float _HasLastMove;
        float _FreePlacementMode;
        float4 _LastMoveFrom;
        float4 _LastMoveTo;
        float _LastMoveIsWhite;
        float _LastMoveLineWidth;
        float _IndicatorGlow;
        float _HasPrimaryCheckRoute;
        float _HasSecondaryCheckRoute;
        float4 _PrimaryCheckRouteFrom;
        float4 _SecondaryCheckRouteFrom;
        float4 _CheckRouteTo;


        UNITY_INSTANCING_BUFFER_START(Props)

        UNITY_INSTANCING_BUFFER_END(Props)

        float2 tri(float2 x) // triangular wave (used as integral of the square wave for the checkerboard pattern)
        {
            float2 h = frac(x * .5) - .5;
            return (1 - 2 * abs(h));
        }

        float DistanceToSegment(float2 samplePosition, float2 segmentStart, float2 segmentFinish)
        {
            float2 segment = segmentFinish - segmentStart;
            float segmentLengthSquared = max(dot(segment, segment), 0.0001);
            float along = saturate(dot(samplePosition - segmentStart, segment) / segmentLengthSquared);
            return length(samplePosition - (segmentStart + segment * along));
        }

        float SoftLine(float distanceToLine, float width, float antialiasing)
        {
            return 1.0 - smoothstep(width, width + antialiasing, distanceToLine);
        }

        float4 CheckRouteLayers(float2 boardPosition, float2 sourceSquare, float2 targetSquare, float antialiasing)
        {
            float2 routeSource = sourceSquare + 0.5;
            float2 routeTarget = targetSquare + 0.5;
            float2 routeDelta = abs(routeTarget - routeSource);
            float isKnight = step(0.5, min(routeDelta.x, routeDelta.y)) *
                             (1.0 - step(1.5, min(routeDelta.x, routeDelta.y))) *
                             step(1.5, max(routeDelta.x, routeDelta.y)) *
                             (1.0 - step(2.5, max(routeDelta.x, routeDelta.y)));
            float2 elbow = routeDelta.x > routeDelta.y
                ? float2(routeTarget.x, routeSource.y)
                : float2(routeSource.x, routeTarget.y);

            float directDistance = DistanceToSegment(boardPosition, routeSource, routeTarget);
            float knightDistance = min(DistanceToSegment(boardPosition, routeSource, elbow),
                                       DistanceToSegment(boardPosition, elbow, routeTarget));
            float routeDistance = lerp(directDistance, knightDistance, isKnight);
            float routeWidth = _LastMoveLineWidth * 0.9;
            float core = SoftLine(routeDistance, routeWidth, antialiasing);
            float glow = SoftLine(routeDistance, routeWidth + 0.10, antialiasing * 1.5);

            float2 finalLegSource = lerp(routeSource, elbow, isKnight);
            float2 directionToKing = normalize(routeTarget - finalLegSource);
            float2 perpendicular = float2(-directionToKing.y, directionToKing.x);
            float2 arrowTip = routeTarget - directionToKing * 0.41;
            float2 arrowBack = arrowTip - directionToKing * 0.18;
            float arrowDistance = min(
                DistanceToSegment(boardPosition, arrowTip, arrowBack + perpendicular * 0.11),
                DistanceToSegment(boardPosition, arrowTip, arrowBack - perpendicular * 0.11));
            float arrow = SoftLine(arrowDistance, routeWidth * 1.2, antialiasing);

            float midpointSpark = SoftLine(length(boardPosition - lerp(routeSource, routeTarget, 0.5)), 0.052, antialiasing);
            float elbowSpark = SoftLine(length(boardPosition - elbow), 0.070, antialiasing) * isKnight;
            return float4(core, glow, arrow, max(midpointSpark, elbowSpark));
        }


        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = 1;
            float scale = 8;
            float2 uv = IN.uv_MainTex * scale;
            uv = clamp(uv, 0.0001, scale - 0.0001);
            float2 id = floor(uv);
            float2 squareUV = frac(uv) - 0.5;

            float2 width = float2(max(abs(ddx(uv)), abs(ddy(uv))));
            float2 integral = float2((tri( clamp(uv + .5 * width,0,scale) ) - tri( clamp(uv - .5 * width,0,scale) )) / width);
            float square = saturate(.5 - .5 * integral.x * integral.y); //antialiased checkerboard

            // The wood runs from player to player. One texture covers two light
            // squares or four dark ones, so the planks stay narrow.
            fixed3 light = _Color2.rgb * lerp(1, tex2D(_MainTex, uv * 0.5).rgb, _LightGrain);
            fixed3 dark = _Color1.rgb * tex2D(_DarkTex, uv.yx * 0.25).rgb;
            c.rgb = lerp(dark, light, square);
            float pixel = max(fwidth(uv.x), fwidth(uv.y));
            float3 emission = 0;

            // Draw the last-move route in board space. Knight moves get the same
            // deliberate L-shaped route used by premium physical chess tables.
            if (_HasLastMove > 0.5)
            {
                float2 routeStart = _LastMoveFrom.xy + 0.5;
                float2 routeEnd = _LastMoveTo.xy + 0.5;
                float2 routeDelta = abs(routeEnd - routeStart);
                float isKnight = step(0.5, min(routeDelta.x, routeDelta.y)) *
                                 (1.0 - step(1.5, min(routeDelta.x, routeDelta.y))) *
                                 step(1.5, max(routeDelta.x, routeDelta.y)) *
                                 (1.0 - step(2.5, max(routeDelta.x, routeDelta.y)));

                float2 elbow = routeDelta.x > routeDelta.y
                    ? float2(routeEnd.x, routeStart.y)
                    : float2(routeStart.x, routeEnd.y);
                float straightDistance = DistanceToSegment(uv, routeStart, routeEnd);
                float knightDistance = min(DistanceToSegment(uv, routeStart, elbow),
                                           DistanceToSegment(uv, elbow, routeEnd));
                float routeDistance = lerp(straightDistance, knightDistance, isKnight);
                float routeCore = SoftLine(routeDistance, _LastMoveLineWidth, pixel);
                float routeGlow = SoftLine(routeDistance, _LastMoveLineWidth + 0.11, pixel * 1.5);

                // Waypoints and an arrowhead make direction readable even when a
                // tall piece hides the centre of the destination square.
                float routeSpark = SoftLine(length(uv - lerp(routeStart, routeEnd, 0.5)), 0.055, pixel);
                float elbowSpark = SoftLine(length(uv - elbow), 0.075, pixel) * isKnight;
                float2 finalLegStart = lerp(routeStart, elbow, isKnight);
                float2 finalDirection = normalize(routeEnd - finalLegStart);
                float2 finalPerpendicular = float2(-finalDirection.y, finalDirection.x);
                float2 arrowTip = routeEnd - finalDirection * 0.41;
                float2 arrowBack = arrowTip - finalDirection * 0.18;
                float arrowDistance = min(
                    DistanceToSegment(uv, arrowTip, arrowBack + finalPerpendicular * 0.11),
                    DistanceToSegment(uv, arrowTip, arrowBack - finalPerpendicular * 0.11));
                float arrow = SoftLine(arrowDistance, _LastMoveLineWidth * 1.15, pixel);
                float3 routeColor = lerp(_BlackPathwayColor.rgb, _Indicator3.rgb, _LastMoveIsWhite);
                float3 routeAccentColor = lerp(_BlackPathwayAccentColor.rgb, _Indicator3.rgb, _LastMoveIsWhite);
                c.rgb = lerp(c.rgb, routeColor, routeGlow * 0.12 + routeCore * 0.72);
                c.rgb = lerp(c.rgb, routeAccentColor, arrow * 0.78 + routeSpark * 0.24 + elbowSpark * 0.34);
                emission += routeColor * (routeCore * 0.42 + routeGlow * 0.045) * _IndicatorGlow;
                emission += routeAccentColor * (routeSpark * 0.32 + elbowSpark * 0.58 + arrow * 0.72) * _IndicatorGlow;
            }

            // One route is used for a normal check; a second route is layered in
            // for double check. Both terminate with an arrow at the checked king.
            if (_HasPrimaryCheckRoute > 0.5)
            {
                float4 primaryRoute = CheckRouteLayers(uv, _PrimaryCheckRouteFrom.xy, _CheckRouteTo.xy, pixel);
                float4 secondaryRoute = 0;
                if (_HasSecondaryCheckRoute > 0.5)
                {
                    secondaryRoute = CheckRouteLayers(uv, _SecondaryCheckRouteFrom.xy, _CheckRouteTo.xy, pixel);
                }
                float4 checkRoute = max(primaryRoute, secondaryRoute);

                c.rgb = lerp(c.rgb, _CheckGlowColor.rgb, checkRoute.y * _CheckGlowColor.a * 0.42);
                c.rgb = lerp(c.rgb, _CheckInnerBorderColor.rgb, checkRoute.x * 0.76);
                c.rgb = lerp(c.rgb, _CheckCornerColor.rgb, checkRoute.z * 0.92 + checkRoute.w * 0.46);
                emission += _CheckGlowColor.rgb * checkRoute.y * 0.08 * _IndicatorGlow;
                emission += _CheckOuterBorderColor.rgb * checkRoute.x * 0.34 * _IndicatorGlow;
                emission += _CheckCornerColor.rgb * (checkRoute.z * 0.62 + checkRoute.w * 0.28) * _IndicatorGlow;
            }

            float indicator = _Indicators[(int)id.x * 8 + (int)id.y];
            float squareEdgeDistance = abs(max(abs(squareUV.x), abs(squareUV.y)) - 0.455);

            // Legal destinations use the same restrained engraved-gold language
            // as last move, but with a finer frame and softer glow.
            if ((_FreePlacementMode < 0.5 && indicator > 0.5 && indicator < 1.5) ||
                (indicator > 3.5 && indicator < 4.5))
            {
                float legalFrame = SoftLine(squareEdgeDistance, 0.007, pixel);
                float legalAura = SoftLine(squareEdgeDistance, 0.040, pixel * 1.35);
                float cornerMask = smoothstep(0.30, 0.40, min(abs(squareUV.x), abs(squareUV.y)));
                c.rgb = lerp(c.rgb, _LegalFillColor.rgb, _LegalFillColor.a);
                c.rgb = lerp(c.rgb, _Indicator1.rgb,
                             legalFrame * 0.76 + legalAura * 0.045 + legalFrame * cornerMask * 0.16);
                emission += _Indicator1.rgb *
                            (legalFrame * 0.24 + legalAura * 0.018) * _IndicatorGlow;
            }

            // Keep the frame close to the tile boundary so it reads as a crisp
            // square outline instead of a thick inset band.
            // Gold engraved-style frame on both last-move endpoints.
            if (indicator > 2.5 && indicator < 3.5)
            {
                float3 endpointColor = lerp(_BlackPathwayOutlineColor.rgb, _Indicator3.rgb, _LastMoveIsWhite);
                float lastFrame = SoftLine(squareEdgeDistance, 0.010, pixel);
                float lastAura = SoftLine(squareEdgeDistance, 0.070, pixel);
                c.rgb = lerp(c.rgb, endpointColor, lastFrame * 0.88 + lastAura * 0.055);
                emission += endpointColor * (lastFrame * 0.52 + lastAura * 0.025) * _IndicatorGlow;
            }

            // Check takes precedence. Five restrained crimson layers keep the
            // marker legible while harmonising with the wooden board.
            if (indicator > 1.5 && indicator < 2.5)
            {
                float pulse = 0.82 + 0.18 * sin(_Time.y * 3.2);
                float distanceFromCenter = max(abs(squareUV.x), abs(squareUV.y));
                float innerBorderDistance = abs(distanceFromCenter - 0.385);
                float outerBorderDistance = abs(distanceFromCenter - 0.455);
                float innerBorder = SoftLine(innerBorderDistance, 0.010, pixel);
                float outerBorder = SoftLine(outerBorderDistance, 0.012, pixel);
                float softGlow = SoftLine(outerBorderDistance, 0.105, pixel * 1.5);
                float cornerRegion = smoothstep(0.30, 0.40, min(abs(squareUV.x), abs(squareUV.y)));
                float cornerHighlight = outerBorder * cornerRegion;

                // Nominal fill is 35% at the perimeter and gently fades toward
                // the centre so the checked king remains visually grounded.
                float fillFade = lerp(0.55, 1.0, smoothstep(0.0, 0.48, distanceFromCenter));
                c.rgb = lerp(c.rgb, _CheckFillColor.rgb, _CheckFillColor.a * fillFade);
                c.rgb = lerp(c.rgb, _CheckGlowColor.rgb, softGlow * _CheckGlowColor.a * pulse);
                c.rgb = lerp(c.rgb, _CheckInnerBorderColor.rgb, innerBorder * _CheckInnerBorderColor.a);
                c.rgb = lerp(c.rgb, _CheckOuterBorderColor.rgb, outerBorder * _CheckOuterBorderColor.a);
                c.rgb = lerp(c.rgb, _CheckCornerColor.rgb, cornerHighlight * _CheckCornerColor.a);

                emission += _CheckGlowColor.rgb * softGlow * _CheckGlowColor.a * 0.22 * pulse * _IndicatorGlow;
                emission += _CheckOuterBorderColor.rgb * outerBorder * 0.24 * _IndicatorGlow;
                emission += _CheckCornerColor.rgb * cornerHighlight * 0.48 * _IndicatorGlow;
            }

            o.Albedo = c.rgb;
            o.Emission = emission;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
