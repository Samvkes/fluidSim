shader_type particles;

render_mode disable_velocity;

uniform sampler2D flow_map : filter_linear, repeat_enable;
uniform vec2 field_size = vec2(1024.0, 576.0);
uniform float speed = 200.0;

void start() {
	// Distribute 4096 particles in a 64 × 64 grid.
	vec2 grid = vec2(
		float(INDEX % 64u),
		float(INDEX / 64u)
	);

	TRANSFORM[3].xy = ((grid + 0.5) / 64.0) * field_size;

	COLOR = vec4(1.0);
}

void process() {
	// Get the current particle position.
	vec2 position = TRANSFORM[3].xy;

	// Convert pixel coordinates to texture coordinates.
	vec2 uv = position / field_size;

	// Read and decode the flow map.
	vec2 flow = textureLod(flow_map, uv, 0.0).rg;
	vec2 velocity = (flow * 2.0 - 1.0) * speed;

	// Move the particle.
	position += velocity * DELTA;

	// Wrap around the boundaries.
	TRANSFORM[3].xy = mod(position, field_size);
}
