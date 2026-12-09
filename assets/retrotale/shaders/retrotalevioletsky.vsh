#version 330 core

layout(location = 0) in vec3 position;
uniform mat4 projectionMatrix;
uniform mat4 viewMatrix;

out vec3 skyDirection;

void main()
{
    skyDirection = position;
    gl_Position = projectionMatrix * vec4(mat3(viewMatrix) * position, 1.0);
}
