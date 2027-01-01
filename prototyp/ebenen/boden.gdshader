shader_type canvas_item;
// Ein einziger Boden vom ganzen Land bis vor die Pumpe. Weit weg ist er das Bild der Landkarte, nah entsteht jede Einzelheit aus genau diesem Bild:
// Küsten, Flüsse, Wald und Äcker bleiben liegen, wo sie sind, und bekommen nur feinere Ränder. Deshalb gibt es keinen Rand einer Region.
#include "res://game/pixel/realm.gdshaderinc"
uniform sampler2D boden : filter_linear_mipmap, repeat_disable;
uniform sampler2D angaben : filter_linear_mipmap, repeat_disable; // Alpha: Wasser
uniform vec2 mitte;             // Felder der Fabrik, 200 davon sind ein Feld der Landkarte
uniform float s = 1.0;          // Bildschirmpunkte je Feld
uniform vec2 schirm = vec2(1600.0, 900.0);
uniform vec4 hof[12];           // befestigte Flächen: Mitte und halbe Größe in Feldern
uniform vec4 ort[12];           // gerodet um die Orte: Mitte und Radius
uniform int hoefe = 0;
uniform int orte = 0;
const vec2 KARTE = vec2(44.0, 28.0) * 200.0;
const float SCHRAEG = 1.28;     // ein Feld ist breiter als hoch

// Weich auch bei starker Vergrößerung: vier Proben statt einer, sonst sähe man die Bildpunkte der Landkarte als Rauten
vec4 weich(sampler2D bild, vec2 uv, float stufe) {
	vec2 n = vec2(textureSize(bild, int(stufe))), p = uv * n - 0.5, f = fract(p), i = p - f;
	vec2 w0 = (1.0 - f) * (1.0 - f) * (1.0 - f) / 6.0, w1 = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, w3 = f * f * f / 6.0, w2 = 1.0 - w0 - w1 - w3;
	vec2 g0 = w0 + w1, g1 = w2 + w3, h0 = (i - 0.5 + w1 / g0) / n, h1_ = (i + 1.5 + w3 / g1) / n;
	return (textureLod(bild, h0, stufe) * g0.x + textureLod(bild, vec2(h1_.x, h0.y), stufe) * g1.x) * g0.y + (textureLod(bild, vec2(h0.x, h1_.y), stufe) * g0.x + textureLod(bild, h1_, stufe) * g1.x) * g1.y;
}
float hell(vec3 c) { return dot(c, vec3(0.30, 0.55, 0.15)); }
/// Wie sehr hier Wald steht, abgelesen am Ton der Landkarte
float wald(vec3 c) { return smoothstep(0.430, 0.355, hell(c)) * smoothstep(-0.02, 0.03, c.g - c.r) * smoothstep(-0.05, 0.0, c.g - c.b); }
/// 1 mitten auf einer befestigten Fläche, 0 draußen
float platz(vec2 p, float rau) {
	float a = 0.0;
	for (int i = 0; i < hoefe; i++) { vec2 d = (abs(p - hof[i].xy) - hof[i].zw); a = max(a, smoothstep(1.2, -1.2, max(d.x, d.y * 1.0) + rau)); }
	return a;
}
float frei(vec2 p) {
	float a = 0.0, rau = vn(p * 0.11) * 0.6 + vn(p * 0.31) * 0.4; // gerodet wird nicht mit dem Lineal
	for (int i = 0; i < orte; i++) a = max(a, smoothstep(1.15, 0.85, length((p - ort[i].xy) * vec2(1.0, 0.9)) / max(ort[i].z, 0.01)));
	for (int i = 0; i < hoefe; i++) { vec2 d = abs(p - hof[i].xy) - hof[i].zw; a = max(a, smoothstep(9.0, 4.0, max(d.x, d.y) + (rau - 0.5) * 16.0)); }
	return a;
}

float stadt(vec2 p, vec2 r) {
	float a = 0.0;
	for (int i = 0; i < orte; i++) if (ort[i].z > 0.0) { vec2 d = (p - ort[i].xy) * vec2(1.0, 0.95); float n = (fbm(r * 0.045 + ort[i].xy) - 0.5) * 0.55 + (vn(r * 0.35) - 0.5) * 0.10; a = max(a, step(length(d) / ort[i].z + n, 0.80)); }
	return a;
}

vec3 nah(vec2 p0) {
	// Bildpunkte wie in der Fabrik, 32 x 25 je Feld. Weiter weg werden sie in Zweierschritten gröber, damit es nicht flimmert
	float q = max(1.0 / 32.0, exp2(floor(log2(2.4 / s))));
	vec2 k = vec2(q, q * SCHRAEG), p = (floor(p0 / k) + 0.5) * k, b = floor(p0 / k);
	vec2 r = vec2(p.x, p.y / SCHRAEG);
	float korn = h1(b), fein = vn(r * 2.1), mittel = fbm(r * 0.16), gross = fbm(r * 0.035 + 40.0);
	vec2 zieh = (vec2(vn(r * 0.42), vn(r * 0.42 + 71.0)) - 0.5) * 3.0 + (vec2(mittel, fbm(r * 0.16 + 19.0)) - 0.5) * 9.0;
	vec2 uv = p / KARTE, uw = (p + zieh) / KARTE;

	float nass = weich(angaben, uw, 0.0).a + (fein - 0.5) * 0.10;
	float ufer = (0.5 - nass);
	// Felder und Farbflecken behalten ihre Kanten, nur die Treppen der Bildpunkte verschwinden im Zittern
	vec2 us = (p + (vec2(vn(r * 0.9), vn(r * 0.9 + 33.0)) - 0.5) * 3.2 + (vec2(mittel, fbm(r * 0.16 + 19.0)) - 0.5) * 2.5) / KARTE, px = us * vec2(1408.0, 700.0) - 0.5;
	vec3 ton = mix(weich(boden, uw, 0.0).rgb, textureLod(boden, (floor(px) + 0.5 + clamp((fract(px) - 0.5) * 5.0 + 0.5, 0.0, 1.0)) / vec2(1408.0, 700.0), 0.0).rgb, 0.85), weit = weich(boden, uw, 3.0).rgb;
	float w = wald(weich(boden, uw, 2.0).rgb) * (1.0 - frei(p));

	// Was die Landkarte hier zeigt, ohne ihre kleinen Bäume: dunkle Tupfer heben, den Farbton behalten
	float h = hell(ton), soll = max(h, mix(0.44, hell(weit), 0.35));
	vec3 g = ton * (soll / max(h, 0.05));
	g = mix(g, weit * (soll / max(hell(weit), 0.05)), 0.15);
	g *= 0.955 + 0.09 * step(0.5, mittel) + (korn - 0.5) * 0.05 + (gross - 0.5) * 0.14;
	if (s > 9.0) { // Grasbüschel und Steinchen
		float t = vn(vec2(b.x * 0.33, b.y * 0.21)) * 0.6 + vn(r * 1.3 + 7.0) * 0.4;
		g *= t > 0.68 ? 0.90 : t < 0.27 ? 1.06 : 1.0;
		if (h1(b + 17.0) > 0.994) g *= 1.18;
	}
	// Wald: dunkler Boden, darauf einzelne Kronen, die vorderen verdecken die hinteren
	g = mix(g, vec3(0.285, 0.330, 0.250) * (0.93 + 0.14 * mittel), smoothstep(0.35, 0.55, w) * 0.9);
	const float ab = 1.9;
	vec2 i0 = floor(p / ab); float vorn = -1e9; vec3 krone = vec3(0.0); float schatten = 0.0;
	for (int j = -1; j <= 2; j++) for (int i = -1; i <= 1; i++) {
		vec2 z = i0 + vec2(float(i), float(j)); float a1 = h1(z), a2 = h1(z + 31.7), a3 = h1(z + 77.1);
		vec2 m = (z + vec2(0.2 + 0.6 * a1, 0.2 + 0.6 * a2)) * ab;
		vec3 dort = textureLod(boden, m / KARTE, 2.0).rgb;
		float dicht = wald(dort) * (1.0 - frei(m));
		if (dicht < 0.42 + 0.25 * a3 && a3 > 0.022) continue;
		if (dicht < 0.3 && (frei(m) > 0.02 || textureLod(angaben, m / KARTE, 0.0).a > 0.10 || hell(dort) > 0.56)) continue;
		if (textureLod(angaben, m / KARTE, 0.0).a > 0.32) continue;
		float rad = 0.78 + 0.42 * a3; vec2 d = vec2(p.x - m.x, (p.y - m.y) / SCHRAEG * 1.05 + rad * 0.75);
		float e = length(d) + (vn(p * 3.1 + a1 * 50.0) - 0.5) * 0.34;
		if (e < rad && m.y > vorn) {
			vorn = m.y; float l = clamp(0.62 - dot(d, vec2(0.42, 0.62)) / rad, 0.0, 1.0) + (vn(p * 5.0 + a2 * 40.0) - 0.5) * 0.35;
			vec3 art = a2 > 0.55 ? vec3(0.330, 0.420, 0.255) : a2 > 0.25 ? vec3(0.285, 0.385, 0.265) : vec3(0.375, 0.420, 0.240);
			krone = art * (l > 0.80 ? 1.28 : l > 0.52 ? 1.06 : l > 0.25 ? 0.82 : 0.60) * (e > rad * 0.90 ? 0.74 : 1.0);
		}
		vec2 f = vec2(p.x - m.x - 0.55, (p.y - m.y) / SCHRAEG - 0.05); if (length(f * vec2(0.9, 1.6)) < rad) schatten = 1.0;
	}
	if (schatten > 0.0) g *= vec3(0.70, 0.73, 0.80);
	// Zwischen den Häusern eines Orts: Höfe, Wege und Gärten statt Wiese. So bleibt sein Umriss derselbe wie auf der Landkarte
	float ort_hier = stadt(p, r);
	if (ort_hier > 0.5) { float a = vn(r * 0.23 + 9.0) * 0.6 + vn(r * 0.7) * 0.4; vec3 b2 = a > 0.60 ? vec3(0.395, 0.425, 0.290) : a > 0.36 ? vec3(0.445, 0.425, 0.360) : vec3(0.390, 0.385, 0.365); g = mix(g, b2 * (0.95 + (korn - 0.5) * 0.08), 0.85); }
	// Befestigter Platz
	float hofrand = platz(p, (mittel - 0.5) * 2.2 + (fein - 0.5) * 1.2);
	if (hofrand > 0.0) {
		vec3 kies = vec3(0.475, 0.445, 0.365) * (0.95 + 0.10 * step(0.52, mittel) + (korn - 0.5) * 0.07);
		if (s > 9.0 && h1(b + 5.0) > 0.975) kies *= 0.84;
		g = mix(g, kies, step(0.5, hofrand)); if (hofrand > 0.22 && hofrand <= 0.5) g *= 0.93;
	}
	if (vorn > -1e8) g = krone;

	// Ufer und Wasser
	if (ufer < 0.0) {
		float tief = clamp(-ufer * 2.0, 0.0, 1.0);
		vec3 wasser = vec3(0.268, 0.368, 0.384) * mix(1.20, 0.98, smoothstep(0.05, 0.6, tief));
		float w1 = vn(vec2(b.x * 0.16, b.y * 0.62) + vec2(floor(TIME * 2.0) * 0.35, 0.0)), w2 = vn(vec2(b.x * 0.13, b.y * 0.55) - vec2(floor(TIME * 2.0) * 0.30, 40.0));
		wasser *= w1 > 0.66 && w2 > 0.56 ? 1.13 : w1 < 0.30 && w2 < 0.42 ? 0.94 : 1.0;
		g = ufer > -0.035 ? vec3(0.420, 0.500, 0.480) : wasser;
	}
	else if (ufer < 0.045) g = vec3(0.330, 0.310, 0.250) * (0.95 + 0.1 * korn);
	else if (ufer < 0.120 + (fein - 0.5) * 0.06) g = mix(g, vec3(0.545, 0.505, 0.395), 0.75) * (0.96 + 0.08 * korn);
	return g;
}

void fragment() {
	vec2 rel = (UV - 0.5) * schirm / vec2(s, s / SCHRAEG), p = mitte + rel, uv = p / KARTE;
	vec2 dx = vec2(1.0 / s / KARTE.x, 0.0), dy = vec2(0.0, SCHRAEG / s / KARTE.y);
	vec3 c;
	float fein = smoothstep(-1.3, 0.35, log2(s));
	if (fein < 1.0) {
		c = pixel(boden, uv, dx, dy).rgb;
		float a = textureLod(angaben, uv, 0.0).a;
		if (a > 0.5) { vec2 b = floor(uv * vec2(1408.0, 700.0)); float w1 = vn(floor(vec2(b.x * 0.45, b.y * 1.7) + vec2(floor(TIME * 1.6), 0.0)) * 0.37), w2 = vn(floor(vec2(b.x * 0.4, b.y * 1.5) - vec2(floor(TIME * 1.6), 0.0)) * 0.41 + 90.0); c *= w1 > 0.66 && w2 > 0.60 ? 1.10 : w1 < 0.30 && w2 < 0.42 ? 0.95 : 1.0; }
	}
	if (fein > 0.0) c = mix(c, nah(p), fein);
	// Außerhalb der Karte ist Dunst, mit weichem Rand
	vec2 e = min(p, KARTE - p); float rand = smoothstep(0.0, 1.0, min(e.x, e.y) / 430.0 - (fbm(p / 260.0) - 0.2) * 0.6);
	COLOR = vec4(mix(vec3(0.250, 0.278, 0.300) * 1.05, c, rand), 1.0) * COLOR;
}
