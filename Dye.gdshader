
shader_type canvas_item;
render_mode unshaded;

uniform float absorption = 2.0;

vec3 ryb_to_rgb(vec3 ryb)
{
	float r = ryb.r;
	float y = ryb.g;
	float b = ryb.b;

	vec3 orange = vec3(0.78, 0.30, 0.00);
	vec3 green  = vec3(0.00, 0.38, 0.00);
	vec3 violet = vec3(0.30, 0.00, 0.34);
	vec3 dark   = vec3(0.07, 0.04, 0.02);

	vec3 primary = ryb * ryb * ryb;

	return vec3(primary.r + primary.g,
				primary.g,
				primary.b)
		 + 3.0 * r * y * (r + y) * orange
		 + 3.0 * y * b * (y + b) * green
		 + 3.0 * b * r * (b + r) * violet
		 + 6.0 * r * y * b * dark;
}

void fragment()
{
	vec2 px = TEXTURE_PIXEL_SIZE;
	vec2 uv = px + UV * (1.0 - 2.0 * px);

	vec4 dye = texture(TEXTURE, uv);

	float density = max(dye.a, 0.0);

	// Recover the concentration-weighted average color.
	//vec3 color = dye.rgb / max(density/50.0, 0.00001);
	//vec3 color = dye.rgb * 1000.0;
	 vec3 color = 
		dye.rgb / max(density, 0.000001);

	//vec3 color = ryb_to_rgb(ryb);
	//vec3 color = dye.rgb / max(density/1.0, 0.00001);

	float opacity = 1.0 - exp(-density * absorption);

	COLOR = vec4(color, opacity);
	// Called for every pixel the material is visible on.
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
