shader_type canvas_item;
// Die Land-Ebene über der Region: Nebel, in dem man nur die Umrisse der Nachbarregionen ahnt. Nichts davon ist lesbar oder anklickbar.
// Liegt auf einem Rechteck mitten über der Karte, das in beide Richtungen "weite" Karten groß ist.
uniform float weite = 5.0;
uniform float saat = 0.0;
uniform vec3 nebel = vec3(0.250, 0.278, 0.300);
uniform vec3 umriss = vec3(0.372, 0.402, 0.420);
uniform float punkt = 0.0022; // Größe eines Bildpunkts in Kartenbreiten
float h1(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h1(i), h1(i + vec2(1.0, 0.0)), f.x), mix(h1(i + vec2(0.0, 1.0)), h1(i + 1.0), f.x), f.y); }
float fbm(vec2 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 4; i++) { s += a * vn(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 3.1; a *= 0.5; } return s / 0.94; }
// Mitte einer Nachbarregion, die eigene sitzt genau unter der Karte
vec2 mitte(vec2 c) { return c == vec2(0.0) ? c : c + (vec2(h1(c + saat), h1(c + saat + 57.0)) - 0.5) * 0.5; }
void fragment() {
	vec2 p = (floor((UV - 0.5) * weite / punkt) + 0.5) * punkt; // in Karten, 0 = Mitte der eigenen
	vec2 q = p + (vec2(fbm(p * 5.0 + saat), fbm(p * 5.0 + saat + 40.0)) - 0.5) * 0.16; // Grenzen sind nie gerade
	// Nächste und zweitnächste Region, dazwischen verläuft die Grenze
	vec2 zelle = floor(q + 0.5), a = vec2(0.0), b = vec2(0.0);
	float da = 9.0, db = 9.0;
	for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
		vec2 m = mitte(zelle + vec2(float(x), float(y)));
		float d = length(q - m);
		if (d < da) { db = da; b = a; da = d; a = m; } else if (d < db) { db = d; b = m; }
	}
	float grenze = abs(dot(q - (a + b) * 0.5, normalize(b - a)));
	float schwaden = fbm(p * 2.2 + vec2(TIME * 0.006, TIME * 0.003)) * 0.65 + fbm(p * 6.0 - vec2(TIME * 0.010, 0.0)) * 0.35;
	vec3 c = nebel * (0.90 + 0.20 * floor(schwaden * 10.0) / 10.0);
	c *= 0.985 + 0.03 * h1(a * 91.0 + saat); // jede Region ein Hauch anders
	float sicht = smoothstep(0.72, 0.36, schwaden) * smoothstep(1.9, 0.6, length(p)); // dichter Nebel verschluckt den Umriss
	c = mix(c, umriss, (grenze < 0.0045 ? 0.75 : grenze < 0.0090 ? 0.22 : 0.0) * (0.25 + 0.75 * sicht));
	COLOR = vec4(c, COLOR.a);
}
