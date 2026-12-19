
shader_type canvas_item;
render_mode unshaded;

uniform float absorption = 2.0;

void fragment()
{
	vec2 px = TEXTURE_PIXEL_SIZE;
	vec2 uv = px + UV * (1.0 - 2.0 * px);

	vec4 dye = texture(TEXTURE, uv);

	float density = max(dye.a, 0.0);

	// Recover the concentration-weighted average color.
	//vec3 color = dye.rgb / max(density/50.0, 0.00001);
	//vec3 color = dye.rgb * 1000.0;
	
	vec3 color = dye.rgb / max(density, 0.00001);

	float opacity = 1.0 - exp(-density * absorption);

	COLOR = vec4(color, opacity);
	// Called for every pixel the material is visible on.
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
