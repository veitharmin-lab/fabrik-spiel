shader_type canvas_item;
// Regionsbild: nah scharfe Pixel wie in pixel.gdshader, weit weg die kleineren Fassungen des Bildes. Am Kartenrand läuft es in den Nebel aus.
// Mit linearer Filterung und Mipmaps benutzen.
uniform float rand = 0.0; // Breite des Auslaufs in Bildpunkten, 0 = keiner
uniform sampler2D rauschen : filter_linear, repeat_enable;
varying vec4 tint;
void vertex() { tint = COLOR; }
void fragment() {
	vec2 size = vec2(textureSize(TEXTURE, 0)), px = UV * size;
	vec2 dx = dFdx(UV), dy = dFdy(UV);
	vec2 w = max(fwidth(px), vec2(0.0001)), f = fract(px);
	vec2 s = floor(px) + clamp(f / w, 0.0, 0.5) + clamp((f - 1.0) / w + 0.5, 0.0, 0.5);
	COLOR = textureGrad(TEXTURE, mix(s, px, step(1.0, w)) / size, dx, dy) * tint;
	if (rand > 0.0) {
		vec2 e = min(px, size - px);
		float n = texture(rauschen, px / 2300.0).r * 0.6 + texture(rauschen, px / 900.0).r * 0.4;
		COLOR.a *= smoothstep(0.0, 1.0, min(e.x, e.y) / rand - n * 0.8);
	}
}
