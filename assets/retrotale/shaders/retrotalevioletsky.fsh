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
    vec3 color = mix(horizon, zenith, height);
    if (skyMode == 5)
    {
        // A sunset that never ends. The glow gathers around the sun behind the smithing house.
        float toward = max(0.0, dot(direction, normalize(vec3(0.3, 0.17, 0.94))));
        horizon = mix(vec3(0.62, 0.24, 0.30), vec3(1.0, 0.55, 0.22), pow(toward, 2.0));
        vec3 middle = mix(vec3(0.36, 0.17, 0.36), vec3(0.93, 0.36, 0.25), pow(toward, 3.0));
        zenith = vec3(0.13, 0.11, 0.30);
        color = mix(mix(horizon, middle, smoothstep(0.0, 0.28, direction.y)), zenith, smoothstep(0.2, 0.9, direction.y));
        // Thin bands of lit cloud.
        float band = sin(direction.y * 46.0 + 2.2 * sin(direction.x * 4.0 + direction.z * 3.0));
        color += vec3(0.16, 0.07, 0.03) * smoothstep(0.55, 1.0, band) * smoothstep(0.02, 0.12, direction.y) * (1.0 - smoothstep(0.3, 0.55, direction.y));
        color += vec3(1.0, 0.62, 0.25) * (0.35 * pow(toward, 18.0) + 0.5 * pow(toward, 160.0));
        color = min(color, vec3(1.0));
    }
    outColor = vec4(color, 1.0);
    outGlow = vec4(0.0);
#if SSAOLEVEL > 0
    outGNormal = vec4(0.0);
    outGPosition = vec4(0.0);
#endif
}
