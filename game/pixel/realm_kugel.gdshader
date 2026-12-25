shader_type canvas_item;
// Der ganze Hintergrund: Weltall, darin die Weltkugel. Nah heran ist sie flach und passt genau unter die Karte des Kontinents, beim Rauszoomen rundet sie sich.
#include "res://game/pixel/realm.gdshaderinc"
uniform sampler2D boden : filter_linear_mipmap, repeat_enable; // Alpha 0 = Wasser
uniform sampler2D kappen : filter_linear_mipmap, repeat_enable;  // beide Pole von oben, Norden links
uniform sampler2D angaben : filter_linear, repeat_enable;      // halb so groß. Rot: Abstand zur Küste
uniform sampler2D besitz : filter_nearest, repeat_enable;      // dasselbe Bild mit harten Pixeln. Blau: Nummer des Kontinents, Alpha: Lichter
uniform sampler2D wolken : filter_linear, repeat_enable;
uniform sampler2D verlauf : filter_linear, repeat_enable;
uniform sampler2D farbfelder : filter_nearest, repeat_enable;
uniform vec2 schirm = vec2(1600.0, 900.0);
uniform vec2 zentrum = vec2(800.0, 472.0); // dort steht die Kugel auf dem Schirm
uniform vec2 mitte = vec2(0.0);   // Länge und Breite in der Mitte des Schirms, im Bogenmaß
uniform float laenge = 0.0;       // Länge in der Mitte des aufgeklappten Bildes
uniform float radius = 370.0;     // der Kugel in Bildschirmpunkten
uniform float rund = 1.0;         // 0 = flach wie die Karten, 1 = Kugel
uniform float stauchung = 0.78125;
uniform float kosinus = 0.7;      // der Bezugsbreite, solange es flach ist
uniform bool bild = false;        // ist die Oberfläche schon gemalt?
uniform float umrisse = 1.0;      // 0 = nur Nebel, noch keine Ebene zu ahnen
uniform float dunst = 0.0;
uniform vec3 nebellicht = vec3(1.0); // Tageszeit auf dem Nebel
uniform float frei = 0.0;         // so weit um die Heimat ist der Nebel schon weg, im Bogenmaß
uniform vec2 heimat = vec2(0.0);
uniform float tag = 0.3;
uniform float nachttief = 0.58;   // so viel dunkler ist die Nacht aus der Ferne
uniform float jahreszeit = 0.0;   // so weit ist die Sonne nach Norden gewandert, in Grad
uniform float zug = 0.0;          // so weit sind die Wolken gezogen, im Bogenmaß
uniform float sturm = 0.0;        // Sonnensturm
uniform float gezeigt = -1.0;
uniform float raster = 0.0;
uniform float licht[8];           // je Kontinent, wie hell er bei Nacht ist
vec3 punkt(vec2 g) { return vec3(cos(g.y) * sin(g.x), sin(g.y), cos(g.y) * cos(g.x)); }
float art_von(ivec2 q) { ivec2 n = textureSize(besitz, 0); return texelFetch(besitz, ivec2((q.x + n.x) % n.x, clamp(q.y, 0, n.y - 1)), 0).r < 0.502 ? 0.0 : 1.0; }
#include "res://game/pixel/realm_umriss.gdshaderinc"
const float KAPPE = 36.0; // Grad vom Pol bis zum Rand des Bildes, wie in RealmGlobePaint
/// Farbe der Oberfläche. Um die Pole herum aus dem Bild von oben, dort wäre das aufgeklappte zu Strahlen verzerrt.
vec4 oberflaeche(vec2 uv, vec2 dx, vec2 dy, float grad) {
	float vom_pol = 90.0 - abs(grad);
	if (vom_pol > 28.0) return pixel(boden, uv, dx, dy);
	float l = (uv.x - 0.5) * TAU, sued = grad < 0.0 ? 1.0 : 0.0;
	vec2 r = vec2(sin(l), cos(l)), k = r * vom_pol / KAPPE * 0.5 + 0.5;
	// Schritte je Bildschirmpunkt, umgerechnet von Länge und Breite
	vec2 quer = vec2(r.y, -r.x) * vom_pol / KAPPE * 0.5 * TAU, raus = r * 0.5 / KAPPE * 180.0 * (sued > 0.5 ? -1.0 : 1.0);
	vec2 kx = quer * dx.x + raus * dx.y, ky = quer * dy.x + raus * dy.y;
	vec2 halb = vec2(0.5, 1.0);
	return pixel(kappen, vec2(k.x * 0.5 + sued * 0.5, k.y), kx * halb, ky * halb);
}
vec3 weltall(vec2 s) {
	vec3 c = vec3(0.066, 0.075, 0.090);
	vec2 z = floor(s / 34.0), p = (vec2(h1(z + 3.0), h1(z + 71.0)) * 0.8 + 0.1) * 34.0;
	if (h1(z + 19.0) > 0.62 && all(lessThan(abs(floor(s - z * 34.0) - floor(p)), vec2(h1(z + 41.0) > 0.86 ? 1.5 : 0.5)))) c += vec3(0.20, 0.21, 0.23) * (0.35 + h1(z + 7.0));
	return c;
}
void fragment() {
	vec2 s = UV * schirm - zentrum, p = s / radius;
	float r = length(p), z = sqrt(max(0.0, 1.0 - r * r));
	vec4 n = nebel(UV * schirm, TIME);
	n.rgb *= nebellicht;
	float draussen = dunst * (1.0 - smoothstep(0.9, 3.1, frei)); // geht die Ebene auf, lichtet sich auch das All
	vec3 hinten = mix(weltall(UV * schirm), n.rgb * mix(1.0, 0.72, rund * umrisse), draussen);
	// Welcher Ort der Welt liegt hier? g ist die Länge ab der Mitte und die Breite
	vec2 g = vec2(p.x / kosinus, mitte.y - p.y / stauchung);
	if (rund > 0.0) {
		vec2 q = r > 0.9995 ? p / r * 0.9995 : p;
		float t = sqrt(1.0 - dot(q, q));
		g = mix(g, vec2(atan(q.x, t * cos(mitte.y) + q.y * sin(mitte.y)), asin(clamp(t * sin(mitte.y) - q.y * cos(mitte.y), -1.0, 1.0))), rund);
	}
	vec2 uv = vec2((mitte.x + g.x - laenge) / TAU + 0.5, 0.5 - g.y / PI);
	vec2 dx = dFdx(g) / vec2(TAU, -PI), dy = dFdy(g) / vec2(TAU, -PI);
	dx.x = fract(dx.x + 0.5) - 0.5; dy.x = fract(dy.x + 0.5) - 0.5; // hinter dem Pol springt die Länge
	float grad = degrees(g.y);
	vec4 a = texture(angaben, uv);
	float schritt = max(length(vec2(dx.x * cos(g.y) * TAU, dx.y * PI)), 0.00001) / TAU * float(textureSize(angaben, 0).x) * 2.0; // Bildpunkte der Karte je Bildschirmpunkt
	float kueste = (a.r - 0.502) * 255.0 / 3.1, klar = 1.0 - dunst;
	vec3 ort = punkt(vec2(mitte.x + g.x, g.y));
	if (frei > 0.0) klar = max(klar, smoothstep(frei + 0.05, frei - 0.05, acos(clamp(dot(ort, punkt(heimat)), -1.0, 1.0)) + (fbm3(ort * 6.0) - 0.5) * 0.22));
	if (!bild) klar = 0.0;
	vec3 c = vec3(0.0);
	if (klar > 0.0) {
		vec4 b = oberflaeche(uv, dx, dy, grad);
		if (dunst > 0.25 && frei <= 0.0) b = mix(b, texture(boden, uv), smoothstep(0.25, 0.60, dunst)); // im Dunst hinter der näheren Karte verschwimmen die groben Pixel
		c = b.rgb;
		vec2 feld = vec2(uv.x, uv.y) * vec2(3136.0, 1568.0);
		if (b.a < 0.5 && schritt < 2.5) { float w = vn(floor(vec2(feld.x * 0.4 + floor(TIME * 1.4), feld.y * 1.3)) * 0.37); c *= w > 0.72 ? 1.07 : w < 0.24 ? 0.96 : 1.0; }
		vec4 hart = texture(besitz, uv);
		float o = floor(hart.b * 255.0 + 0.5);
		if (gezeigt >= 0.0 && abs(o - gezeigt) < 0.5 && kueste > 0.0) { c = mix(c, vec3(0.89, 0.87, 0.82), 0.75 * (1.0 - smoothstep(1.0 * schritt, 2.4 * schritt, kueste))); c *= 1.05; }
		vec2 im = abs(fract(uv * vec2(56.0, 28.0)) - 0.5);
		c = feldfarbe(c, floor(texture(farbfelder, uv).r * 255.0 + 0.5), im);
		if (raster > 0.0) { vec2 l = (0.5 - im) * 56.0 * vec2(cos(g.y), 1.0); c = mix(c, c * 0.74, raster * 0.45 * (1.0 - smoothstep(0.3 * schritt, 1.1 * schritt, min(l.x, l.y)))); }
		// Wolken mit Schatten, geformt auf der Kugel, damit es an den Polen keine Naht gibt
		vec2 wg = (floor(vec2(mitte.x + g.x, g.y) * 499.0) + 0.5) / 499.0;
		float fein = fbm3(punkt(wg - vec2(zug, 0.0)) * 8.0), schatten = wolkenart(texture(wolken, uv + vec2(-0.006, 0.009)).r, fbm3(punkt(wg - vec2(zug + 0.035, 0.03)) * 8.0));
		if (schatten > 0.5) c *= mix(vec3(1.0), vec3(0.84, 0.86, 0.91), schatten > 1.5 ? 1.0 : 0.5);
		float art = wolkenart(texture(wolken, uv).r, fein);
		if (art > 0.5) c = mix(c, wolkenton(art), wolkendecke(art));
		// Tag und Nacht wandern über die Kugel, dieselbe Rechnung wie im Wetter des Spiels
		float t = tag + uv.x - 0.5, ab = fract(t - 0.36 + 0.5) - 0.5, spaet = 0.5 - abs(ab), weich = 0.5 - (sqrt(spaet * spaet + 0.0036) - 0.06 * (1.0 - spaet * 2.0)), halb = clamp(0.300 + (grad - degrees(heimat.y)) * jahreszeit / 12000.0, 0.0, 0.620);
		// Die Heimat behält beim Rauszoomen ihre Tageszeit, die Jahreszeit dreht sich um ihre Breite
		float x = halb < 0.004 ? 9.0 : weich / halb, neigung = radians(jahreszeit), hoch = sin(g.y) * sin(neigung) + cos(g.y) * cos(neigung) * cos(ab * TAU);
		x = mix(x, 0.80 + 0.567 * (0.12 - hoch) / 0.34, rund * smoothstep(50.0, 72.0, abs(grad))); // am Pol treffen sich alle Uhrzeiten, dort zählt der Stand der Sonne
		float w = clamp((x - 0.80) / 0.567, 0.0, 1.0), frueh = clamp(0.5 - 1.6 * sin(ab * TAU) * max(cos(g.y), 1.0 - rund), 0.0, 1.0);
		// Am Äquator dieselben Uhrzeiten wie auf den flachen Karten: hell ab 0,10, dunkel ab 0,77
		vec4 sonne = x < 0.80 ? vec4(1.0, 1.0, 1.0, 0.0) : mix(texture(verlauf, vec2(0.58 + w * 0.19, 0.5)), texture(verlauf, vec2(1.10 - w * 0.15, 0.5)), frueh);
		float nacht = sonne.a;
		c *= sonne.rgb * mix(1.0, nachttief, nacht) * mix(vec3(1.0), vec3(0.86, 1.0, 0.90), nacht * rund); // aus der Ferne schiefergrau, neben dem Meer sähe das Eis sonst lila aus
		if (nacht > 0.0 && o < 7.5 && art < 1.5) c += hart.a * licht[int(o)] * nacht * vec3(1.00, 0.76, 0.42) * 0.72 * step(0.08, hart.a);
		// Polarlicht, im Sonnensturm kräftig
		float pol = smoothstep(9.0, 0.0, abs(abs(grad) - 71.0 + (vn3(ort * 5.0 + TIME * 0.05) - 0.5) * 9.0));
		c += pol * nacht * (0.10 + 0.55 * sturm) * vec3(0.20, 0.52, 0.40) * (0.4 + 0.9 * vn3(ort * vec3(26.0, 5.0, 26.0) + vec3(0.0, TIME * 0.25, 0.0)));
		// Zum Rand hin wird die Luft dichter
		float luft = pow(1.0 - z, 2.6) * rund;
		c = mix(c, vec3(0.50, 0.60, 0.68) * mix(1.0, 0.34, nacht), luft * 0.55);
	}
	if (klar < 1.0) {
		float linie = bild ? 1.0 - smoothstep(1.0 * schritt, 1.8 * schritt, abs(kueste)) : 0.0;
		if (bild && schritt < 0.7) linie = mix(linie, 1.0 - smoothstep(0.5 * schritt, 0.85 * schritt, umriss(uv)), smoothstep(0.7, 0.5, schritt)); // angaben ist halb so groß
		vec3 d = mix(n.rgb * (kueste > 0.0 && bild ? 1.05 : 1.0), UMRISS * nebellicht, linie * 0.75 * (0.30 + 0.70 * n.w) * umrisse);
		d *= mix(1.0, 0.72 + 0.36 * z, rund * umrisse);
		c = mix(d, c, klar);
	}
	// Außerhalb der Kugel: ein dünner Saum aus Luft, dann das All
	float drin = mix(1.0, 1.0 - smoothstep(1.0 - 0.6 / radius, 1.0 + 0.9 / radius, r), smoothstep(0.0, 0.02, rund));
	float saum = smoothstep(1.0 + 13.0 / radius, 1.0, r) * step(1.0, r) * rund;
	COLOR = vec4(mix(mix(hinten, vec3(0.42, 0.52, 0.60), saum * saum * 0.42 * (1.0 - draussen)), c, drin), 1.0);
}
