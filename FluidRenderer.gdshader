shader_type canvas_item;

void vertex() {
	// Called for every vertex the material is visible on.
}

void fragment() {
	float c = texture(TEXTURE, UV).r;
	//c = 1.0 - c;
	//c += 0.01;
	float d = 0.2 / c;
	float e = 0.4 / c;
	c = 0.15/ c;
	c = 1.0 - c;
	d = 1.0 - d;
	e = 1.0 - e;
	
	COLOR = vec4(c, e, d, 1);
	// Called for every pixel the material is visible on.
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
