shader_type canvas_item;
// Gelände im Pixel-Stil: Boden, Waldboden, Weg, Kohlegrund, Wasser mit Ufer und Felsen, ohne sichtbares Kachelraster.
// Auf ein Rechteck legen, das die ganze Karte bedeckt. Ein Feld = 64 x 50 Einheiten, ein Bildpixel = 2 x 2.
// Ersetzt boden.gdshader. Mit den Vorgabewerten und leerem Gelände sieht die Wiese aus wie dort.
uniform sampler2D gelaende : filter_linear, repeat_disable; // ein Texel je Feld: Rot Wasser, Grün Fels, Blau Weg, Alpha Wald (je 0 oder 1)
uniform sampler2D tiefe : filter_linear, repeat_disable;    // ein Texel je Feld, Felder / 8: Rot Weg bis zum Felsrand, Grün bis zum Ufer, Blau bis zum nächsten Fels
uniform sampler2D erze : filter_linear, repeat_disable;     // ein Texel je Feld: Rot Kohle, Grün Eisen, Blau Kupfer, Alpha Lithium (je 0 oder 1)
uniform sampler2D erze2 : filter_linear, repeat_disable, hint_default_transparent; // ein Texel je Feld: Rot Quarzsand, Grün Öl, die anderen beiden sind noch frei
uniform sampler2D rauschen : filter_nearest, repeat_enable; // rauschen.png
uniform vec2 karte = vec2(256.0, 256.0);                    // Kartengröße in Feldern
// Alles ab hier kommt aus biome.json
uniform vec3 boden = vec3(0.400, 0.451, 0.361);
uniform vec3 flecken = vec3(0.400, 0.451, 0.361);           // zweiter Bodenton, etwa Geröll oder trockene Erde
uniform float flecken_anteil = 0.0;
uniform float duenen = 0.0;                                 // 0 keine, 1 deutliche Dünen
uniform vec3 waldboden = vec3(0.300, 0.345, 0.275);
uniform vec3 erde = vec3(0.46, 0.42, 0.35);                 // Saum um Kohle und Erz
uniform vec3 weg = vec3(0.50, 0.455, 0.375);
uniform float weg_bewuchs = 0.5;                            // Gras zwischen den Fahrspuren
uniform vec3 ufer = vec3(0.50, 0.465, 0.365);
uniform float ufer_breite = 0.13;
uniform vec3 wasser = vec3(0.250, 0.350, 0.400);
uniform vec3 fels = vec3(0.470, 0.480, 0.480);
uniform vec3 fels_wand = vec3(0.300, 0.315, 0.345);
uniform float fels_bewuchs = 0.25;                           // 0 kahl
uniform float schichten = 0.0;                              // 0 zerklüftet, 1 waagerechte Gesteinsschichten
varying vec2 welt;
const vec2 FELD = vec2(32.0, 25.0);
void vertex() { welt = VERTEX; }
float h1(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h1(i), h1(i + vec2(1.0, 0.0)), f.x), mix(h1(i + vec2(0.0, 1.0)), h1(i + 1.0), f.x), f.y); }
float fbm(vec2 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 5; i++) { s += a * vn(p); p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 3.1; a *= 0.5; } return s / 0.97; }
float bayer(vec2 p) { ivec2 q = ivec2(mod(p, 4.0)); int m[16] = {0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5}; return (float(m[q.y * 4 + q.x]) + 0.5) / 16.0; }
vec4 rau(vec2 b) { return textureLod(rauschen, (b + 0.5) / 512.0, 0.0); }
// Bedeckung mit unregelmäßigem Rand, über 0.5 gehört der Bildpixel dazu
vec4 art(vec2 b) { vec4 n = rau(b); return textureLod(gelaende, (b + 0.5) / FELD / karte, 0.0) + (n.r - 0.5) * 0.46 + (n.g - 0.5) * 0.18; }
// Felsstufe 0 bis 3 am Bildpixel
int stufe(vec2 b) {
	vec4 n = rau(b);
	vec2 u = (b + 0.5) / FELD / karte;
	if (textureLod(gelaende, u, 0.0).g + (n.r - 0.5) * 0.46 + (n.g - 0.5) * 0.18 < 0.5) return 0;
	float t = textureLod(tiefe, u, 0.0).r * 8.0 + (n.r - 0.5) * 1.7;
	return t > 4.6 ? 3 : t > 2.3 ? 2 : 1;
}
vec3 felsen(vec2 b, vec3 g) {
	int s = stufe(b);
	// Schlagschatten: Licht kommt von links vorn
	int wirft = s;
	for (int i = 1; i <= 4; i++) wirft = max(wirft, stufe(b + floor(vec2(-3.2, 2.0) * float(i))));
	bool schatten = wirft > s;
	if (s == 0) return schatten ? g * vec3(0.66, 0.69, 0.78) : g;
	vec4 n = rau(b);
	// Wand: Wie weit ist es nach vorn bis zur nächsttieferen Stufe?
	int hoch = s == 1 ? 17 : 14, k = 0;
	for (int i = 2; i <= hoch + 1; i += 2) if (stufe(b + vec2(0.0, float(i))) < s) { k = i; break; }
	if (k > 0 && stufe(b + vec2(0.0, float(k - 1))) < s) k -= 1;
	vec3 c;
	if (k > 0 && k <= hoch) {
		float v = float(k) / float(hoch); // 0 unten, 1 oben
		vec4 r = rau(vec2(b.x, floor(b.y * 0.3) + float(s) * 90.0));      // senkrechte Klüfte
		vec4 q = rau(vec2(floor(b.x * 0.25) + 40.0, b.y + float(k) + 9.0)); // Lage der Schichten
		float t = mix(0.80 + 0.42 * r.a, 0.92 + 0.16 * r.a, schichten);
		if (r.b < 0.20) t *= mix(0.66, 0.84, schichten);
		if (schichten > 0.0) { float l = fract(float(k) / 4.0 + q.r * 0.9); t *= mix(1.0, l < 0.26 ? 0.78 : l < 0.52 ? 1.16 : 1.0, schichten); }
		c = fels_wand * t * mix(0.72, 1.12, v);
		if (k <= 1) c *= 0.72;
		if (k == hoch) c = fels * 1.22; // helle Oberkante
		if (stufe(b + vec2(1.0, 0.0)) < s) c *= 0.72;
	} else {
		float t = 0.80 + 0.34 * floor(n.a * 5.99) / 5.0;
		if (n.b < 0.17) t *= 0.84;
		else if (rau(b + vec2(1.0, 1.0)).b < 0.17) t *= 1.08;
		t *= 0.92 + 0.06 * float(s);
		c = fels * t;
		if (n.r + n.g * 0.35 > 1.30 - fels_bewuchs) c = g * (0.92 + 0.10 * n.a); // Moos und Gras in Senken
		if (stufe(b + vec2(-1.0, 0.0)) < s || stufe(b + vec2(0.0, -1.0)) < s) c = fels * 1.18;
		else if (stufe(b + vec2(1.0, 0.0)) < s) c *= 0.78;
	}
	return schatten ? c * vec3(0.70, 0.73, 0.82) : c;
}
void fragment() {
	vec2 b = floor(welt / 2.0), p = (b + 0.5) / FELD;
	float by = bayer(b) - 0.5;
	float f = fbm(p * 0.33), m = fbm(p * 1.3 + 7.0), s = fbm(p * 6.0);
	vec4 n = rau(b), roh = textureLod(gelaende, p / karte, 0.0), a = art(b), t = textureLod(tiefe, p / karte, 0.0) * 8.0;
	// Boden
	vec3 g = boden;
	if (flecken_anteil > 0.0) {
		float w = fbm(p * 0.21 + 31.0) * 0.72 + m * 0.28;
		g = mix(g, flecken * (n.g > 0.8 ? 1.10 : n.b < 0.12 ? 0.93 : 1.0), step(1.0 - flecken_anteil, w + by * 0.05));
	}
	g = mix(g * vec3(0.94, 0.97, 0.96), g * vec3(1.05, 1.035, 1.0), smoothstep(0.35, 0.65, f));
	g *= 0.96 + 0.07 * step(0.55, m) + 0.04 * step(0.62, s);
	if (duenen > 0.0) {
		float zone = smoothstep(0.38, 0.60, fbm(p * 0.12 + 50.0));
		float welle = fract(p.x * 0.10 + p.y * 0.34 + vn(p * 0.17) * 2.6 + (m - 0.5) * 0.10);
		float hell = welle < 0.10 ? -0.12 : welle < 0.42 ? 0.085 * (1.0 - (welle - 0.10) / 0.32) : 0.0; // Schattenseite, dann heller Kamm
		float rippel = fract(p.y * 3.1 + p.x * 0.7 + vn(p * 0.9) * 2.2);
		g *= 1.0 + duenen * floor((zone * hell + by * 0.02) * 40.0 + 0.5) / 40.0 - duenen * (rippel < 0.16 && s > 0.45 ? 0.035 : 0.0);
	}
	// Waldboden mit Laub
	if (a.a > 0.5) g = mix(g, waldboden, 0.88) * (n.g > 0.84 ? 1.12 : n.g < 0.14 ? 0.90 : 1.0);
	else if (a.a > 0.40) g *= 0.93;
	// Weg mit zwei Fahrspuren
	if (a.b > 0.5) {
		vec3 w = weg * (0.95 + 0.10 * m) * (n.g > 0.88 ? 1.10 : n.g < 0.10 ? 0.92 : 1.0);
		float spur = roh.b + (n.r - 0.5) * 0.10;
		if (spur > 0.74 && spur < 0.93) w *= 0.88;
		else if (spur >= 0.96 && n.r * 0.5 + s * 0.5 > 1.0 - weg_bewuchs) w = mix(w, g, 0.65);
		g = a.b < 0.56 ? w * 0.90 : w;
	}
	// Kohle und Erz, zwei Sorten liegen nie direkt nebeneinander
	vec4 je = vec4(0.0), auch = vec4(0.0);
	for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
		vec2 q = (p + vec2(float(x), float(y)) * 0.55) / karte;
		float teil = x == 0 && y == 0 ? 0.28 : 0.09;
		je += texture(erze, q) * teil; auch += texture(erze2, q) * teil;
	}
	float nah = je.r + je.g + je.b + je.a + auch.r + auch.g;
	vec3 grund = je.g > je.r ? vec3(0.36, 0.335, 0.32) : je.b > je.r ? vec3(0.33, 0.345, 0.34) : je.a > je.r ? vec3(0.46, 0.455, 0.44) : auch.r > je.r ? vec3(0.61, 0.585, 0.52) : auch.g > je.r ? vec3(0.385, 0.33, 0.26) : vec3(0.27, 0.275, 0.285);
	vec3 saum = erde * (0.9 + 0.2 * m), russ = grund * (0.86 + 0.28 * m);
	float rand = nah + (m - 0.5) * 0.5 + (s - 0.5) * 0.2;
	g = mix(g, saum, step(0.20, rand) * step(0.02, nah));
	g = mix(g, russ, step(0.42, rand) * step(0.02, nah));
	// Wasser liegt etwas tiefer als das Land: am hinteren Ufer sieht man die Kante
	if (a.r > 0.5) {
		int k = 0;
		for (int i = 1; i <= 6; i++) if (art(b - vec2(0.0, float(i))).r <= 0.5) { k = i; break; }
		float tief = clamp(t.g * 0.30 + (n.r - 0.5) * 0.35 + by * 0.12, 0.0, 1.0);
		g = wasser * (tief < 0.30 ? 1.22 : tief < 0.62 ? 1.07 : 0.93);
		vec2 lauf = vec2(floor(TIME * 1.6), 0.0);
		float w1 = rau(floor(vec2(b.x * 0.45, b.y * 1.7) + lauf)).r, w2 = rau(floor(vec2(b.x * 0.4, b.y * 1.5) - lauf) + 200.0).g;
		if (w1 > 0.72 && w2 > 0.66) g *= 1.16;
		else if (w1 < 0.25 && w2 < 0.40) g *= 0.94;
		if (k > 0 && k <= 3) g = ufer * (k == 1 ? 0.74 : 0.56);
		else if (k == 4) g = wasser * 0.80;
		else if (k == 5 && n.r > 0.35) g = wasser * 1.42;
		else if (k == 0 && (art(b + vec2(-1.0, 0.0)).r <= 0.5 || art(b + vec2(1.0, 0.0)).r <= 0.5 || art(b + vec2(0.0, 1.0)).r <= 0.5)) g = wasser * 1.36;
	} else if (roh.r > 0.02 && a.r > 0.5 - ufer_breite) g = ufer * (0.96 + 0.08 * m) * (n.g > 0.86 ? 1.10 : n.g < 0.12 ? 0.90 : 1.0);
	else if (roh.r > 0.02 && a.r > 0.46 - ufer_breite) g *= 0.92;
	if (t.b < 1.9) g = felsen(b, g);
	g *= vec3(1.155, 1.10, 0.99);
	COLOR = vec4(floor(g * 40.0 + 0.5) / 40.0, 1.0);
}
