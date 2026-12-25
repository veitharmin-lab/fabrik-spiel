// Gemeinsames der Karten über der Region: Rauschen, scharfe Pixel, Nebel, Wolken. Alles hier ist im Ton von nebel.gdshader und gelaende.gdshader gehalten.
float h1(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float h3(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.zyx + 31.32); return fract((p.x + p.y) * p.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h1(i), h1(i + vec2(1.0, 0.0)), f.x), mix(h1(i + vec2(0.0, 1.0)), h1(i + 1.0), f.x), f.y); }
float vn3(vec3 p) {
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(h3(i), h3(i + vec3(1, 0, 0)), f.x), mix(h3(i + vec3(0, 1, 0)), h3(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(h3(i + vec3(0, 0, 1)), h3(i + vec3(1, 0, 1)), f.x), mix(h3(i + vec3(0, 1, 1)), h3(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float fbm(vec2 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 4; i++) { s += a * vn(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 3.1; a *= 0.5; } return s / 0.9375; }
float fbm3(vec3 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 4; i++) { s += a * vn3(p); p = p * 2.03 + 7.7; a *= 0.5; } return s / 0.9375; }

/// Nah scharfe, gleich große Pixel, weit weg die kleineren Fassungen des Bildes. dx und dy sind die Schritte je Bildschirmpunkt.
vec4 pixel(sampler2D bild, vec2 uv, vec2 dx, vec2 dy) {
	vec2 size = vec2(textureSize(bild, 0)), px = uv * size;
	vec2 w = max((abs(dx) + abs(dy)) * size, vec2(0.0001)), f = fract(px);
	vec2 s = floor(px) + clamp(f / w, 0.0, 0.5) + clamp((f - 1.0) / w + 0.5, 0.0, 0.5);
	return textureGrad(bild, mix(s, px, step(1.0, w)) / size, dx, dy);
}

/// Farbe des Nebels an einem Punkt des Schirms, x = Farbton, w = wie gut man hindurchsieht.
vec4 nebel(vec2 schirm, float zeit) {
	vec2 p = floor(schirm / 2.0) * 2.0 / 430.0;
	float schwaden = fbm(p * 2.2 + vec2(zeit * 0.006, zeit * 0.003)) * 0.65 + fbm(p * 6.0 - vec2(zeit * 0.010, 0.0)) * 0.35;
	return vec4(vec3(0.250, 0.278, 0.300) * (0.90 + 0.20 * floor(schwaden * 10.0) / 10.0), smoothstep(0.72, 0.36, schwaden));
}
const vec3 UMRISS = vec3(0.372, 0.402, 0.420);

/// Wie dicht die Wolken sind: 0 klar, 1 dünn, 2 dicht, 3 schwer. menge kommt vom Wetter des Spiels, fein ist die Form am Rand.
float wolkenart(float menge, float fein) {
	float d = menge * 0.95 + (fein - 0.5) * 2.1;
	return d > 1.05 ? 3.0 : d > 0.82 ? 2.0 : d > 0.62 ? 1.0 : 0.0;
}
/// Wolken decken nie ganz zu, man soll die Werke darunter noch erkennen.
float wolkendecke(float art) { return art > 2.5 ? 0.46 : art > 1.5 ? 0.36 : 0.20; }
vec3 wolkenton(float art) { return art > 2.5 ? vec3(0.610, 0.635, 0.660) : art > 1.5 ? vec3(0.735, 0.752, 0.765) : vec3(0.800, 0.812, 0.815); }

/// Beim Bauen: 1 = geht hier nicht, 2 bis 5 = geht, je heller, desto besser, 6 = unter der Maus. im ist der Abstand zur Feldmitte.
vec3 feldfarbe(vec3 c, float art, vec2 im) {
	if (art < 0.5) return c;
	float g = dot(c, vec3(0.30, 0.55, 0.15)), rand = step(0.47, max(im.x, im.y));
	if (art > 5.5) return mix(vec3(0.290, 0.361, 0.412), vec3(0.89, 0.87, 0.82), rand);
	if (art < 1.5) return mix(c, vec3(g), 0.65) * 0.50;
	float hell = art < 2.5 ? 0.0 : art < 3.5 ? 0.20 : art < 4.5 ? 0.42 : 0.66;
	return mix(mix(c, vec3(g), 0.40) * 0.80, vec3(0.949, 0.875, 0.643), hell) * (1.0 - 0.10 * rand);
}
