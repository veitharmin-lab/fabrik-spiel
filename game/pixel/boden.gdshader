shader_type canvas_item;
// Boden im Pixel-Stil: Wiese, Erde und Kohleboden ohne sichtbares Kachelraster.
// Auf ein Rechteck legen, das die ganze Karte bedeckt. Ein Feld = 64 x 50 Einheiten, ein Bildpixel = 2 x 2.
uniform sampler2D kohle : filter_linear, repeat_disable; // ein Texel je Feld: Rot 1 = Kohlefeld
uniform vec2 karte = vec2(64.0, 64.0);                    // Kartengröße in Feldern
varying vec2 welt;
void vertex() { welt = VERTEX; }
float h1(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h1(i), h1(i + vec2(1.0, 0.0)), f.x), mix(h1(i + vec2(0.0, 1.0)), h1(i + 1.0), f.x), f.y); }
float fbm(vec2 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 5; i++) { s += a * vn(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 3.1; a *= 0.5; } return s / 0.97; }
void fragment() {
	vec2 p = (floor(welt / 2.0) + 0.5) / vec2(32.0, 25.0);
	float f = fbm(p * 0.33), m = fbm(p * 1.3 + 7.0), s = fbm(p * 6.0);
	vec3 g = vec3(0.400, 0.451, 0.361);
	g = mix(g * vec3(0.94, 0.97, 0.96), g * vec3(1.05, 1.035, 1.0), smoothstep(0.35, 0.65, f));
	g *= 0.96 + 0.07 * step(0.55, m) + 0.04 * step(0.62, s);
	vec3 erde = vec3(0.46, 0.42, 0.35) * (0.9 + 0.2 * m);
	vec3 russ = vec3(0.27, 0.275, 0.285) * (0.86 + 0.28 * m);
	float nah = 0.0; // weiche Entfernung zum nächsten Kohlefeld
	for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
		nah += texture(kohle, (p + vec2(float(x), float(y)) * 0.55) / karte).r * (x == 0 && y == 0 ? 0.28 : 0.09);
	float rand = nah + (m - 0.5) * 0.5 + (s - 0.5) * 0.2;
	g = mix(g, erde, step(0.20, rand) * step(0.02, nah));
	g = mix(g, russ, step(0.42, rand) * step(0.02, nah));
	g *= vec3(1.155, 1.10, 0.99);
	COLOR = vec4(floor(g * 40.0 + 0.5) / 40.0, 1.0);
}
