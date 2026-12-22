shader_type canvas_item;
// Zeichnet Pixelgrafik bei jeder Zoomstufe mit scharfen, gleich großen Pixeln.
// Die Textur dafür mit LINEARER Filterung verwenden, sonst flimmert es bei krummem Zoom.
varying vec4 tint;
void vertex() { tint = COLOR; }
void fragment() {
	vec2 px = UV / TEXTURE_PIXEL_SIZE;
	vec2 w = max(fwidth(px), vec2(0.0001));
	vec2 f = fract(px);
	vec2 s = floor(px) + clamp(f / w, 0.0, 0.5) + clamp((f - 1.0) / w + 0.5, 0.0, 0.5);
	COLOR = texture(TEXTURE, s * TEXTURE_PIXEL_SIZE) * tint;
}
