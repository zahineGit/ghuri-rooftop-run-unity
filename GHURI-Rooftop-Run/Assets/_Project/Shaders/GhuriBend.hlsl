// GHURI curved world. Every world shader runs its world-space vertex position through GhuriBend, which pulls
// geometry sideways and down by the square of its distance ahead of the camera. Near the kid nothing moves,
// so what you see up close is exactly where the gameplay has it; far ahead the rooftops curve away and dip a
// little, and the skyline behind slides with the turn (GhuriBackdrop.shader).
// It is purely visual: physics, collisions and the track layout stay straight. Environment.cs sets both
// globals every frame and slowly swings the sideways curve left and right as the run goes on.
// Both globals default to zero, so in the editor's Scene view the world is straight.
#ifndef GHURI_BEND_INCLUDED
#define GHURI_BEND_INCLUDED

float4 _GH_Bend;         // x: sideways curve, y: downward curve (both per metre squared), z: straight run before the curve starts
float4 _GH_BendOrigin;   // xyz: the main camera's position (set from code, so the shadow pass bends exactly like the main view)

float3 GhuriBend(float3 ws)
{
    float d = max(0.0, ws.z - _GH_BendOrigin.z - _GH_Bend.z);
    float d2 = d * d;
    ws.x += _GH_Bend.x * d2;
    ws.y += _GH_Bend.y * d2;
    return ws;
}

#endif
