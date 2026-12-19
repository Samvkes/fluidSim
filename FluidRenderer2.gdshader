shader_type canvas_item;
render_mode unshaded;

uniform vec4 fluid_color : source_color =
	vec4(0.1, 0.6, 1.0, 1.0);

uniform float absorption : hint_range(0.0, 10.0) = 2.0;

void fragment() {
	// Exclude Stam's extra boundary cells.
	vec2 px = TEXTURE_PIXEL_SIZE;
	vec2 uv = px + UV * (1.0 - 2.0 * px);

	float density = max(texture(TEXTURE, uv).r, 0.0);

	float opacity = smoothstep(0.25, 0.35, density);
	COLOR = vec4(fluid_color.rgb, opacity * fluid_color.a);
}
