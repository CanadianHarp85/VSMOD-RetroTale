#version 330 core

in vec3 skyDirection;
uniform int skyMode;
layout(location = 0) out vec4 outColor;
layout(location = 1) out vec4 outGlow;
#if SSAOLEVEL > 0
layout(location = 2) out vec4 outGNormal;
layout(location = 3) out vec4 outGPosition;
#endif

void main()
{
    vec3 direction = normalize(skyDirection);
    float height = smoothstep(0.0, 0.85, max(0.0, direction.y));
    float haze = 0.5 + 0.5 * sin(5.0 * direction.x + 3.0 * direction.z);
    vec3 horizon = mix(vec3(0.19, 0.08, 0.29), vec3(0.27, 0.13, 0.38), haze);
    vec3 zenith = vec3(0.075, 0.035, 0.14);
    if (skyMode == 1)
    {
        horizon = vec3(0.022, 0.008, 0.038);
        zenith = vec3(0.004, 0.002, 0.010);
    }
    else if (skyMode == 2)
    {
        horizon = vec3(1.0, 0.93, 0.78);
        zenith = vec3(0.63, 0.75, 0.83);
    }
    else if (skyMode == 3)
    {
        horizon = vec3(0.86, 0.98, 0.96);
        zenith = vec3(0.37, 0.72, 0.75);
    }
    else if (skyMode == 4)
    {
        horizon = mix(vec3(0.74, 0.12, 0.03), vec3(1.0, 0.46, 0.12), haze);
        zenith = vec3(0.25, 0.01, 0.09);
    }
    outColor = vec4(mix(horizon, zenith, height), 1.0);
    outGlow = vec4(0.0);
#if SSAOLEVEL > 0
    outGNormal = vec4(0.0);
    outGPosition = vec4(0.0);
#endif
}
