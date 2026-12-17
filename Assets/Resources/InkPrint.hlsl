#ifndef RUSH_HOUR_PRINT
#define RUSH_HOUR_PRINT

// Use perceived brightness for the ink threshold. The carriage is lit in linear space.
float PrintValue(float3 rgb)
{
    float luma = saturate(dot(rgb, float3(.25,.65,.10)));
    #if defined(UNITY_COLORSPACE_GAMMA)
    return luma;
    #else
    return sqrt(luma);
    #endif
}

float Hatch(float phase, float width)
{
    float u = abs(frac(phase)-.5);
    return 1-smoothstep(width-.09,width+.09,u);
}

// Share the pen strokes, but let colour and monochrome use different screens.
float InkStrokes(float tone, float2 p, float bend, float edge, float dots)
{
    float warp = .18*sin(.055*p.x+.032*p.y)+.07*sin(.047*p.y-.13*p.x);
    float stripe = dot(p,float2(.111,.19)) + warp + bend;
    float crossStripe = dot(p,float2(-.163,.082)) + .65*warp - bend*.7;
    float shadow = 1-smoothstep(.197,.38,tone);
    float nib = .12*sin(p.x*.11+p.y*.03) + .07*sin(p.x*.035-p.y*.12);
    float feather = Hatch(stripe, lerp(-.065,.39,shadow)+nib*.43);
    float crossInk = Hatch(crossStripe, .32-.46*smoothstep(.194,.30,tone));
    float black = 1-smoothstep(.182,.213,tone);
    float printInk = max(max(black,crossInk),max(feather,dots));
    // Preserve a large, clean paper side and a decisive break into shadow.
    printInk = max(printInk, (1-smoothstep(.232,.246,tone))*.88);
    return lerp(.985,.003,max(printInk,edge));
}

float InkPrint(float tone, float2 px, float bend, float edge)
{
    float2 p = px / max(1.,_ScreenParams.y / 1050.);
    float2 grid = float2(p.x+p.y,p.x-p.y) / 7.;
    float radius = .31*smoothstep(.295,.369,tone)*(1-smoothstep(.37,.55,tone))-.072;
    float dots = 1-smoothstep(radius-.073,radius+.073,length(frac(grid)-.5));
    return InkStrokes(tone,p,bend,edge,dots);
}
#endif
