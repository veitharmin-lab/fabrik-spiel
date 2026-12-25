shader_type canvas_item;
// Startbild: sechs Ebenen in ganzen Bildpunkten, dazu Wolken, Wasser, Rauch, Feuer und Fenster.
// Auf ein ColorRect über das ganze Fenster legen. Alle Bilder sind 1280 x 600 Bildpunkte.
uniform sampler2D himmel : filter_nearest, repeat_disable;
uniform sampler2D wolken : filter_nearest, repeat_enable; // laufen waagerecht endlos
uniform sampler2D berge : filter_nearest, repeat_disable;
uniform sampler2D mitte : filter_nearest, repeat_disable; // Alpha 0,8 = Wasser
uniform sampler2D licht : filter_nearest, repeat_disable; // Alpha = Nummer des Fensters, ab 0,95 Feuer und Schein
uniform sampler2D vorn : filter_nearest, repeat_disable;
uniform float deckung = 1.0; // zum Überblenden zwischen zwei Landschaften
uniform vec2 maus = vec2(0.0); // -1 bis 1, verschiebt die Ebenen leicht
uniform float zeit = -1.0; // nur für Prüfbilder, sonst läuft TIME
uniform vec3 rauch_hell : source_color = vec3(0.80, 0.66, 0.60);
uniform vec3 rauch_dunkel : source_color = vec3(0.36, 0.37, 0.47);
const vec2 GROESSE = vec2(1280.0, 600.0);

float h1(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vn(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h1(i), h1(i + vec2(1, 0)), f.x), mix(h1(i + vec2(0, 1)), h1(i + 1.0), f.x), f.y); }
float fbm(vec2 p) { return vn(p) * 0.55 + vn(p * 2.1 + 7.0) * 0.3 + vn(p * 4.3 + 3.0) * 0.15; }
float bayer(vec2 p) { vec2 a = mod(floor(p), 2.0), b = mod(floor(p * 0.5), 2.0); return (4.0 * mod(2.0 * a.x + 3.0 * a.y, 4.0) + mod(2.0 * b.x + 3.0 * b.y, 4.0) + 0.5) / 16.0 - 0.5; }
vec4 ebene(sampler2D t, vec2 p, float tiefe) { return textureLod(t, (clamp(p + floor(maus * tiefe + 0.5), vec2(0.0), GROESSE - 1.0) + 0.5) / GROESSE, 0.0); }

// Rauchfahne: steigt aus dem Schornstein q, treibt nach links und löst sich auf
vec3 rauch(vec3 c, vec2 p, vec2 q, float gross, float t) {
	float y = (q.y - p.y) / gross;
	if (y < 0.0 || y > 190.0) return c;
	float mitte_x = -(0.10 * y + 0.0042 * y * y) + 3.0 * sin(y * 0.045 - t * 0.35) * min(1.0, y / 40.0);
	float r = 4.0 + 0.17 * y;
	float x = (p.x - q.x) / gross - mitte_x;
	if (abs(x) > r * 1.7) return c;
	vec2 w = vec2(x * 13.0 / (6.0 + 0.09 * y), y - t * 9.0) / 13.0;
	float n = fbm(w + q.x);
	float kern = 1.0 - abs(x) / r + (n - 0.42) * 1.7;
	float b = bayer(p);
	float a = clamp(kern * 1.8, 0.0, 1.0) * pow(1.0 - y / 190.0, 0.9);
	a = floor(a * 5.0 + b * 0.8 + 0.5) / 5.0;
	float l = clamp(0.45 - x / r * 0.35 + (n - fbm(w + q.x + vec2(0.25, -0.3))) * 2.2 , 0.0, 1.0);
	l = floor(l * 4.0 + b * 0.7 + 0.5) / 4.0;
	return mix(c, mix(rauch_dunkel, rauch_hell, l), a * 0.9);
}

void fragment() {
	vec2 fenster = 1.0 / SCREEN_PIXEL_SIZE;
	// ganze Vergrößerung, damit alle Bildpunkte gleich groß sind
	float s = max(max(1.0, round(fenster.y / 480.0)), max(ceil(fenster.x / GROESSE.x), ceil(fenster.y / GROESSE.y)));
	vec2 p = floor((FRAGCOORD.xy - floor(fenster * 0.5)) / s) + GROESSE * 0.5;
	float t = zeit < 0.0 ? TIME : zeit;
	vec3 c = ebene(himmel, p, 0.0).rgb;
	vec4 e = textureLod(wolken, vec2((p.x + floor(t * 1.5) + 0.5) / GROESSE.x, (clamp(p.y, 0.0, 599.0) + 0.5) / GROESSE.y), 0.0);
	c = mix(c, e.rgb, step(0.5, e.a));
	e = ebene(berge, p, 2.0);
	c = mix(c, e.rgb, step(0.5, e.a));
	vec4 m = ebene(mitte, p, 4.0);
	if (m.a > 0.7 && m.a < 0.9) { // Wasser: Zeilen schieben sich gegeneinander
		float tief = clamp((p.y - 290.0) / 200.0, 0.0, 1.0);
		vec4 w = ebene(mitte, p + vec2(floor((1.0 + 5.0 * tief) * sin(t * 0.7 + p.y * 0.55) + 0.5), 0.0), 4.0);
		if (w.a > 0.7 && w.a < 0.9) m = w;
	}
	c = mix(c, m.rgb, step(0.5, m.a));
	vec4 l = ebene(licht, p, 4.0);
	if (l.a > 0.95) { // Feuer und sein Schein flackern in Stufen
		float f = 0.72 + 0.4 * vn(vec2(t * 3.0, 3.0)) + 0.08 * vn(vec2(t * 11.0, 8.0));
		c = mix(c, l.rgb, clamp(floor(f * 12.0 + 0.5) / 12.0, 0.0, 1.1));
	} else if (l.a > 0.05) { // jedes Fenster geht ab und zu an oder aus
		float n = floor(l.a * 255.0 + 0.5);
		float takt = floor(t / (14.0 + 26.0 * h1(vec2(n, 2.0))) + h1(vec2(n, 5.0)));
		if (h1(vec2(n, takt)) > 0.36) c = l.rgb;
	}
	vec2 q = p + floor(maus * 4.0 + 0.5);
	c = rauch(c, q, vec2(1139.0, 263.0), 0.7, t * 0.8 + 40.0);
	c = rauch(c, q, vec2(998.0, 275.0), 1.0, t);
	c = rauch(c, q, vec2(1021.0, 275.0), 1.0, t + 17.0);
	e = ebene(vorn, p, 9.0);
	c = mix(c, e.rgb, step(0.5, e.a));
	COLOR = vec4(c, deckung);
}
